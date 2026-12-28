using Framework;
using Framework.Logging;
using DalaranProxy.Enums;
using DalaranProxy.World.Enums;
using DalaranProxy.World.Objects;
using DalaranProxy.World.Server.Packets;
using System;

namespace DalaranProxy.World.Client
{
    public partial class WorldClient
    {
        // Handlers for SMSG opcodes coming from the legacy world server
        // Pet action button. 3.3.5: ACTION (24 bits) | STATE << 24, STATE = flags 0xC0 (autocast
        // allowed 0x80, on 0x40) | type (0x01 spell, 0x06 reaction, 0x07 command). 3.4.3 (GetPetActionInfo):
        // ACTION (23 bits) | type << 23, the flags stay at bits 31/30.
        private const uint PetActionIdMask = 0x7FFFFF;          // action bits kept by both formats (23)
        private const uint PetActionTypeMask = 0x1F;
        private const uint PetActionStateFlagsMask = 0xC0000000; // autocast allowed / on
        private const int LegacyPetActionTypeShift = 24;
        private const int ModernPetActionTypeShift = 23;

        public static uint ModernPetAction(uint legacy) =>
            (legacy & PetActionIdMask) | (((legacy >> LegacyPetActionTypeShift) & PetActionTypeMask) << ModernPetActionTypeShift) | (legacy & PetActionStateFlagsMask);

        public static uint LegacyPetAction(uint modern) =>
            (modern & PetActionIdMask) | (((modern >> ModernPetActionTypeShift) & PetActionTypeMask) << LegacyPetActionTypeShift) | (modern & PetActionStateFlagsMask);

        [PacketHandler(Opcode.SMSG_PET_SPELLS_MESSAGE)]
        void HandlePetSpellsMessage(WorldPacket packet)
        {
            WowGuid guid = packet.ReadGuid();
            GetSession().GameState.CurrentPetGuid = guid.To128(GetSession().GameState);
            GetSession().GameState.CurrentClientPetCast = null;
            _pendingPetSpells = null;

            // Equal to "Clear spells" pre cataclysm
            if (guid.IsEmpty())
            {
                PetClearSpells clear = new();
                SendPacketToClient(clear);
                return;
            }

            PetSpells spells = new();
            spells.PetGUID = guid.To128(GetSession().GameState);
            spells.CreatureFamily = packet.ReadUInt16();

            spells.TimeLimit = packet.ReadUInt32();
            spells.ReactState = (ReactStates)packet.ReadUInt8();
            spells.CommandState = (CommandStates)packet.ReadUInt8();
            packet.ReadUInt8(); // unused
            spells.Flag = packet.ReadUInt8();

            const int maxCreatureSpells = 10;
            for (int i = 0; i < maxCreatureSpells; i++)
                spells.ActionButtons[i] = ModernPetAction(packet.ReadUInt32());

            byte spellCount = packet.ReadUInt8();
            for (int i = 0; i < spellCount; i++)
                spells.Actions.Add(ModernPetAction(packet.ReadUInt32()));

            byte cdCount = packet.ReadUInt8();
            for (int i = 0; i < cdCount; i++)
            {
                PetSpellCooldown cooldown = new();

                cooldown.SpellID = packet.ReadUInt32();

                cooldown.Category = packet.ReadUInt16();
                cooldown.Duration = packet.ReadUInt32();
                cooldown.CategoryDuration = packet.ReadUInt32();

                spells.Cooldowns.Add(cooldown);
            }

            // The client drops pet spells (no pet frame or bar) unless it knows the pet and the player's
            // summon field points to it. The server can send them before either (pet created after the
            // spells at login, summon field set after them when unstabling), so hold them until both.
            if (!ClientKnowsPet(spells.PetGUID))
            {
                _pendingPetSpells = spells;
                return;
            }
            SendPacketToClient(spells);
        }

        [PacketHandler(Opcode.SMSG_PET_ACTION_SOUND)]
        void HandlePetActionSound(WorldPacket packet)
        {
            PetActionSound sound = new PetActionSound();
            sound.UnitGUID = packet.ReadGuid().To128(GetSession().GameState);
            sound.Action = packet.ReadUInt32();
            SendPacketToClient(sound);
        }

        [PacketHandler(Opcode.SMSG_PET_BROKEN)]
        void HandlePetBroken(WorldPacket packet)
        {
            PrintNotification notify = new PrintNotification();
            notify.NotifyText = "Your pet has run away";
            SendPacketToClient(notify);
        }

        [PacketHandler(Opcode.SMSG_PET_UNLEARN_CONFIRM)]
        void HandlePetUnlearnConfirm(WorldPacket packet)
        {
            RespecWipeConfirm respec = new RespecWipeConfirm();
            respec.TrainerGUID = packet.ReadGuid().To128(GetSession().GameState);
            respec.Cost = packet.ReadUInt32();
            respec.RespecType = SpecResetType.PetTalents;
            SendPacketToClient(respec);
        }

        [PacketHandler(Opcode.MSG_LIST_STABLED_PETS)]
        void HandleListStabledPets(WorldPacket packet)
        {
            PetGuids pets = new PetGuids();
            WowGuid128 summonGuid = WowGuid128.Empty;
            var updateFields = GetSession().GameState.GetCachedObjectFieldsLegacy(GetSession().GameState.CurrentPlayerGuid);
            int UNIT_FIELD_SUMMON = LegacyVersion.GetUpdateField(UnitField.UNIT_FIELD_SUMMON);
            if (UNIT_FIELD_SUMMON >= 0 && updateFields.ContainsKey(UNIT_FIELD_SUMMON))
            {
                summonGuid = GetGuidValue(updateFields, UnitField.UNIT_FIELD_SUMMON).To128(GetSession().GameState);
                if (!summonGuid.IsEmpty())
                    pets.Guids.Add(summonGuid);
            }
            SendPacketToClient(pets);

            // 3.4.3 has no stable list packet: the stable window reads ActivePlayerData.PetStable.
            // AzerothCore sends the current pet first (flags 1 = active), then the stabled pets in
            // slot order (flags 2 = inactive); the client goes by the same order and flags.
            PetStableData stable = new PetStableData();
            WowGuid64 stableMaster = packet.ReadGuid();
            GetSession().GameState.CurrentStableMaster = stableMaster;
            stable.StableMaster = stableMaster.To128(GetSession().GameState);
            byte count = packet.ReadUInt8();
            byte numStableSlots = packet.ReadUInt8();
            for (byte i = 0; i < count; i++)
            {
                StablePetData pet = new StablePetData();
                pet.PetNumber = (int)packet.ReadUInt32();
                pet.CreatureID = (int)packet.ReadUInt32();
                pet.ExperienceLevel = (int)packet.ReadUInt32();
                pet.Name = packet.ReadCString();
                pet.PetFlags = packet.ReadUInt8();

                CreatureTemplate template = GameData.GetCreatureTemplate((uint)pet.CreatureID);
                if (template != null)
                {
                    pet.DisplayID = (int)template.Display.CreatureDisplay[0].CreatureDisplayID;
                    pet.PetTalentType = GetPetTalentType(template.Family);
                }
                else
                {
                    WorldPacket query = new WorldPacket(Opcode.CMSG_QUERY_CREATURE);
                    query.WriteUInt32((uint)pet.CreatureID);
                    query.WriteGuid(WowGuid64.Empty);
                    SendPacket(query);
                }

                // The summoned pet's own model is the most accurate (and needs no creature query).
                if (pet.PetFlags == 1 && !summonGuid.IsEmpty())
                {
                    int displayId = GetSession().GameState.GetLegacyFieldValueInt32(summonGuid, UnitField.UNIT_FIELD_DISPLAYID);
                    if (displayId > 0)
                        pet.DisplayID = displayId;
                }

                stable.Pets.Add(pet);
            }

            ObjectUpdate updateData = new ObjectUpdate(GetSession().GameState.CurrentPlayerGuid, UpdateTypeModern.Values, GetSession());
            updateData.ActivePlayerData.PetStable = stable;
            GetSession().GameState.HasPetStable = true;
            updateData.ActivePlayerData.NumStableSlots = numStableSlots;
            UpdateObject updatePacket = new UpdateObject(GetSession());
            updatePacket.ObjectUpdates.Add(updateData);
            SendPacketToClient(updatePacket);

            // The client opens the stable window only on this, then asks for the list itself. Answering that
            // with another open would loop, so only lists the server sent on its own open it.
            if (!GetSession().GameState.IsStableListRequested)
            {
                NPCInteractionOpenResult open = new NPCInteractionOpenResult();
                open.Npc = stable.StableMaster;
                open.InteractionType = PlayerInteractionType.StableMaster;
                SendPacketToClient(open);
            }
            GetSession().GameState.IsStableListRequested = false;
        }

        enum PetTalentTree : byte
        {
            Ferocity = 0,
            Tenacity = 1,
            Cunning  = 2,
        }

        // WotLK CreatureFamily values (CreatureFamily.dbc) that map to a non-Ferocity talent tree
        enum PetCreatureFamily
        {
            Spider       = 3,
            Bear         = 4,
            Boar         = 5,
            Crocolisk    = 6,
            Crab         = 8,
            Gorilla      = 9,
            Scorpid      = 20,
            Turtle       = 21,
            Bat          = 24,
            BirdOfPrey   = 26,
            WindSerpent  = 27,
            Dragonhawk   = 30,
            Ravager      = 31,
            WarpStalker  = 32,
            Sporebat     = 33,
            NetherRay    = 34,
            Serpent      = 35,
            Chimaera     = 38,
            Silithid     = 41,
            Worm         = 42,
            Rhino        = 43,
        }

        // WotLK CreatureFamily -> pet talent tree.
        static byte GetPetTalentType(int family)
        {
            switch (family)
            {
                case (int)PetCreatureFamily.Bear: case (int)PetCreatureFamily.Boar: case (int)PetCreatureFamily.Crocolisk: case (int)PetCreatureFamily.Crab: case (int)PetCreatureFamily.Gorilla: case (int)PetCreatureFamily.Scorpid: case (int)PetCreatureFamily.Turtle: case (int)PetCreatureFamily.WarpStalker: case (int)PetCreatureFamily.Worm: case (int)PetCreatureFamily.Rhino:
                    return (byte)PetTalentTree.Tenacity;
                case (int)PetCreatureFamily.Spider: case (int)PetCreatureFamily.Bat: case (int)PetCreatureFamily.BirdOfPrey: case (int)PetCreatureFamily.WindSerpent: case (int)PetCreatureFamily.Dragonhawk: case (int)PetCreatureFamily.Ravager: case (int)PetCreatureFamily.Sporebat: case (int)PetCreatureFamily.NetherRay: case (int)PetCreatureFamily.Serpent: case (int)PetCreatureFamily.Chimaera: case (int)PetCreatureFamily.Silithid:
                    return (byte)PetTalentTree.Cunning;
                default:
                    return (byte)PetTalentTree.Ferocity;
            }
        }

        [PacketHandler(Opcode.SMSG_PET_STABLE_RESULT)]
        void HandlePetStableResult(WorldPacket packet)
        {
            PetStableResult stable = new PetStableResult();
            stable.Result = packet.ReadUInt8();
            SendPacketToClient(stable);

            // A 3.3.5 client re-requests the list after a stable action; 3.4.3 waits for the
            // update fields instead, so fetch the list for it (without reopening the window).
            if (GetSession().GameState.CurrentStableMaster != null)
            {
                GetSession().GameState.IsStableListRequested = true;
                WorldPacket list = new WorldPacket(Opcode.MSG_LIST_STABLED_PETS);
                list.WriteGuid(GetSession().GameState.CurrentStableMaster);
                SendPacket(list);
            }
        }
    }
}

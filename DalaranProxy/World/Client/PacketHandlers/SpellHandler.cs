using Framework;
using DalaranProxy.Enums;
using DalaranProxy.World.Enums;
using DalaranProxy.World.Server.Packets;
using System;
using System.Collections.Generic;
using System.Threading;
using Framework.Logging;

namespace DalaranProxy.World.Client
{
    // Legacy 3.3.5 SpellEffects values handled in SMSG_SPELL_EXECUTE_LOG.
    enum LegacySpellEffect
    {
        TransDoor = 50,           // SPELL_EFFECT_TRANS_DOOR (summon fishing bobber)
        SummonObjectWild = 76,    // SPELL_EFFECT_SUMMON_OBJECT_WILD
        SummonObjectSlot1 = 104,  // SPELL_EFFECT_SUMMON_OBJECT_SLOT1
        SummonObjectSlot2 = 105,  // SPELL_EFFECT_SUMMON_OBJECT_SLOT2
        SummonObjectSlot3 = 106,  // SPELL_EFFECT_SUMMON_OBJECT_SLOT3
        SummonObjectSlot4 = 107,  // SPELL_EFFECT_SUMMON_OBJECT_SLOT4
    }

    public partial class WorldClient
    {
        // Handlers for SMSG opcodes coming from the legacy world server
        [PacketHandler(Opcode.SMSG_SEND_KNOWN_SPELLS)]
        void HandleSendKnownSpells(WorldPacket packet)
        {
            SendKnownSpells spells = new SendKnownSpells();
            spells.InitialLogin = packet.ReadBool();
            ushort spellCount = packet.ReadUInt16();
            for (ushort i = 0; i < spellCount; i++)
            {
                uint spellId;
                spellId = packet.ReadUInt32();
                spells.KnownSpells.Add(spellId);
                packet.ReadInt16();
            }
            SendPacketToClient(spells);

            ushort cooldownCount = packet.ReadUInt16();
            if (cooldownCount != 0)
            {
                SendSpellHistory histories = new SendSpellHistory();
                for (ushort i = 0; i < cooldownCount; i++)
                {
                    // Safety check - each cooldown entry is 16 bytes in WotLK (4+2+2+4+4)
                    const int CooldownEntrySize = 16;
                    int remainingBytes = (int)(packet.GetRemainingSize());
                    if (remainingBytes < CooldownEntrySize)
                    {
                        Log.Print(LogType.Debug, $"[KNOWN_SPELLS] Cooldown count {cooldownCount} but only data for {i} entries (AzerothCore bug)");
                        break;
                    }

                    SpellHistoryEntry history = new SpellHistoryEntry();

                    uint spellId;
                    spellId = packet.ReadUInt32();
                    history.SpellID = spellId;

                    uint itemId;
                    itemId = packet.ReadUInt16();
                    history.ItemID = itemId;

                    history.Category = packet.ReadUInt16();
                    history.RecoveryTime = packet.ReadInt32();
                    history.CategoryRecoveryTime = packet.ReadInt32();

                    histories.Entries.Add(history);
                }

                if (histories.Entries.Count > 0)
                    SendPacketToClient(histories, Opcode.SMSG_SEND_UNLEARN_SPELLS);
            }
        }

        [PacketHandler(Opcode.SMSG_SUPERCEDED_SPELLS)]
        void HandleSupercededSpells(WorldPacket packet)
        {
            uint supercededId;
            uint spellId;
            supercededId = packet.ReadUInt32();
            spellId = packet.ReadUInt32();

            SupercededSpells spells = new SupercededSpells();
            spells.ClientLearnedSpellData.Add(new LearnedSpellInfo
            {
                SpellID = (int)spellId,
                IsFavorite = false,
                field_8 = null,
                Superceded = (int)supercededId,  // must be non-null (HasValue = true)
                TraitDefinitionID = null
            });

            SendPacketToClient(spells);
        }

        [PacketHandler(Opcode.SMSG_LEARNED_SPELL)]
        void HandleLearnedSpell(WorldPacket packet)
        {
            uint spellId = packet.ReadUInt32();
            ushort unk = packet.ReadUInt16(); // 3.3.5a has 2 extra bytes

            LearnedSpells spells = new LearnedSpells();
            spells.ClientLearnedSpellData.Add(new LearnedSpellInfo
            {
                SpellID = (int)spellId,
                IsFavorite = false,
                field_8 = null,
                Superceded = null,
                TraitDefinitionID = null
            });

            SendPacketToClient(spells);
        }

        [PacketHandler(Opcode.SMSG_SEND_UNLEARN_SPELLS)]
        void HandleSendUnlearnSpells(WorldPacket packet)
        {
            SendUnlearnSpells spells = new SendUnlearnSpells();
            uint spellCount = packet.ReadUInt32();
            for (uint i = 0; i < spellCount; i++)
            {
                uint spellId = packet.ReadUInt32();
                spells.Spells.Add(spellId);
            }
            SendPacketToClient(spells);
        }

        [PacketHandler(Opcode.SMSG_UNLEARNED_SPELLS)]
        void HandleUnlearnedSpells(WorldPacket packet)
        {
            UnlearnedSpells spells = new UnlearnedSpells();
            uint spellId;
            spellId = packet.ReadUInt32();
            spells.Spells.Add(spellId);
            SendPacketToClient(spells);
        }

        [PacketHandler(Opcode.SMSG_CAST_FAILED)]
        void HandleCastFailed(WorldPacket packet)
        {
            // Artificial lag is needed for spell packets,
            // or spells will bug out and glow if spammed.
            if (Settings.ClientSpellDelay > 0)
                Thread.Sleep(Settings.ClientSpellDelay);

            packet.ReadUInt8(); // cast count

            uint spellId = packet.ReadUInt32();

            uint reason = packet.ReadUInt8();
            int arg1 = 0;
            int arg2 = 0;
            if (packet.CanRead())
                arg1 = packet.ReadInt32();
            if (packet.CanRead())
                arg2 = packet.ReadInt32();

            if (GetSession().GameState.CurrentClientSpecialCast != null &&
                GetSession().GameState.CurrentClientSpecialCast.SpellId == spellId)
            {
                CastFailed failed = new();
                failed.SpellID = GetSession().GameState.CurrentClientSpecialCast.SpellId;
                failed.SpellXSpellVisualID = GetSession().GameState.CurrentClientSpecialCast.SpellXSpellVisualId;
                failed.Reason = LegacyVersion.ConvertSpellCastResult(reason);
                failed.CastID = GetSession().GameState.CurrentClientSpecialCast.ServerGUID;
                failed.FailedArg1 = arg1;
                failed.FailedArg2 = arg2;
                SendPacketToClient(failed);
                GetSession().GameState.CurrentClientSpecialCast = null;
            }
            else if (GetSession().GameState.CurrentClientNormalCast != null &&
                    GetSession().GameState.CurrentClientNormalCast.SpellId == spellId)
            {
                if (!GetSession().GameState.CurrentClientNormalCast.HasStarted)
                {
                    SpellPrepare prepare2 = new SpellPrepare();
                    prepare2.ClientCastID = GetSession().GameState.CurrentClientNormalCast.ClientGUID;
                    prepare2.ServerCastID = GetSession().GameState.CurrentClientNormalCast.ServerGUID;
                    SendPacketToClient(prepare2);
                }

                CastFailed failed = new();
                failed.SpellID = GetSession().GameState.CurrentClientNormalCast.SpellId;
                failed.SpellXSpellVisualID = GetSession().GameState.CurrentClientNormalCast.SpellXSpellVisualId;
                failed.Reason = LegacyVersion.ConvertSpellCastResult(reason);
                failed.CastID = GetSession().GameState.CurrentClientNormalCast.ServerGUID;
                failed.FailedArg1 = arg1;
                failed.FailedArg2 = arg2;
                SendPacketToClient(failed);

                GetSession().GameState.CurrentClientNormalCast = null;
                foreach (var pending in GetSession().GameState.PendingClientCasts)
                    GetSession().InstanceSocket.SendCastRequestFailed(pending, false);
                GetSession().GameState.PendingClientCasts.Clear();
            }
        }

        [PacketHandler(Opcode.SMSG_PET_CAST_FAILED)]
        void HandlePetCastFailedTBC(WorldPacket packet)
        {
            // Artificial lag is needed for spell packets,
            // or spells will bug out and glow if spammed.
            if (Settings.ClientSpellDelay > 0)
                Thread.Sleep(Settings.ClientSpellDelay);

            packet.ReadUInt8(); // cast count

            uint spellId = packet.ReadUInt32();

            if (GetSession().GameState.CurrentClientPetCast == null ||
                GetSession().GameState.CurrentClientPetCast.SpellId != spellId)
                return;

            if (!GetSession().GameState.CurrentClientPetCast.HasStarted)
            {
                SpellPrepare prepare2 = new SpellPrepare();
                prepare2.ClientCastID = GetSession().GameState.CurrentClientPetCast.ClientGUID;
                prepare2.ServerCastID = GetSession().GameState.CurrentClientPetCast.ServerGUID;
                SendPacketToClient(prepare2);
            }

            PetCastFailed failed = new PetCastFailed();
            failed.SpellID = spellId;
            uint reason = packet.ReadUInt8();
            failed.Reason = LegacyVersion.ConvertSpellCastResult(reason);
            failed.CastID = GetSession().GameState.CurrentClientPetCast.ServerGUID;

            if (packet.CanRead())
                failed.FailedArg1 = packet.ReadInt32();
            if (packet.CanRead())
                failed.FailedArg2 = packet.ReadInt32();

            SendPacketToClient(failed);

            foreach (var pending in GetSession().GameState.PendingClientPetCasts)
                GetSession().InstanceSocket.SendCastRequestFailed(pending, true);
            GetSession().GameState.PendingClientPetCasts.Clear();
        }

        [PacketHandler(Opcode.SMSG_SPELL_FAILED_OTHER)]
        void HandleSpellFailedOther(WorldPacket packet)
        {
            WowGuid128 casterUnit;
            casterUnit = packet.ReadPackedGuid().To128(GetSession().GameState);

            if (casterUnit == GetSession().GameState.CurrentPlayerGuid)
            {
                // Artificial lag is needed for spell packets,
                // or spells will bug out and glow if spammed.
                if (Settings.ClientSpellDelay > 0)
                    Thread.Sleep(Settings.ClientSpellDelay);
            }

            packet.ReadUInt8(); // Cast Count

            uint spellId = packet.ReadUInt32();
            byte reason = (byte)LegacyVersion.ConvertSpellCastResult(packet.ReadUInt8());

            WowGuid128 castId;
            uint spellVisual;
            if (GetSession().GameState.CurrentPlayerGuid == casterUnit &&
                GetSession().GameState.CurrentClientNormalCast != null &&
                GetSession().GameState.CurrentClientNormalCast.SpellId == spellId)
            {
                castId = GetSession().GameState.CurrentClientNormalCast.ServerGUID;
                spellVisual = GetSession().GameState.CurrentClientNormalCast.SpellXSpellVisualId;
            }
            else if (GetSession().GameState.CurrentPetGuid == casterUnit &&
                     GetSession().GameState.CurrentClientPetCast != null &&
                     GetSession().GameState.CurrentClientPetCast.SpellId == spellId)
            {
                castId = GetSession().GameState.CurrentClientPetCast.ServerGUID;
                spellVisual = GetSession().GameState.CurrentClientPetCast.SpellXSpellVisualId;
            }
            else
            {
                castId = WowGuid128.Create(HighGuidType703.Cast, SpellCastSource.Normal, (uint)GetSession().GameState.CurrentMapId, spellId, spellId + casterUnit.GetCounter());
                spellVisual = GameData.GetSpellVisual(spellId);
            }

            SpellFailure spell = new SpellFailure();
            spell.CasterUnit = casterUnit;
            spell.CastID = castId;
            spell.SpellID = spellId;
            spell.SpellXSpellVisualID = spellVisual;
            spell.Reason = reason;
            SendPacketToClient(spell);

            SpellFailedOther spell2 = new SpellFailedOther();
            spell2.CasterUnit = casterUnit;
            spell2.CastID = castId;
            spell2.SpellID = spellId;
            spell2.SpellXSpellVisualID = spellVisual;
            spell2.Reason = reason;
            SendPacketToClient(spell2);
        }

        [PacketHandler(Opcode.SMSG_SPELL_START)]
        void HandleSpellStart(WorldPacket packet)
        {

            if (GetSession().GameState.CurrentMapId == null)
                return;

            SpellStart spell = new SpellStart();
            spell.Cast = HandleSpellStartOrGo(packet, false);

            const byte FailPendingPlayerCasts = 1;
            const byte FailPendingPetCasts = 2;
            byte failPending = 0;
            if (GetSession().GameState.PendingGameObjectCast != null &&
                GetSession().GameState.CurrentPlayerGuid == spell.Cast.CasterUnit &&
                spell.Cast.Target.Flags.HasAnyFlag(SpellCastTargetFlags.GameObject))
            {
                // Server responded to our CMSG_GAMEOBJ_USE with the real spell
                // Link client's cast ID to server's response
                spell.Cast.SpellXSpellVisualID = GetSession().GameState.PendingGameObjectCast.SpellXSpellVisualId;

                SpellPrepare prepare = new();
                prepare.ClientCastID = GetSession().GameState.PendingGameObjectCast.ClientCastGUID;
                prepare.ServerCastID = spell.Cast.CastID;
                SendPacketToClient(prepare);

                GetSession().GameState.PendingGameObjectCast = null;
                failPending = FailPendingPlayerCasts;
            }
            else if (GetSession().GameState.CurrentPlayerGuid == spell.Cast.CasterUnit &&
                GetSession().GameState.CurrentClientNormalCast != null &&
                GetSession().GameState.CurrentClientNormalCast.SpellId == spell.Cast.SpellID)
            {
                spell.Cast.CastID = GetSession().GameState.CurrentClientNormalCast.ServerGUID;
                spell.Cast.SpellXSpellVisualID = GetSession().GameState.CurrentClientNormalCast.SpellXSpellVisualId;
                GetSession().GameState.CurrentClientNormalCast.HasStarted = true;

                SpellPrepare prepare = new();
                prepare.ClientCastID = GetSession().GameState.CurrentClientNormalCast.ClientGUID;
                prepare.ServerCastID = spell.Cast.CastID;
                SendPacketToClient(prepare);
                failPending = FailPendingPlayerCasts;
            }
            else if (GetSession().GameState.CurrentPetGuid == spell.Cast.CasterUnit &&
                     GetSession().GameState.CurrentClientPetCast != null &&
                     GetSession().GameState.CurrentClientPetCast.SpellId == spell.Cast.SpellID)
            {
                spell.Cast.CastID = GetSession().GameState.CurrentClientPetCast.ServerGUID;
                spell.Cast.SpellXSpellVisualID = GetSession().GameState.CurrentClientPetCast.SpellXSpellVisualId;
                GetSession().GameState.CurrentClientPetCast.HasStarted = true;

                spell.Cast.MissileTrajectory.Pitch = GetSession().GameState.CurrentClientPetCast.MissilePitch;
                spell.Cast.MissileTrajectory.TravelTime = 0;

                SpellPrepare prepare = new();
                prepare.ClientCastID = GetSession().GameState.CurrentClientPetCast.ClientGUID;
                prepare.ServerCastID = spell.Cast.CastID;
                SendPacketToClient(prepare);
                failPending = FailPendingPetCasts;
            }

            SendPacketToClient(spell);

            if (failPending == FailPendingPlayerCasts)
            {
                foreach (var pending in GetSession().GameState.PendingClientCasts)
                    GetSession().InstanceSocket.SendCastRequestFailed(pending, false);
                GetSession().GameState.PendingClientCasts.Clear();
            }
            else if (failPending == FailPendingPetCasts)
            {
                foreach (var pending in GetSession().GameState.PendingClientPetCasts)
                    GetSession().InstanceSocket.SendCastRequestFailed(pending, true);
                GetSession().GameState.PendingClientPetCasts.Clear();
            }
        }

        [PacketHandler(Opcode.SMSG_SPELL_GO)]
        void HandleSpellGo(WorldPacket packet)
        {
            if (GetSession().GameState.CurrentMapId == null)
                return;

            SpellGo spell = new SpellGo();
            spell.Cast = HandleSpellStartOrGo(packet, true);
            if (GetSession().GameState.CurrentPlayerGuid == spell.Cast.CasterUnit &&
                GetSession().GameState.CurrentClientNormalCast != null &&
                GetSession().GameState.CurrentClientNormalCast.SpellId == spell.Cast.SpellID)
            {
                spell.Cast.CastID = GetSession().GameState.CurrentClientNormalCast.ServerGUID;
                spell.Cast.SpellXSpellVisualID = GetSession().GameState.CurrentClientNormalCast.SpellXSpellVisualId;
                GetSession().GameState.CurrentClientNormalCast = null;

            }
            else if (GetSession().GameState.CurrentPlayerGuid == spell.Cast.CasterUnit &&
                GetSession().GameState.CurrentClientSpecialCast != null &&
                GetSession().GameState.CurrentClientSpecialCast.SpellId == spell.Cast.SpellID)
            {
                spell.Cast.CastID = GetSession().GameState.CurrentClientSpecialCast.ServerGUID;
                spell.Cast.SpellXSpellVisualID = GetSession().GameState.CurrentClientSpecialCast.SpellXSpellVisualId;
                GetSession().GameState.CurrentClientSpecialCast = null;

            }
            else if (GetSession().GameState.CurrentClientPetCast != null &&
                     GetSession().GameState.CurrentClientPetCast.PetGUID == spell.Cast.CasterUnit &&
                     GetSession().GameState.CurrentClientPetCast.SpellId == spell.Cast.SpellID)
            {
                spell.Cast.CastID = GetSession().GameState.CurrentClientPetCast.ServerGUID;
                spell.Cast.SpellXSpellVisualID = GetSession().GameState.CurrentClientPetCast.SpellXSpellVisualId;
                GetSession().GameState.CurrentClientPetCast = null;
            }
            if (!spell.Cast.CasterUnit.IsEmpty() && GameData.AuraSpells.Contains((uint)spell.Cast.SpellID))
            {
                foreach (WowGuid128 target in spell.Cast.HitTargets)
                    GetSession().GameState.StoreLastAuraCasterOnTarget(target, (uint)spell.Cast.SpellID, spell.Cast.CasterUnit);
            }

            if (spell.Cast.CasterGUID.GetHighType() == HighGuidType.Vehicle)
            {
                spell.Cast.SpellXSpellVisualID = 0;
                spell.Cast.CastFlags &= ~(uint)CastFlag.AdjustMissile;
                spell.Cast.MissileTrajectory.Pitch = 0;
                spell.Cast.MissileTrajectory.TravelTime = 0;
            }

            SendPacketToClient(spell);
        }

        SpellCastData HandleSpellStartOrGo(WorldPacket packet, bool isSpellGo)
        {
            SpellCastData dbdata = new SpellCastData();

            dbdata.CasterGUID = packet.ReadPackedGuid().To128(GetSession().GameState);
            dbdata.CasterUnit = packet.ReadPackedGuid().To128(GetSession().GameState);

            if (dbdata.CasterUnit == GetSession().GameState.CurrentPlayerGuid)
            {
                // Artificial lag is needed for spell packets,
                // or spells will bug out and glow if spammed.
                if (Settings.ClientSpellDelay > 0)
                    Thread.Sleep(Settings.ClientSpellDelay);
            }

            packet.ReadUInt8(); // cast count

            dbdata.SpellID = packet.ReadInt32();
            dbdata.SpellXSpellVisualID = GameData.GetSpellVisual((uint)dbdata.SpellID);
            dbdata.CastID = WowGuid128.Create(HighGuidType703.Cast, SpellCastSource.Normal, (uint)GetSession().GameState.CurrentMapId, (uint)dbdata.SpellID, (ulong)dbdata.SpellID + dbdata.CasterUnit.GetCounter());

            uint flags;
            flags = packet.ReadUInt32();
            dbdata.CastFlags = flags;

            dbdata.CastTime = packet.ReadUInt32();

            if (isSpellGo)
            {
                var hitCount = packet.ReadUInt8();
                for (var i = 0; i < hitCount; i++)
                {
                    WowGuid128 hitTarget = packet.ReadGuid().To128(GetSession().GameState);
                    dbdata.HitTargets.Add(hitTarget);
                }

                var missCount = packet.ReadUInt8();
                for (var i = 0; i < missCount; i++)
                {
                    WowGuid128 missTarget = packet.ReadGuid().To128(GetSession().GameState);
                    SpellMissInfo missType = (SpellMissInfo)packet.ReadUInt8();
                    SpellMissInfo reflectType = SpellMissInfo.None;
                    if (missType == SpellMissInfo.Reflect)
                        reflectType = (SpellMissInfo)packet.ReadUInt8();

                    dbdata.MissTargets.Add(missTarget);
                    dbdata.MissStatus.Add(new SpellMissStatus(missType, reflectType));
                }
            }

            var targetFlags = (SpellCastTargetFlags)packet.ReadUInt32();
            dbdata.Target.Flags = targetFlags;

            WowGuid128 unitTarget = WowGuid128.Empty;
            if (targetFlags.HasAnyFlag(SpellCastTargetFlags.Unit | SpellCastTargetFlags.CorpseEnemy | SpellCastTargetFlags.GameObject |
                SpellCastTargetFlags.CorpseAlly | SpellCastTargetFlags.UnitMinipet))
                unitTarget = packet.ReadPackedGuid().To128(GetSession().GameState);
            dbdata.Target.Unit = unitTarget;

            WowGuid128 itemTarget = WowGuid128.Empty;
            if (targetFlags.HasAnyFlag(SpellCastTargetFlags.Item | SpellCastTargetFlags.TradeItem))
                itemTarget = packet.ReadPackedGuid().To128(GetSession().GameState);
            dbdata.Target.Item = itemTarget;

            if (targetFlags.HasAnyFlag(SpellCastTargetFlags.SourceLocation))
            {
                dbdata.Target.SrcLocation = new TargetLocation();
                dbdata.Target.SrcLocation.Transport = WowGuid128.Empty;
                dbdata.Target.SrcLocation.Transport = packet.ReadPackedGuid().To128(GetSession().GameState);

                dbdata.Target.SrcLocation.Location = packet.ReadVector3();
            }

            if (targetFlags.HasAnyFlag(SpellCastTargetFlags.DestLocation))
            {
                dbdata.Target.DstLocation = new TargetLocation();
                dbdata.Target.DstLocation.Transport = WowGuid128.Empty;
                dbdata.Target.DstLocation.Transport = packet.ReadPackedGuid().To128(GetSession().GameState);

                dbdata.Target.DstLocation.Location = packet.ReadVector3();
            }

            if (targetFlags.HasAnyFlag(SpellCastTargetFlags.String))
                dbdata.Target.Name = packet.ReadCString();
            if (flags.HasAnyFlag(CastFlag.PredictedPower))
            {
                packet.ReadInt32(); // Rune Cooldown
            }

            if (flags.HasAnyFlag(CastFlag.RuneInfo))
            {
                var spellRuneState = packet.ReadUInt8();
                var playerRuneState = packet.ReadUInt8();

                const int LegacyMaxRunes = 6;
                for (var i = 0; i < LegacyMaxRunes; i++)
                {
                    var mask = 1 << i;
                    if ((mask & spellRuneState) == 0)
                        continue;

                    if ((mask & playerRuneState) != 0)
                        continue;

                    packet.ReadUInt8(); // Rune Cooldown Passed
                }
            }

            if (isSpellGo)
            {
                if (flags.HasAnyFlag(CastFlag.AdjustMissile))
                {
                    dbdata.MissileTrajectory.Pitch = packet.ReadFloat(); // Elevation
                    dbdata.MissileTrajectory.TravelTime = packet.ReadUInt32(); // Delay time
                }
            }

            if (flags.HasAnyFlag(CastFlag.Projectile))
            {
                dbdata.AmmoDisplayId = packet.ReadInt32();
                dbdata.AmmoInventoryType = packet.ReadInt32();
            }
            if (isSpellGo)
            {
                if (flags.HasAnyFlag(CastFlag.VisualChain))
                {
                    packet.ReadInt32();
                    packet.ReadInt32();
                }

                if (targetFlags.HasAnyFlag(SpellCastTargetFlags.DestLocation))
                    packet.ReadInt8(); // Some count

                if (targetFlags.HasAnyFlag(SpellCastTargetFlags.ExtraTargets))
                {
                    var targetCount = packet.ReadInt32();
                    if (targetCount > 0)
                    {
                        TargetLocation location = new();
                        for (var i = 0; i < targetCount; i++)
                        {
                            location.Location = packet.ReadVector3();
                            location.Transport = packet.ReadGuid().To128(GetSession().GameState);
                        }
                        dbdata.TargetPoints.Add(location);
                    }
                }
            }
            else
            {
                if (flags.HasAnyFlag(CastFlag.Immunity))
                {
                    dbdata.Immunities.School = packet.ReadUInt32();
                    dbdata.Immunities.Value = packet.ReadUInt32();
                }

                if (flags.HasAnyFlag(CastFlag.HealPrediction))
                {
                    packet.ReadInt32(); // Predicted Spell ID

                    if (packet.ReadUInt8() == 2)
                        packet.ReadPackedGuid();
                }
            }

            return dbdata;
        }

        [PacketHandler(Opcode.SMSG_CANCEL_AUTO_REPEAT)]
        void HandleCancelAutoRepeat(WorldPacket packet)
        {
            // Artificial lag is needed for spell packets,
            // or spells will bug out and glow if spammed.
            if (Settings.ClientSpellDelay > 0)
                Thread.Sleep(Settings.ClientSpellDelay);

            if (GetSession().GameState.CurrentClientSpecialCast != null &&
                GameData.AutoRepeatSpells.Contains(GetSession().GameState.CurrentClientSpecialCast.SpellId))
            {
                GetSession().GameState.CurrentClientSpecialCast = null;
            }

            CancelAutoRepeat cancel = new CancelAutoRepeat();
            cancel.Guid = packet.ReadPackedGuid().To128(GetSession().GameState);
            SendPacketToClient(cancel);
        }

        [PacketHandler(Opcode.SMSG_SPELL_COOLDOWN)]
        void HandleSpellCooldown(WorldPacket packet)
        {
            SpellCooldownPkt cooldown = new();
            try
            {
                cooldown.Caster = packet.ReadGuid().To128(GetSession().GameState);
                cooldown.Flags = packet.ReadUInt8();
                while (packet.CanRead())
                {
                    SpellCooldownStruct cd = new();
                    cd.SpellID = packet.ReadUInt32();
                    cd.ForcedCooldown = packet.ReadUInt32();
                    cooldown.SpellCooldowns.Add(cd);
                }
            }
            catch (ArgumentOutOfRangeException)
            {
                // wrong structure from arcemu
                // https://github.com/arcemu/arcemu/blob/2_4_3/src/arcemu-world/Spell.cpp#L1554
                packet.ResetReadPos();
                SpellCooldownStruct cd = new();
                cd.SpellID = packet.ReadUInt32();
                cooldown.Caster = packet.ReadPackedGuid().To128(GetSession().GameState);
                cd.ForcedCooldown = packet.ReadUInt32();
                cooldown.SpellCooldowns.Add(cd);
            }
            SendPacketToClient(cooldown);
        }

        [PacketHandler(Opcode.SMSG_COOLDOWN_EVENT)]
        void HandleCooldownEvent(WorldPacket packet)
        {
            CooldownEvent cooldown = new();
            cooldown.SpellID = packet.ReadUInt32();
            WowGuid guid = packet.ReadGuid();
            cooldown.IsPet = guid.GetHighType() == HighGuidType.Pet;
            SendPacketToClient(cooldown);
        }

        [PacketHandler(Opcode.SMSG_CLEAR_COOLDOWN)]
        void HandleClearCooldown(WorldPacket packet)
        {
            ClearCooldown cooldown = new();
            cooldown.SpellID = packet.ReadUInt32();
            WowGuid guid = packet.ReadGuid();
            cooldown.IsPet = guid.GetHighType() == HighGuidType.Pet;
            SendPacketToClient(cooldown);
        }

        [PacketHandler(Opcode.SMSG_COOLDOWN_CHEAT)]
        void HandleCooldownCheat(WorldPacket packet)
        {
            CooldownCheat cooldown = new();
            cooldown.Guid = packet.ReadGuid().To128(GetSession().GameState);
            SendPacketToClient(cooldown);
        }

        [PacketHandler(Opcode.SMSG_SPELL_NON_MELEE_DAMAGE_LOG)]
        void HandleSpellNonMeleeDamageLog(WorldPacket packet)
        {
            SpellNonMeleeDamageLog spell = new();
            spell.TargetGUID = packet.ReadPackedGuid().To128(GetSession().GameState);
            spell.CasterGUID = packet.ReadPackedGuid().To128(GetSession().GameState);
            spell.SpellID = packet.ReadUInt32();
            spell.SpellXSpellVisualID = GameData.GetSpellVisual(spell.SpellID);
            spell.CastID = WowGuid128.Create(HighGuidType703.Cast, SpellCastSource.Normal, (uint)GetSession().GameState.CurrentMapId, spell.SpellID, spell.SpellID + spell.CasterGUID.GetCounter());
            spell.Damage = packet.ReadInt32();
            spell.OriginalDamage = spell.Damage;

            spell.Overkill = packet.ReadInt32();

            byte school = packet.ReadUInt8();

            spell.SchoolMask = school;
            spell.Absorbed = packet.ReadInt32();
            spell.Resisted = packet.ReadInt32();
            spell.Periodic = packet.ReadBool();
            packet.ReadUInt8(); // unused
            spell.ShieldBlock = packet.ReadInt32();
            spell.Flags = (SpellHitType)packet.ReadUInt32();

            bool debugOutput = packet.ReadBool();
            if (debugOutput)
            {
                if (!spell.Flags.HasAnyFlag(SpellHitType.Split))
                {
                    if (spell.Flags.HasAnyFlag(SpellHitType.CritDebug))
                    {
                        packet.ReadFloat(); // roll
                        packet.ReadFloat(); // needed
                    }

                    if (spell.Flags.HasAnyFlag(SpellHitType.HitDebug))
                    {
                        packet.ReadFloat(); // roll
                        packet.ReadFloat(); // needed
                    }

                    if (spell.Flags.HasAnyFlag(SpellHitType.AttackTableDebug))
                    {
                        packet.ReadFloat(); // miss chance
                        packet.ReadFloat(); // dodge chance
                        packet.ReadFloat(); // parry chance
                        packet.ReadFloat(); // block chance
                        packet.ReadFloat(); // glance chance
                        packet.ReadFloat(); // crush chance
                    }
                }
            }

            SendPacketToClient(spell);
        }

        [PacketHandler(Opcode.SMSG_SPELL_HEAL_LOG)]
        void HandleSpellHealLog(WorldPacket packet)
        {
            SpellHealLog spell = new();
            spell.TargetGUID = packet.ReadPackedGuid().To128(GetSession().GameState);
            spell.CasterGUID = packet.ReadPackedGuid().To128(GetSession().GameState);
            spell.SpellID = packet.ReadUInt32();
            spell.HealAmount = packet.ReadInt32();
            spell.OriginalHealAmount = spell.HealAmount;

            spell.OverHeal = packet.ReadUInt32();

            spell.Absorbed = packet.ReadUInt32();

            spell.Crit = packet.ReadBool();
            bool debugOutput = packet.ReadBool();
            if (debugOutput)
            {
                spell.CritRollMade = packet.ReadFloat();
                spell.CritRollNeeded = packet.ReadFloat();
            }

            SendPacketToClient(spell);
        }

        [PacketHandler(Opcode.SMSG_SPELL_PERIODIC_AURA_LOG)]
        void HandleSpellPeriodicAuraLog(WorldPacket packet)
        {
            SpellPeriodicAuraLog spell = new();
            spell.TargetGUID = packet.ReadPackedGuid().To128(GetSession().GameState);
            spell.CasterGUID = packet.ReadPackedGuid().To128(GetSession().GameState);
            spell.SpellID = packet.ReadUInt32();

            var count = packet.ReadInt32();
            for (var i = 0; i < count; i++)
            {
                var aura = (AuraType)packet.ReadUInt32();
                switch (aura)
                {
                    case AuraType.PeriodicDamage:
                    case AuraType.PeriodicDamagePercent:
                    {
                        SpellPeriodicAuraLog.SpellLogEffect effect = new();
                        effect.Effect = (uint)aura;
                        effect.Amount = packet.ReadInt32();
                        effect.OriginalDamage = effect.Amount;

                        effect.OverHealOrKill = packet.ReadUInt32();

                        uint school = packet.ReadUInt32();

                        effect.SchoolMaskOrPower = school;
                        effect.AbsorbedOrAmplitude = packet.ReadUInt32();
                        effect.Resisted = packet.ReadUInt32();

                        effect.Crit = packet.ReadBool();

                        spell.Effects.Add(effect);
                        break;
                    }
                    case AuraType.PeriodicHeal:
                    case AuraType.ObsModHealth:
                    {
                        SpellPeriodicAuraLog.SpellLogEffect effect = new();
                        effect.Effect = (uint)aura;
                        effect.Amount = packet.ReadInt32();
                        effect.OriginalDamage = effect.Amount;

                        effect.OverHealOrKill = packet.ReadUInt32();

                        effect.AbsorbedOrAmplitude = packet.ReadUInt32();

                        effect.Crit = packet.ReadBool();

                        spell.Effects.Add(effect);
                        break;
                    }
                    case AuraType.ObsModPower:
                    case AuraType.PeriodicEnergize:
                    {
                        SpellPeriodicAuraLog.SpellLogEffect effect = new();
                        effect.Effect = (uint)aura;
                        effect.SchoolMaskOrPower = packet.ReadUInt32();
                        effect.Amount = packet.ReadInt32();
                        spell.Effects.Add(effect);
                        break;
                    }
                    case AuraType.PeriodicManaLeech:
                    {
                        SpellPeriodicAuraLog.SpellLogEffect effect = new();
                        effect.Effect = (uint)aura;
                        effect.SchoolMaskOrPower = packet.ReadUInt32();
                        effect.Amount = packet.ReadInt32();
                        packet.ReadFloat(); // Gain multiplier
                        spell.Effects.Add(effect);
                        break;
                    }
                }
            }

            SendPacketToClient(spell);
        }

        [PacketHandler(Opcode.SMSG_SPELL_ENERGIZE_LOG)]
        void HandleSpellEnergizeLog(WorldPacket packet)
        {
            SpellEnergizeLog spell = new();
            spell.TargetGUID = packet.ReadPackedGuid().To128(GetSession().GameState);
            spell.CasterGUID = packet.ReadPackedGuid().To128(GetSession().GameState);
            spell.SpellID = packet.ReadUInt32();
            spell.Type = (PowerType)packet.ReadUInt32();
            spell.Amount = packet.ReadInt32();
            SendPacketToClient(spell);
        }

        [PacketHandler(Opcode.SMSG_SPELL_DELAYED)]
        void HandleSpellDelayed(WorldPacket packet)
        {
            SpellDelayed delay = new();
            delay.CasterGUID = packet.ReadPackedGuid().To128(GetSession().GameState);
            delay.Delay = packet.ReadInt32();
            SendPacketToClient(delay);
        }

        [PacketHandler(Opcode.MSG_CHANNEL_START)]
        void HandleSpellChannelStart(WorldPacket packet)
        {
            SpellChannelStart channel = new();
            channel.CasterGUID = packet.ReadPackedGuid().To128(GetSession().GameState);
            channel.SpellID = packet.ReadUInt32();
            channel.SpellXSpellVisualID = GameData.GetSpellVisual(channel.SpellID);
            channel.Duration = packet.ReadUInt32();
            SendPacketToClient(channel);
        }

        [PacketHandler(Opcode.MSG_CHANNEL_UPDATE)]
        void HandleSpellChannelUpdate(WorldPacket packet)
        {
            SpellChannelUpdate channel = new();
            channel.CasterGUID = packet.ReadPackedGuid().To128(GetSession().GameState);
            channel.TimeRemaining = packet.ReadInt32();
            SendPacketToClient(channel);
        }

        [PacketHandler(Opcode.SMSG_SPELL_DAMAGE_SHIELD)]
        void HandleSpellDamageShield(WorldPacket packet)
        {
            SpellDamageShield spell = new();
            spell.VictimGUID = packet.ReadGuid().To128(GetSession().GameState);
            spell.CasterGUID = packet.ReadGuid().To128(GetSession().GameState);

            spell.SpellID = packet.ReadUInt32();

            spell.Damage = packet.ReadInt32();
            spell.OriginalDamage = spell.Damage;

            spell.OverKill = packet.ReadUInt32();

            uint school = packet.ReadUInt32();

            spell.SchoolMask = school;
            SendPacketToClient(spell);
        }

        [PacketHandler(Opcode.SMSG_ENVIRONMENTAL_DAMAGE_LOG)]
        void HandleEnvironmentalDamageLog(WorldPacket packet)
        {
            EnvironmentalDamageLog damage = new();
            damage.Victim = packet.ReadGuid().To128(GetSession().GameState);
            damage.Type = (EnvironmentalDamage)packet.ReadUInt8();
            damage.Amount = packet.ReadInt32();
            damage.Absorbed = packet.ReadInt32();
            damage.Resisted = packet.ReadInt32();
            SendPacketToClient(damage);
        }

        [PacketHandler(Opcode.SMSG_SPELL_INSTAKILL_LOG)]
        void HandleSpellInstakillLog(WorldPacket packet)
        {
            SpellInstakillLog spell = new();
            spell.CasterGUID = packet.ReadGuid().To128(GetSession().GameState);
            spell.TargetGUID = packet.ReadGuid().To128(GetSession().GameState);
            spell.SpellID = packet.ReadUInt32();
            SendPacketToClient(spell);
        }

        [PacketHandler(Opcode.SMSG_SPELL_DISPELL_LOG)]
        void HandleSpellDispellLog(WorldPacket packet)
        {
            SpellDispellLog spell = new();
            spell.TargetGUID = packet.ReadPackedGuid().To128(GetSession().GameState);
            spell.CasterGUID = packet.ReadPackedGuid().To128(GetSession().GameState);

            spell.DispelledBySpellID = packet.ReadUInt32();

            bool hasDebug;
            hasDebug = packet.ReadBool();

            int count = packet.ReadInt32();
            for (int i = 0; i < count; i++)
            {
                SpellDispellData dispel = new SpellDispellData();
                dispel.SpellID = packet.ReadUInt32();
                dispel.Harmful = packet.ReadBool();
                spell.DispellData.Add(dispel);
            }

            if (hasDebug)
            {
                packet.ReadInt32(); // unk
                packet.ReadInt32(); // unk
            }

            SendPacketToClient(spell);
        }

        [PacketHandler(Opcode.SMSG_PLAY_SPELL_VISUAL)]
        void HandlePlaySpellVisualKit(WorldPacket packet)
        {
            PlaySpellVisualKit spell = new();
            spell.Unit = packet.ReadGuid().To128(GetSession().GameState);
            spell.KitRecID = packet.ReadUInt32();
            SendPacketToClient(spell);
        }

        [PacketHandler(Opcode.SMSG_RESURRECT_REQUEST)]
        void HandleResurrectRequest(WorldPacket packet)
        {
            ResurrectRequest revive = new();
            revive.CasterGUID = packet.ReadGuid().To128(GetSession().GameState);
            revive.CasterVirtualRealmAddress = GetSession().RealmId.GetAddress();
            packet.ReadUInt32(); // Name Length
            revive.Name = packet.ReadCString();
            revive.Sickness = packet.ReadBool();
            revive.UseTimer = packet.ReadBool();
            SendPacketToClient(revive);
        }

        [PacketHandler(Opcode.SMSG_TOTEM_CREATED)]
        void HandleTotemCreated(WorldPacket packet)
        {
            TotemCreated totem = new();
            totem.Slot = packet.ReadUInt8();
            totem.Totem = packet.ReadGuid().To128(GetSession().GameState);
            totem.Duration = packet.ReadUInt32();
            totem.SpellId = packet.ReadUInt32();
            SendPacketToClient(totem);
        }

        [PacketHandler(Opcode.SMSG_SET_FLAT_SPELL_MODIFIER)]
        [PacketHandler(Opcode.SMSG_SET_PCT_SPELL_MODIFIER)]
        void HandleSetSpellModifier(WorldPacket packet)
        {
            byte classIndex = packet.ReadUInt8();
            byte modIndex = packet.ReadUInt8();
            int modValue = packet.ReadInt32();

            if (GetSession().GameState.CurrentPlayerCreateTime != 0)
            {
                SetSpellModifier spell = new SetSpellModifier(packet.GetUniversalOpcode(false));
                SpellModifierInfo mod = new SpellModifierInfo();
                SpellModifierData data = new SpellModifierData();
                data.ClassIndex = classIndex;
                mod.ModIndex = modIndex;
                data.ModifierValue = modValue;
                mod.ModifierData.Add(data);
                spell.Modifiers.Add(mod);
                SendPacketToClient(spell);
            }

            if (packet.GetUniversalOpcode(false) == Opcode.SMSG_SET_FLAT_SPELL_MODIFIER)
                GetSession().GameState.SetFlatSpellMod(modIndex, classIndex, modValue);
            else
                GetSession().GameState.SetPctSpellMod(modIndex, classIndex, modValue);
        }

        [PacketHandler(Opcode.SMSG_AURA_UPDATE)]
        void HandleAuraUpdate(WorldPacket packet)
        {
            var guid = packet.ReadPackedGuid().To128(GetSession().GameState);
            var update = new AuraUpdate(guid, false);

            byte slot = packet.ReadUInt8();
            uint spellId = packet.ReadUInt32();

            if (spellId == 0)
            {
                // Aura removed
                update.Auras.Add(new AuraInfo { Slot = slot, AuraData = null });
                SendPacketToClient(update);
                return;
            }

            var flags = (AuraFlagsWotLK)packet.ReadUInt8();
            byte level = packet.ReadUInt8();
            byte charges = packet.ReadUInt8();

            WowGuid128 casterGuid = null;
            if (!flags.HasFlag(AuraFlagsWotLK.NoCaster))
                casterGuid = packet.ReadPackedGuid().To128(GetSession().GameState);

            int? maxDuration = null;
            int? duration = null;
            if (flags.HasFlag(AuraFlagsWotLK.Duration))
            {
                maxDuration = packet.ReadInt32();
                duration = packet.ReadInt32();
            }

            AuraDataInfo data = new AuraDataInfo();
            data.CastID = WowGuid128.Create(HighGuidType703.Cast, SpellCastSource.Aura,
                (uint)GetSession().GameState.CurrentMapId, spellId, guid.GetCounter());
            data.SpellID = spellId;
            data.SpellXSpellVisualID = GameData.GetSpellVisual(spellId);
            data.Applications = charges > 0 ? charges : (byte)1;
            data.CastLevel = level;
            data.CastUnit = casterGuid;
            data.Duration = maxDuration;
            data.Remaining = duration;
            data.Points = new List<float>();
            data.EstimatedPoints = new List<float>();
            ModernVersion.ConvertAuraFlags((ushort)flags, slot, out var modernFlags, out data.ActiveFlags);
            data.Flags = modernFlags;

            update.Auras.Add(new AuraInfo { Slot = slot, AuraData = data });
            SendPacketToClient(update);
        }

        [PacketHandler(Opcode.SMSG_AURA_UPDATE_ALL)]
        void HandleAuraUpdateAllLegacy(WorldPacket packet)
        {
            var unitGuid = packet.ReadPackedGuid().To128(GetSession().GameState);
            var update = new AuraUpdate(unitGuid, true);

            while (packet.CanRead())
            {
                byte slot = packet.ReadUInt8();
                uint spellId = packet.ReadUInt32();

                if (spellId == 0)
                {
                    // Aura removed - send empty slot
                    update.Auras.Add(new AuraInfo { Slot = slot, AuraData = null });
                    continue;
                }

                var flags = (AuraFlagsWotLK)packet.ReadUInt8();
                byte level = packet.ReadUInt8();
                byte charges = packet.ReadUInt8();

                WowGuid128 casterGuid = null;
                if (!flags.HasFlag(AuraFlagsWotLK.NoCaster))
                    casterGuid = packet.ReadPackedGuid().To128(GetSession().GameState);

                int? maxDuration = null;
                int? duration = null;
                if (flags.HasFlag(AuraFlagsWotLK.Duration))
                {
                    maxDuration = packet.ReadInt32();
                    duration = packet.ReadInt32();
                }

                AuraDataInfo data = new AuraDataInfo();
                data.CastID = WowGuid128.Create(HighGuidType703.Cast, SpellCastSource.Aura, 
                    (uint)GetSession().GameState.CurrentMapId, spellId, unitGuid.GetCounter());
                data.SpellID = spellId;
                data.SpellXSpellVisualID = GameData.GetSpellVisual(spellId);
                data.Applications = charges > 0 ? charges : (byte)1;
                data.CastLevel = level;
                data.CastUnit = casterGuid;
                data.Duration = maxDuration;
                data.Remaining = duration;
                data.Points = new List<float>();
                data.EstimatedPoints = new List<float>();
                ModernVersion.ConvertAuraFlags((ushort)flags, slot, out var modernFlags, out data.ActiveFlags);
                data.Flags = modernFlags;

                const int DiseasedSpellId = 71764;
                if (spellId != DiseasedSpellId) // skip this problematic spell
                    update.Auras.Add(new AuraInfo { Slot = slot, AuraData = data });
            }

            SendPacketToClient(update);
        }

        [PacketHandler(Opcode.SMSG_SPELL_EXECUTE_LOG)]
        void HandleSpellExecuteLog(WorldPacket packet)
        {
            SpellExecuteLog response = new SpellExecuteLog();

            WowGuid64 casterGuid = packet.ReadPackedGuid();
            response.Caster = casterGuid.To128(GetSession().GameState);
            response.SpellID = packet.ReadInt32();

            uint effectCount = packet.ReadUInt32();

            for (int i = 0; i < effectCount; i++)
            {
                SpellLogEffect effect = new SpellLogEffect();
                effect.Effect = packet.ReadInt32();

                // Legacy format: effect type determines what data follows
                // For fishing (effect 50 = SPELL_EFFECT_TRANS_DOOR), it's count + GUIDs
                switch (effect.Effect)
                {
                    case (int)LegacySpellEffect.TransDoor:
                    case (int)LegacySpellEffect.SummonObjectWild:
                    case (int)LegacySpellEffect.SummonObjectSlot1:
                    case (int)LegacySpellEffect.SummonObjectSlot2:
                    case (int)LegacySpellEffect.SummonObjectSlot3:
                    case (int)LegacySpellEffect.SummonObjectSlot4:
                    {
                        uint count = packet.ReadUInt32();
                        for (int j = 0; j < count; j++)
                        {
                            WowGuid64 victim = packet.ReadPackedGuid();
                            effect.GenericVictimTargets.Add(new SpellLogEffectGenericVictimParams
                            {
                                Victim = victim.To128(GetSession().GameState)
                            });
                        }
                        break;
                    }
                    default:
                        Log.Print(LogType.Warn, $"Unhandled SpellExecuteLog effect: {effect.Effect}");
                        break;
                }

                response.Effects.Add(effect);
            }

            SendPacketToClient(response);
        }
    }
}

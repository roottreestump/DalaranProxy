using DalaranProxy.Enums;
using Framework.Logging;
using DalaranProxy.World.Enums;
using DalaranProxy.World.Objects;
using DalaranProxy.World.Server.Packets;
using System;
using System.Collections.Generic;

namespace DalaranProxy.World.Client
{
    public partial class WorldClient
    {
        // Handlers for SMSG opcodes coming from the legacy world server
        [PacketHandler(Opcode.SMSG_PARTY_COMMAND_RESULT)]
        void HandlePartyCommandResult(WorldPacket packet)
        {
            PartyCommandResult party = new PartyCommandResult();
            party.Command = (byte)packet.ReadUInt32();
            party.Name = packet.ReadCString();
            uint partyResult = packet.ReadUInt32();
            party.Result = (byte)partyResult;
            party.ResultData = packet.ReadUInt32();
            SendPacketToClient(party);
        }

        [PacketHandler(Opcode.SMSG_GROUP_DECLINE)]
        void HandleGroupDecline(WorldPacket packet)
        {
            GroupDecline party = new GroupDecline();
            party.Name = packet.ReadCString();
            SendPacketToClient(party);
        }

        [PacketHandler(Opcode.SMSG_PARTY_INVITE)]
        void HandleGroupInvite(WorldPacket packet)
        {
            PartyInvite party = new PartyInvite();
            party.CanAccept = packet.ReadBool();

            var realm = GetSession().RealmManager.GetRealm(GetSession().RealmId);
            party.InviterRealm = new VirtualRealmInfo(realm.Id.GetAddress(), true, false, realm.Name, realm.NormalizedName);

            party.InviterName = packet.ReadCString();
            party.InviterGUID = GetSession().GameState.GetPlayerGuidByName(party.InviterName);
            if (party.InviterGUID == null)
            {
                party.InviterGUID = WowGuid128.Empty;
                party.InviterBNetAccountId = WowGuid128.Empty;
            }
            else
                party.InviterBNetAccountId = GetSession().GetBnetAccountGuidForPlayer(party.InviterGUID);
            party.ProposedRoles = (byte)packet.ReadUInt32();
            var lfgSlotsCount = packet.ReadUInt8();
            for (var i = 0; i < lfgSlotsCount; ++i)
                party.LfgSlots.Add(packet.ReadInt32());
            party.LfgCompletedMask = packet.ReadInt32();

            SendPacketToClient(party);
        }

        [PacketHandler(Opcode.SMSG_GROUP_LIST)]
        void HandleGroupListWotlk(WorldPacket packet)
        {
            // The modern client expects the player in the member list; the legacy server leaves them out.
            PartyUpdate party = new PartyUpdate();
            party.SequenceNum = GetSession().GameState.GroupUpdateCounter++;
            party.PartyFlags = (GroupFlags)(packet.ReadUInt8() & (int)(GroupFlags.Raid | GroupFlags.LfgRestricted | GroupFlags.Lfg));

            bool isRaid = party.PartyFlags.HasFlag(GroupFlags.Raid);
            bool isLfg = party.PartyFlags.HasFlag(GroupFlags.Lfg);

            var ownSubGroup = packet.ReadUInt8();
            var ownGroupFlags = packet.ReadUInt8();
            var ownLfgRoles =  packet.ReadUInt8(); 

            // The modern client keeps a Dungeon Finder group as its INSTANCE group (party index 1,
            // LE_PARTY_CATEGORY_INSTANCE), not the home party. Sent as index 0, IsInGroup(INSTANCE)
            // is false and "Leave Instance Group" silently does nothing.
            party.PartyIndex = (byte)(isLfg || party.PartyFlags.HasFlag(GroupFlags.FakeRaid) ? 1 : 0);

            // Legacy SMSG_GROUP_LIST LFG block (AzerothCore Group.cpp):
            //   uint8  state    -> 2 if the dungeon is finished, else 0
            //   uint32 dungeon  -> the group's assigned dungeon id (raw id, no type byte)
            byte lfgState = 0;
            uint lfgDungeonId = 0;
            int lfgDungeonDifficulty = -1; // -1 = unknown (difficulty block only present when there are other members)
            if (isLfg)
            {
                lfgState = packet.ReadUInt8();
                lfgDungeonId = packet.ReadUInt32();  // Not a GUID
            }

            var legacyGroupGuid = packet.ReadGuid();
            if (isRaid)
            {
                // Use RaidGroup GUID type (0x84)
                party.PartyGUID = legacyGroupGuid.To128AsRaidGroup(GetSession().GameState);
            }
            else
            {
                // Use Party GUID type (0x6C)
                party.PartyGUID = legacyGroupGuid.To128AsParty(GetSession().GameState);
            }

            // The server's own sequence number overrides the local counter
            party.SequenceNum = packet.ReadInt32();

            var membersCount = packet.ReadUInt32();

            if (party.PartyFlags.HasFlag(GroupFlags.Raid))
            {
                party.PartyType = GroupType.PvP;
            }
            else if (membersCount > 0 || party.PartyGUID != WowGuid128.Empty)
            {
                party.PartyType = GroupType.Normal;
            }
            else
            {
                party.PartyType = GroupType.None;
            }

            const byte AllianceFactionGroup = 3; // FactionMasks.Player | FactionMasks.Alliance

            party.MyIndex = -1;

            if (membersCount > 0)
            {
                party.MyIndex = 0;
                PartyPlayerInfo me = new PartyPlayerInfo();
                me.GUID = GetSession().GameState.CurrentPlayerGuid;
                me.Name = GetSession().GameState.GetPlayerName(me.GUID);
                me.Subgroup = ownSubGroup;
                me.Flags = (GroupMemberFlags)ownGroupFlags;
                me.Connected = true;
                me.ClassId = GetSession().GameState.GetUnitClass(me.GUID);
                me.FactionGroup = AllianceFactionGroup; // hardcoded
                party.PlayerList.Add(me);

                for (var i = 0; i < membersCount; i++)
                {
                    var player = new PartyPlayerInfo();
                    player.Name = packet.ReadCString();
                    player.GUID = packet.ReadGuid().To128(GetSession().GameState);
                    player.Connected = packet.ReadUInt8() > 0; // onlineState
                    player.Subgroup = packet.ReadUInt8();
                    player.Flags = (GroupMemberFlags) packet.ReadUInt8();
                    player.RolesAssigned =  packet.ReadUInt8();
                    player.ClassId = GetSession().GameState.GetUnitClass(player.GUID);
                    player.FactionGroup = AllianceFactionGroup; // hardcoded
                    party.PlayerList.Add(player);

                    // Cache the member name. Without it the client can show "Unknown" for party
                    // members / the leader-change message until it separately queries each name.
                    GetSession().GameState.UpdatePlayerCache(player.GUID, new PlayerCache
                    {
                        Name = player.Name,
                        ClassId = player.ClassId,
                    });
                }
            }

            party.LeaderGUID = packet.ReadGuid().To128(GetSession().GameState);
            party.LeaderFactionGroup = AllianceFactionGroup;

            if (membersCount > 0)
            {
                party.LootSettings = new PartyLootSettings();
                party.LootSettings.Method =  (LootMethod) packet.ReadUInt8();

                party.LootSettings.LootMaster = packet.ReadGuid().To128(GetSession().GameState);
                party.LootSettings.Threshold = packet.ReadUInt8();

                party.DifficultySettings = new PartyDifficultySettings();
                // Legacy: 0=Normal, 1=Heroic
                // Modern: 1=Normal, 2=Heroic
                int legacyDungeonDiff = packet.ReadUInt8();
                party.DifficultySettings.DungeonDifficultyID = (DifficultyModern) legacyDungeonDiff + 1;
                lfgDungeonDifficulty = legacyDungeonDiff;

                // Legacy: 0=10N, 1=25N, 2=10H, 3=25H
                // Modern RaidDifficultyID: 14=Normal, 15=Heroic
                // Modern LegacyRaidDifficultyID: 3=10N, 4=25N, 5=10H, 6=25H
                const int LegacyRaid10Heroic = 2;
                const int ModernRaidNormalDifficulty = 14;
                const int ModernRaidHeroicDifficulty = 15;
                int legacyRaidDiff = packet.ReadUInt8();
                party.DifficultySettings.RaidDifficultyID = (DifficultyModern) ((legacyRaidDiff >= LegacyRaid10Heroic) ? ModernRaidHeroicDifficulty : ModernRaidNormalDifficulty);
                party.DifficultySettings.LegacyRaidDifficultyID = (DifficultyModern) legacyRaidDiff + (int)DifficultyModern.Raid10N;

                var dynamicRaidDifficulty = packet.ReadUInt8(); // ignore this
            }

            // The client shows the Dungeon Finder eye and teleport from PartyLFGInfo here, not from
            // SMSG_LFG_UPDATE_STATUS. The server sends a raw dungeon id; the client needs (type << 24) | id,
            // so take the type from the difficulty.
            if (isLfg)
            {
                int dungeonType = lfgDungeonDifficulty >= 1 ? (int)LfgType.Heroic : (int)LfgType.Dungeon;
                uint dungeonEntry = (uint)((dungeonType << LfgSlotTypeShift) | (int)(lfgDungeonId & LfgSlotDungeonIdMask));
                GetSession().GameState.LfgDungeonEntry = dungeonEntry;

                party.LfgInfos = new PartyLFGInfo
                {
                    MyFlags = lfgState,
                    Slot = dungeonEntry,
                    MyRandomSlot = (GetSession().GameState.LastLfgSlots != null &&
                                    GetSession().GameState.LastLfgSlots.Count > 0)
                                       ? (uint)GetSession().GameState.LastLfgSlots[0]
                                       : 0,
                    BootCount = 0,
                    Aborted = false,
                    MyPartialClear = 0,
                    MyGearDiff = 0f,
                    MyStrangerCount = 0,
                    MyKickVoteCount = 0,
                    MyFirstReward = false,
                };

                Log.Print(LogType.Debug, $"[LFG GROUP] isLfg=True state={lfgState} dungeonId={lfgDungeonId} diff={lfgDungeonDifficulty} -> entry=0x{dungeonEntry:X8}, members={membersCount}");
            }

            // A group list with no members means we left the group (AzerothCore sends no LFG flag
            // then), so it must clear the group the client actually has - the instance group if the
            // last one was a Dungeon Finder group.
            var gameState = GetSession().GameState;
            if (membersCount == 0)
            {
                if (gameState.IsInLfgGroup)
                    party.PartyIndex = 1;
                gameState.IsInLfgGroup = false;
            }
            else
            {
                if (gameState.IsInLfgGroup && !isLfg)
                {
                    // LFG group turned into a normal party: drop the old instance group first.
                    PartyUpdate left = new PartyUpdate();
                    left.SequenceNum = party.SequenceNum;
                    left.PartyIndex = 1;
                    left.PartyType = GroupType.None;
                    left.PartyGUID = party.PartyGUID;
                    left.LeaderGUID = WowGuid128.Empty;
                    left.MyIndex = -1;
                    SendPacketToClient(left);
                }
                gameState.IsInLfgGroup = isLfg;
            }
            gameState.CurrentGroups[party.PartyIndex] = membersCount > 0 ? party : null;

            // AzerothCore re-sends the group list on every map change, and the client announces the leader
            // again each time. Skip updates that only differ in SequenceNum.
            string signature = BuildPartyUpdateSignature(party);
            if (signature == GetSession().GameState.LastPartyUpdateSignature)
            {
                Log.Print(LogType.Debug, "[GROUP] Skipping redundant identical SMSG_PARTY_UPDATE (no real change; avoids repeated leader re-announce on map change)");
                return;
            }
            GetSession().GameState.LastPartyUpdateSignature = signature;

            SendPacketToClient(party);
        }

        // Fingerprint of a party update without SequenceNum, to drop redundant re-sends.
        private static string BuildPartyUpdateSignature(PartyUpdate party)
        {
            var sb = new System.Text.StringBuilder();
            sb.Append((int)party.PartyFlags).Append('|')
              .Append((int)party.PartyType).Append('|')
              .Append(party.PartyIndex).Append('|')
              .Append(party.MyIndex).Append('|')
              .Append(party.PartyGUID).Append('|')
              .Append(party.LeaderGUID).Append('#');

            foreach (var p in party.PlayerList)
                sb.Append(p.GUID).Append(',')
                  .Append(p.Name).Append(',')
                  .Append((byte)p.Flags).Append(',')
                  .Append(p.Connected ? 1 : 0).Append(',')
                  .Append(p.Subgroup).Append(',')
                  .Append(p.RolesAssigned).Append(',')
                  .Append((byte)p.ClassId).Append(';');

            sb.Append('#');
            if (party.LfgInfos != null)
                sb.Append(party.LfgInfos.MyFlags).Append(',')
                  .Append(party.LfgInfos.Slot).Append(',')
                  .Append(party.LfgInfos.MyRandomSlot);

            sb.Append('#');
            if (party.LootSettings != null)
                sb.Append((byte)party.LootSettings.Method).Append(',')
                  .Append(party.LootSettings.LootMaster).Append(',')
                  .Append(party.LootSettings.Threshold);

            sb.Append('#');
            if (party.DifficultySettings != null)
                sb.Append((int)party.DifficultySettings.DungeonDifficultyID).Append(',')
                  .Append((int)party.DifficultySettings.RaidDifficultyID).Append(',')
                  .Append((int)party.DifficultySettings.LegacyRaidDifficultyID);

            return sb.ToString();
        }

        [PacketHandler(Opcode.SMSG_GROUP_UNINVITE)]
        void HandleGroupUninvite(WorldPacket packet)
        {
            GroupUninvite party = new GroupUninvite();
            SendPacketToClient(party);
        }

        [PacketHandler(Opcode.SMSG_GROUP_NEW_LEADER)]
        void HandleGroupNewLeader(WorldPacket packet)
        {
            GroupNewLeader party = new GroupNewLeader();
            party.Name = packet.ReadCString();
            party.PartyIndex = GetSession().GameState.GetCurrentPartyIndex();
            SendPacketToClient(party);
        }

        [PacketHandler(Opcode.MSG_RAID_READY_CHECK)]
        void HandleRaidReadyCheck(WorldPacket packet)
        {
            ReadyCheckStarted ready = new ReadyCheckStarted();
            ready.InitiatorGUID = packet.ReadGuid().To128(GetSession().GameState);
            ready.PartyIndex = GetSession().GameState.GetCurrentPartyIndex();
            ready.PartyGUID = GetSession().GameState.GetCurrentGroupGuid();
            SendPacketToClient(ready);
        }

        [PacketHandler(Opcode.MSG_RAID_READY_CHECK_CONFIRM)]
        void HandleRaidReadyCheckConfirm(WorldPacket packet)
        {
            ReadyCheckResponse ready = new ReadyCheckResponse();
            ready.Player = packet.ReadGuid().To128(GetSession().GameState);
            ready.IsReady = packet.ReadBool();
            ready.PartyGUID = GetSession().GameState.GetCurrentGroupGuid();
            SendPacketToClient(ready);

            GetSession().GameState.GroupReadyCheckResponses++;
            if (GetSession().GameState.GroupReadyCheckResponses >= GetSession().GameState.GetCurrentGroupSize())
            {
                GetSession().GameState.GroupReadyCheckResponses = 0;
                ReadyCheckCompleted completed = new ReadyCheckCompleted();
                completed.PartyIndex = GetSession().GameState.GetCurrentPartyIndex();
                completed.PartyGUID = GetSession().GameState.GetCurrentGroupGuid();
                SendPacketToClient(completed);
            }
        }

        [PacketHandler(Opcode.MSG_RAID_READY_CHECK_FINISHED)]
        void HandleRaidReadyCheckFinished(WorldPacket packet)
        {
            ReadyCheckCompleted ready = new ReadyCheckCompleted();
            ready.PartyIndex = GetSession().GameState.GetCurrentPartyIndex();
            ready.PartyGUID = GetSession().GameState.GetCurrentGroupGuid();
            SendPacketToClient(ready);
        }

        [PacketHandler(Opcode.MSG_RAID_TARGET_UPDATE)]
        void HandleRaidTargetUpdate(WorldPacket packet)
        {
            bool isFullUpdate = packet.ReadBool();
            if (isFullUpdate)
            {
                SendRaidTargetUpdateAll update = new SendRaidTargetUpdateAll();
                update.PartyIndex = GetSession().GameState.GetCurrentPartyIndex();
                while (packet.CanRead())
                {
                    sbyte symbol = packet.ReadInt8();
                    WowGuid128 guid = packet.ReadGuid().To128(GetSession().GameState);
                    update.TargetIcons.Add(new Tuple<sbyte, WowGuid128>(symbol, guid));
                }
                SendPacketToClient(update);
            }
            else
            {
                SendRaidTargetUpdateSingle update = new SendRaidTargetUpdateSingle();
                update.PartyIndex = GetSession().GameState.GetCurrentPartyIndex();

                update.ChangedBy = packet.ReadGuid().To128(GetSession().GameState);

                update.Symbol = packet.ReadInt8();
                update.Target = packet.ReadGuid().To128(GetSession().GameState);
                SendPacketToClient(update);
            }
        }

        [PacketHandler(Opcode.SMSG_SUMMON_REQUEST)]
        void HandleSummonRequest(WorldPacket packet)
        {
            SummonRequest summon = new SummonRequest();
            summon.SummonerGUID = packet.ReadGuid().To128(GetSession().GameState);
            summon.SummonerVirtualRealmAddress = GetSession().RealmId.GetAddress();
            summon.AreaID = packet.ReadInt32();
            packet.ReadUInt32(); // time to accept
            SendPacketToClient(summon);
        }

        uint _requestBgPlayerPosCounter = 0;

        private const int PartyMemberAuraMaskBits = 64; // bits in the uint64 aura mask

        [PacketHandler(Opcode.SMSG_PARTY_MEMBER_PARTIAL_STATE)]
        void HandlePartyMemberStatsTbc(WorldPacket packet)
        {
            if (GetSession().GameState.CurrentMapId == (uint)BattlegroundMapID.WarsongGulch &&
               (GetSession().GameState.HasWsgAllyFlagCarrier || GetSession().GameState.HasWsgHordeFlagCarrier))
            {
                const int BgPlayerPositionsRequestInterval = 10;
                if (_requestBgPlayerPosCounter++ > BgPlayerPositionsRequestInterval) // don't spam every time somebody moves
                {
                    WorldPacket packet2 = new WorldPacket(Opcode.MSG_BATTLEGROUND_PLAYER_POSITIONS);
                    SendPacket(packet2);
                    _requestBgPlayerPosCounter = 0;
                }
            }

            PartyMemberPartialState state = new PartyMemberPartialState();
            state.AffectedGUID = packet.ReadPackedGuid().To128(GetSession().GameState);

            var updateFlags = (GroupUpdateFlagWotLK)packet.ReadUInt32();

            if (updateFlags.HasFlag(GroupUpdateFlagWotLK.Status))
                state.StatusFlags = packet.ReadUInt16();// GroupMemberOnlineStatus

            if (updateFlags.HasFlag(GroupUpdateFlagWotLK.CurrentHealth))
                state.CurrentHealth = packet.ReadUInt32();

            if (updateFlags.HasFlag(GroupUpdateFlagWotLK.MaxHealth))
                state.MaxHealth = packet.ReadUInt32();

            if (updateFlags.HasFlag(GroupUpdateFlagWotLK.PowerType))
                state.PowerType = packet.ReadUInt8();

            if (updateFlags.HasFlag(GroupUpdateFlagWotLK.CurrentPower))
                state.CurrentPower = packet.ReadUInt16();

            if (updateFlags.HasFlag(GroupUpdateFlagWotLK.MaxPower))
                state.MaxPower = packet.ReadUInt16();

            if (updateFlags.HasFlag(GroupUpdateFlagWotLK.Level))
                state.Level = packet.ReadUInt16();

            if (updateFlags.HasFlag(GroupUpdateFlagWotLK.Zone))
                state.ZoneID = packet.ReadUInt16();

            if (updateFlags.HasFlag(GroupUpdateFlagWotLK.Position))
            {
                state.Position = new PartyMemberPartialState.Vector3_UInt16();
                state.Position.X = packet.ReadInt16();
                state.Position.Y = packet.ReadInt16();
            }

            if (updateFlags.HasFlag(GroupUpdateFlagWotLK.Auras))
            {
                if (state.Auras == null)
                    state.Auras = new List<PartyMemberAuraStates>();

                var auraMask = packet.ReadUInt64();

                for (byte i = 0; i < LegacyVersion.GetAuraSlotsCount(); ++i)
                {
                    if ((auraMask & (1ul << i)) == 0)
                        continue;

                    PartyMemberAuraStates aura = new PartyMemberAuraStates();
                    aura.SpellId = packet.ReadUInt32();
                    packet.ReadUInt8(); // unk
                    if (aura.SpellId != 0)
                    {
                        aura.ActiveFlags = 1;
                        aura.AuraFlags = (ushort)AuraFlagsModern.Positive;
                    }
                    state.Auras.Add(aura);
                }
            }

            if (updateFlags.HasFlag(GroupUpdateFlagWotLK.PetGuid))
            {
                if (state.Pet == null)
                    state.Pet = new PartyMemberPetStats();
                state.Pet.NewPetGuid = packet.ReadGuid().To128(GetSession().GameState);
            }

            if (updateFlags.HasFlag(GroupUpdateFlagWotLK.PetName))
            {
                if (state.Pet == null)
                    state.Pet = new PartyMemberPetStats();
                state.Pet.NewPetName = packet.ReadCString();
            }

            if (updateFlags.HasFlag(GroupUpdateFlagWotLK.PetModelId))
            {
                if (state.Pet == null)
                    state.Pet = new PartyMemberPetStats();
                state.Pet.DisplayID = packet.ReadUInt16();
            }

            if (updateFlags.HasFlag(GroupUpdateFlagWotLK.PetCurrentHealth))
            {
                if (state.Pet == null)
                    state.Pet = new PartyMemberPetStats();
                state.Pet.Health = packet.ReadUInt32();
            }

            if (updateFlags.HasFlag(GroupUpdateFlagWotLK.PetMaxHealth))
            {
                if (state.Pet == null)
                    state.Pet = new PartyMemberPetStats();
                state.Pet.MaxHealth = packet.ReadUInt32();
            }

            if (updateFlags.HasFlag(GroupUpdateFlagWotLK.PetPowerType))
                packet.ReadUInt8(); // Pet Power Type

            if (updateFlags.HasFlag(GroupUpdateFlagWotLK.PetCurrentPower))
                packet.ReadInt16(); // Pet Current Power

            if (updateFlags.HasFlag(GroupUpdateFlagWotLK.PetMaxPower))
                packet.ReadInt16(); // Pet Max Power

            if (updateFlags.HasFlag(GroupUpdateFlagWotLK.PetAuras))
            {
                if (state.Pet == null)
                    state.Pet = new PartyMemberPetStats();
                if (state.Pet.Auras == null)
                    state.Pet.Auras = new List<PartyMemberAuraStates>();

                var auraMask = packet.ReadUInt64();

                for (byte i = 0; i < LegacyVersion.GetAuraSlotsCount(); ++i)
                {
                    if ((auraMask & (1ul << i)) == 0)
                        continue;

                    PartyMemberAuraStates aura = new PartyMemberAuraStates();
                    aura.SpellId = packet.ReadUInt32();
                    packet.ReadUInt8(); // unk
                    if (aura.SpellId != 0)
                    {
                        aura.ActiveFlags = 1;
                        aura.AuraFlags = (ushort)AuraFlagsModern.Positive;
                    }
                    state.Pet.Auras.Add(aura);
                }
            }

            if (updateFlags.HasFlag(GroupUpdateFlagWotLK.VehicleSeat))
            {
                state.VehicleSeatRecID = packet.ReadUInt32();
            }

            SendPacketToClient(state);
        }

        [PacketHandler(Opcode.SMSG_PARTY_MEMBER_FULL_STATE)]
        void HandlePartyMemberStatsFullWotLK(WorldPacket packet)
        {
            PartyMemberFullState state = new PartyMemberFullState();

            if (GetSession().GameState.IsInBattleground())
            {
                state.PartyType[0] = 0;
                state.PartyType[1] = 2;
            }
            else
            {
                state.PartyType[0] = 1;
                state.PartyType[1] = 0;
            }

            packet.ReadUInt8(); // extra byte at start (arena/bg related)
            state.MemberGuid = packet.ReadPackedGuid().To128(GetSession().GameState);
            var updateFlags = (GroupUpdateFlagWotLK)packet.ReadUInt32();

            if (updateFlags.HasFlag(GroupUpdateFlagWotLK.Status))
                state.StatusFlags = (GroupMemberOnlineStatus)packet.ReadUInt16();

            if (updateFlags.HasFlag(GroupUpdateFlagWotLK.CurrentHealth))
                state.CurrentHealth = packet.ReadInt32();

            if (updateFlags.HasFlag(GroupUpdateFlagWotLK.MaxHealth))
                state.MaxHealth = packet.ReadInt32();

            if (updateFlags.HasFlag(GroupUpdateFlagWotLK.PowerType))
                state.PowerType = packet.ReadUInt8();

            if (updateFlags.HasFlag(GroupUpdateFlagWotLK.CurrentPower))
                state.CurrentPower = packet.ReadUInt16();

            if (updateFlags.HasFlag(GroupUpdateFlagWotLK.MaxPower))
                state.MaxPower = packet.ReadUInt16();

            if (updateFlags.HasFlag(GroupUpdateFlagWotLK.Level))
                state.Level = packet.ReadUInt16();

            if (updateFlags.HasFlag(GroupUpdateFlagWotLK.Zone))
                state.ZoneID = packet.ReadUInt16();

            if (updateFlags.HasFlag(GroupUpdateFlagWotLK.Position))
            {
                state.PositionX = packet.ReadInt16();
                state.PositionY = packet.ReadInt16();
            }

            if (updateFlags.HasFlag(GroupUpdateFlagWotLK.Auras))
            {
                state.Auras = new List<PartyMemberAuraStates>();
                var auraMask = packet.ReadUInt64();

                for (byte i = 0; i < PartyMemberAuraMaskBits; ++i)
                {
                    if ((auraMask & (1ul << i)) == 0)
                        continue;

                    PartyMemberAuraStates aura = new PartyMemberAuraStates();
                    aura.SpellId = packet.ReadUInt32();
                    var flags = packet.ReadUInt8();
                    if (aura.SpellId != 0)
                    {
                        aura.ActiveFlags = 1;
                        aura.AuraFlags = (ushort)AuraFlagsModern.Positive;
                    }
                    state.Auras.Add(aura);
                }
            }

            if (updateFlags.HasFlag(GroupUpdateFlagWotLK.PetGuid))
            {
                state.Pet = state.Pet ?? new PartyMemberPetStats();
                state.Pet.NewPetGuid = packet.ReadGuid().To128(GetSession().GameState);
            }

            if (updateFlags.HasFlag(GroupUpdateFlagWotLK.PetName))
            {
                state.Pet = state.Pet ?? new PartyMemberPetStats();
                state.Pet.NewPetName = packet.ReadCString();
            }

            if (updateFlags.HasFlag(GroupUpdateFlagWotLK.PetModelId))
            {
                state.Pet = state.Pet ?? new PartyMemberPetStats();
                state.Pet.DisplayID = packet.ReadUInt16();
            }

            if (updateFlags.HasFlag(GroupUpdateFlagWotLK.PetCurrentHealth))
            {
                state.Pet = state.Pet ?? new PartyMemberPetStats();
                state.Pet.Health = packet.ReadUInt32();
            }

            if (updateFlags.HasFlag(GroupUpdateFlagWotLK.PetMaxHealth))
            {
                state.Pet = state.Pet ?? new PartyMemberPetStats();
                state.Pet.MaxHealth = packet.ReadUInt32();
            }

            if (updateFlags.HasFlag(GroupUpdateFlagWotLK.PetPowerType))
                packet.ReadUInt8();

            if (updateFlags.HasFlag(GroupUpdateFlagWotLK.PetCurrentPower))
                packet.ReadUInt16();

            if (updateFlags.HasFlag(GroupUpdateFlagWotLK.PetMaxPower))
                packet.ReadUInt16();

            if (updateFlags.HasFlag(GroupUpdateFlagWotLK.PetAuras))
            {
                state.Pet = state.Pet ?? new PartyMemberPetStats();
                state.Pet.Auras = new List<PartyMemberAuraStates>();
                var auraMask = packet.ReadUInt64();

                for (byte i = 0; i < PartyMemberAuraMaskBits; ++i)
                {
                    if ((auraMask & (1ul << i)) == 0)
                        continue;

                    PartyMemberAuraStates aura = new PartyMemberAuraStates();
                    aura.SpellId = packet.ReadUInt32();
                    packet.ReadUInt8();
                    if (aura.SpellId != 0)
                    {
                        aura.ActiveFlags = 1;
                        aura.AuraFlags = (ushort)AuraFlagsModern.Positive;
                    }
                    state.Pet.Auras.Add(aura);
                }
            }

            if (updateFlags.HasFlag(GroupUpdateFlagWotLK.VehicleSeat))
                packet.ReadUInt32(); // vehicle seat

            SendPacketToClient(state);
        }

        [PacketHandler(Opcode.MSG_MINIMAP_PING)]
        void HandleMinimapPing(WorldPacket packet)
        {
            MinimapPing ping = new MinimapPing();
            ping.SenderGUID = packet.ReadGuid().To128(GetSession().GameState);
            ping.Position = packet.ReadVector2();
            SendPacketToClient(ping);
        }

        [PacketHandler(Opcode.MSG_RANDOM_ROLL)]
        void HandleRandomRoll(WorldPacket packet)
        {
            RandomRoll roll = new RandomRoll();
            roll.Min = packet.ReadInt32();
            roll.Max = packet.ReadInt32();
            roll.Result = packet.ReadInt32();
            roll.Roller = packet.ReadGuid().To128(GetSession().GameState);
            roll.RollerWowAccount = GetSession().GetGameAccountGuidForPlayer(roll.Roller);
            SendPacketToClient(roll);
        }

        [PacketHandler(Opcode.SMSG_GROUP_DESTROYED)]
        void HandleLeaveGroup(WorldPacket _packet)
        {
            SendPacketToClient(new GroupDestroyed());
        }
    }
}

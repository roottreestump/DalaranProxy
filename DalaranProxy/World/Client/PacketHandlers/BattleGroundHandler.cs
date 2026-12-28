using Framework.Logging;
using DalaranProxy.Enums;
using DalaranProxy.World.Enums;
using DalaranProxy.World.Objects;
using DalaranProxy.World.Server.Packets;
using System;
using System.Collections.Generic;
using static DalaranProxy.World.Server.Packets.PVPMatchStatisticsMessage;

namespace DalaranProxy.World.Client
{
    public partial class WorldClient
    {

        [PacketHandler(Opcode.SMSG_BATTLEFIELD_LIST)]
        void HandleBattlefieldListWotLK(WorldPacket packet)
        {
            BattlefieldList bglist = new BattlefieldList();
            bglist.BattlemasterGuid = packet.ReadGuid().To128(GetSession().GameState);
            GetSession().GameState.CurrentInteractedWithNPC = bglist.BattlemasterGuid;
            bglist.PvpAnywhere = packet.ReadBool(); // from UI
            bglist.BattlemasterListID = packet.ReadUInt32();
            bglist.MinLevel = packet.ReadUInt8();
            bglist.MaxLevel = packet.ReadUInt8();
            packet.ReadBool(); // Has Win
            packet.ReadInt32(); // Winner Honor Reward
            packet.ReadInt32(); // Winner Arena Reward
            packet.ReadInt32(); // Loser Honor Reward

            if (packet.ReadBool()) // Is random
            {
                bglist.HasRandomWinToday = packet.ReadBool();
                packet.ReadInt32(); // Random Winner Honor Reward
                packet.ReadInt32(); // Random Winner Arena Reward
                packet.ReadInt32(); // Random Loser Honor Reward
            }
            var instancesCount = packet.ReadUInt32();
            for (var i = 0; i < instancesCount; i++)
            {
                int instanceId = packet.ReadInt32();
                bglist.BattlefieldInstances.Add(instanceId);
            }
            SendPacketToClient(bglist);
        }

        [PacketHandler(Opcode.SMSG_BATTLEFIELD_STATUS)]
        void HandleBattlefieldStatusTBC(WorldPacket packet)
        {
            BattlefieldStatusHeader hdr = new BattlefieldStatusHeader();
            hdr.Ticket.Id = 1 + packet.ReadUInt32(); // Queue Slot
            hdr.Ticket.RequesterGuid = GetSession().GameState.CurrentPlayerGuid;
            hdr.Ticket.Time = GetSession().GameState.GetBattleFieldQueueTime(hdr.Ticket.Id);
            hdr.Ticket.Type = RideType.Battlegrounds;

            hdr.ArenaTeamSize = packet.ReadUInt8();
            GetSession().GameState.BattleFieldArenaTypes[hdr.Ticket.Id] = hdr.ArenaTeamSize;
            packet.ReadUInt8(); // unk
            uint battlefieldListId = packet.ReadUInt32();
            packet.ReadUInt16(); // 0x1F90

            if (battlefieldListId != 0)
            {
                hdr.BattlefieldListIDs.Add(battlefieldListId);
                hdr.RangeMin = packet.ReadUInt8();
                hdr.RangeMax = packet.ReadUInt8();

                hdr.InstanceID = packet.ReadUInt32();
                hdr.IsArena = packet.ReadBool();
                BattleGroundStatus status = (BattleGroundStatus)packet.ReadUInt32();
                switch (status)
                {
                    case BattleGroundStatus.WaitQueue:
                    {
                        BattlefieldStatusQueued queue = new BattlefieldStatusQueued();
                        queue.Hdr = hdr;
                        queue.AverageWaitTime = packet.ReadUInt32();
                        queue.WaitTime = packet.ReadUInt32();
                        SendPacketToClient(queue);
                        break;
                    }
                    case BattleGroundStatus.WaitJoin:
                    {
                        BattlefieldStatusNeedConfirmation confirm = new BattlefieldStatusNeedConfirmation();
                        confirm.Hdr = hdr;
                        confirm.Mapid = packet.ReadUInt32();
                        packet.ReadUInt64(); // unk
                        confirm.Timeout = packet.ReadUInt32();
                        SendPacketToClient(confirm);
                        break;
                    }
                    case BattleGroundStatus.InProgress:
                    {
                        BattlefieldStatusActive active = new BattlefieldStatusActive();
                        active.Hdr = hdr;
                        active.Mapid = packet.ReadUInt32();
                        packet.ReadUInt64(); // unk
                        active.ShutdownTimer = packet.ReadUInt32();
                        active.StartTimer = packet.ReadUInt32();
                        active.ArenaFaction = packet.ReadUInt8();
                        if (active.ShutdownTimer == 0)
                        {
                            BattlegroundInit init = new BattlegroundInit();
                            init.Milliseconds = 1154756799;
                            SendPacketToClient(init);
                        }
                        SendPacketToClient(active);
                        break;
                    }
                    default:
                    {
                        Log.Print(LogType.Error, $"Unexpected BG status {status}.");
                        break;
                    }
                }
            }
            else
            {
                BattlefieldStatusFailed failed = new BattlefieldStatusFailed();
                failed.Ticket = hdr.Ticket;
                failed.Reason = 30;
                failed.BattlefieldListId = GetSession().GameState.GetBattleFieldQueueType(hdr.Ticket.Id);
                SendPacketToClient(failed);
                GetSession().GameState.BattleFieldQueueTimes.Remove(hdr.Ticket.Id);
            }
            GetSession().GameState.StoreBattleFieldQueueType(hdr.Ticket.Id, battlefieldListId);
        }

        // Result of joining a battleground or arena queue
        [PacketHandler(Opcode.SMSG_GROUP_JOINED_BATTLEGROUND)]
        void HandleGroupJoinedBattleground(WorldPacket packet)
        {
            int result = packet.ReadInt32();
            if (result > 0 || result == -1) // joined (battleground id), or refused without a message
                return;

            BattlefieldStatusFailed failed = new BattlefieldStatusFailed();
            // Ticket id 0: a real one would remove that queue in the client.
            failed.Ticket.RequesterGuid = GetSession().GameState.CurrentPlayerGuid;
            failed.Ticket.Type = RideType.Battlegrounds;
            failed.BattlefieldListId = GetSession().GameState.LastBattlefieldJoinType;
            // The modern client uses the same reasons without the minus sign, up to 11.
            failed.Reason = result switch
            {
                -11 or -12 => 35, // Join as a group failed (the server doesn't say which player)
                -13 => 14, // Using the dungeon system
                -14 => 15, // In a random battleground queue
                -15 => 16, // Random battleground while in another queue
                _ => -result
            };
            SendPacketToClient(failed);
        }

        [PacketHandler(Opcode.MSG_PVP_LOG_DATA)]
        void HandlePvPLogDataTBC(WorldPacket packet)
        {
            PVPMatchStatisticsMessage pvp = new PVPMatchStatisticsMessage();
            if (packet.ReadBool()) // Has Arena Teams
            {
                pvp.ArenaTeams = new ArenaTeamsInfo();
                pvp.ArenaTeams.Guids[0] = WowGuid128.Empty;
                pvp.ArenaTeams.Guids[1] = WowGuid128.Empty;

                const int ArenaTeamsCount = 2;
                for (int i = 0; i < ArenaTeamsCount; i++)
                {
                    packet.ReadUInt32(); // Rating Lost
                    packet.ReadUInt32(); // Rating gained
                    packet.ReadUInt32(); // MMR
                }

                for (int i = 0; i < ArenaTeamsCount; i++)
                {
                    pvp.ArenaTeams.Names[i] = packet.ReadCString();
                }
            }

            if (packet.ReadBool()) // Has Winner
                pvp.Winner = packet.ReadUInt8();

            int count = packet.ReadInt32();
            for (int i = 0; i < count; i++)
            {
                PVPMatchPlayerStatistics player = new PVPMatchPlayerStatistics();
                player.PlayerGUID = packet.ReadGuid().To128(GetSession().GameState);
                player.Kills = packet.ReadUInt32();

                if (pvp.ArenaTeams == null)
                {
                    player.Honor = new();
                    player.Honor.HonorKills = packet.ReadUInt32();
                    player.Honor.Deaths = packet.ReadUInt32();
                    player.Honor.ContributionPoints = packet.ReadUInt32();
                }
                else
                {
                    player.Faction = packet.ReadBool();
                    pvp.PlayerCount[player.Faction ? 1 : 0]++;
                }

                player.DamageDone = packet.ReadUInt32();
                player.HealingDone = packet.ReadUInt32();

                int statsCount = packet.ReadInt32();
                for (int j = 0; j < statsCount; j++)
                    player.Stats.Add(packet.ReadUInt32());

                PlayerCache cache;
                if (GetSession().GameState.CachedPlayers.TryGetValue(player.PlayerGUID, out cache))
                {
                    player.Sex = cache.SexId;
                    player.PlayerRace = cache.RaceId;
                    player.PlayerClass = cache.ClassId;

                    if (pvp.ArenaTeams == null)
                        player.Faction = GameData.IsAllianceRace(cache.RaceId);
                }
                else
                {
                    player.Sex = Gender.Male;
                    player.PlayerRace = Race.Human;
                    player.PlayerClass = Class.Warrior;
                }
                pvp.Statistics.Add(player);
            }
            SendPacketToClient(pvp);
        }

        BattlegroundPlayerPosition ReadBattlegroundPlayerPosition(WorldPacket packet)
        {
            BattlegroundPlayerPosition position = new BattlegroundPlayerPosition();
            position.Guid = packet.ReadGuid().To128(GetSession().GameState);
            position.Pos = packet.ReadVector2();
            return position;
        }

        [PacketHandler(Opcode.MSG_BATTLEGROUND_PLAYER_POSITIONS)]
        void HandleBattlegroundPlayerPositionsTBC(WorldPacket packet)
        {
            BattlegroundPlayerPositions bglist = new BattlegroundPlayerPositions();
            uint teamMembersCount = packet.ReadUInt32();
            uint flagCarriersCount = packet.ReadUInt32();
            for (uint i = 0; i < teamMembersCount; i++)
            {
                ReadBattlegroundPlayerPosition(packet);
            }
            GetSession().GameState.FlagCarrierGuids.Clear();
            for (uint i = 0; i < flagCarriersCount; i++)
            {
                var position = ReadBattlegroundPlayerPosition(packet);

                if (GetSession().GameState.IsAlliancePlayer(position.Guid))
                {
                    position.IconID = 1;
                    position.ArenaSlot = 3;
                }
                else
                {
                    position.IconID = 2;
                    position.ArenaSlot = 2;
                }

                bglist.FlagCarriers.Add(position);
                GetSession().GameState.FlagCarrierGuids.Add(position.Guid);
            }
            SendPacketToClient(bglist);
        }

        [PacketHandler(Opcode.SMSG_BATTLEGROUND_PLAYER_JOINED)]
        [PacketHandler(Opcode.SMSG_BATTLEGROUND_PLAYER_LEFT)]
        void HandleBattlegroundPlayerLeftOrJoined(WorldPacket packet)
        {
            BattlegroundPlayerLeftOrJoined player = new BattlegroundPlayerLeftOrJoined(packet.GetUniversalOpcode(false));
            player.Guid = packet.ReadGuid().To128(GetSession().GameState);
            SendPacketToClient(player);
        }

        [PacketHandler(Opcode.SMSG_AREA_SPIRIT_HEALER_TIME)]
        void HandleAreaSpiritHealerTime(WorldPacket packet)
        {
            AreaSpiritHealerTime healer = new AreaSpiritHealerTime();
            healer.HealerGuid = packet.ReadGuid().To128(GetSession().GameState);
            healer.TimeLeft = packet.ReadUInt32();
            SendPacketToClient(healer);
        }

        [PacketHandler(Opcode.SMSG_PVP_CREDIT)]
        void HandlePvPCredit(WorldPacket packet)
        {
            PvPCredit credit = new PvPCredit();
            credit.OriginalHonor = packet.ReadInt32();
            credit.Target = packet.ReadGuid().To128(GetSession().GameState);
            credit.Rank = packet.ReadUInt32();
            SendPacketToClient(credit);
        }

        [PacketHandler(Opcode.SMSG_PLAYER_SKINNED)]
        void HandlePlayerSkinned(WorldPacket packet)
        {
            PlayerSkinned skinned = new PlayerSkinned();
            if (packet.CanRead())
                skinned.FreeRepop = packet.ReadBool();
            SendPacketToClient(skinned);
        }
    }
}

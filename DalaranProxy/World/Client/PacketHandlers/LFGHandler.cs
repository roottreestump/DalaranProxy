using Framework.Constants;
using Framework.Logging;
using DalaranProxy.Enums;
using DalaranProxy.World;
using DalaranProxy.World.Enums;
using DalaranProxy.World.Objects;
using DalaranProxy.World.Server.Packets;
using System;
using System.Collections.Generic;

namespace DalaranProxy.World.Client
{
    // LfgUpdateType values as sent by the legacy 3.3.5 server (AzerothCore LFG.h).
    // The modern LfgUpdateType enum uses different numbers.
    public enum LegacyLfgUpdateType : byte
    {
        Default = 0,
        LeaderUnk1 = 1,
        RolecheckAborted = 4,
        JoinQueue = 5,
        RolecheckFailed = 6,
        RemovedFromQueue = 7,
        ProposalFailed = 8,
        ProposalDeclined = 9,
        GroupFound = 10,
        AddedToQueue = 12,
        ProposalBegin = 13,
        UpdateStatus = 14,
        GroupMemberOffline = 15,
        GroupDisbandUnk16 = 16,
    }

    public partial class WorldClient
    {
        // An LFGDungeons slot is encoded as (type << 24) | dungeonId.
        private const int LfgSlotTypeShift = 24;
        private const int LfgSlotDungeonIdMask = 0xFFFFFF;

        private static LfgLockStatusType ConvertLegacyLockStatus(uint legacyStatus) 
            => (LfgLockStatusType)legacyStatus;

        [PacketHandler(Opcode.SMSG_LFG_PLAYER_INFO)]
        void HandleLfgPlayerInfo(WorldPacket packet)
        {
            var modernPacket = new LfgPlayerInfo();

            byte randomDungeonCount = packet.ReadUInt8();

            for (int i = 0; i < randomDungeonCount; i++)
            {
                var dungeonInfo = new LfgPlayerDungeonInfo();

                uint dungeonEntry = packet.ReadUInt32();  // Dungeon ID + Type
                bool done = packet.ReadUInt8() != 0;
                uint rewardMoney = packet.ReadUInt32();
                uint rewardXP = packet.ReadUInt32();
                uint unknown1 = packet.ReadUInt32();      // Always 0
                uint unknown2 = packet.ReadUInt32();      // Always 0

                byte itemCount = packet.ReadUInt8();
                var rewardItems = new List<LfgPlayerQuestRewardItem>();
                for (int j = 0; j < itemCount; j++)
                {
                    uint itemId = packet.ReadUInt32();
                    uint displayId = packet.ReadUInt32();  // Not used in modern format
                    uint count = packet.ReadUInt32();

                    rewardItems.Add(new LfgPlayerQuestRewardItem((int)itemId, (int)count));
                }

                dungeonInfo.Slot = (int)dungeonEntry;

                // Completion tracking - WotLK only has simple done/not done
                dungeonInfo.CompletionQuantity = done ? 1 : 0;
                dungeonInfo.CompletionLimit = 1;
                dungeonInfo.CompletionCurrencyID = 0;
                dungeonInfo.SpecificQuantity = 0;
                dungeonInfo.SpecificLimit = 0;
                dungeonInfo.OverallQuantity = 0;
                dungeonInfo.OverallLimit = 0;
                dungeonInfo.PurseWeeklyQuantity = 0;
                dungeonInfo.PurseWeeklyLimit = 0;
                dungeonInfo.PurseQuantity = 0;
                dungeonInfo.PurseLimit = 0;
                dungeonInfo.Quantity = 0;
                dungeonInfo.CompletedMask = 0;
                dungeonInfo.EncounterMask = 0;

                // FirstReward = eligible for first-time reward (i.e., NOT done)
                dungeonInfo.FirstReward = !done;
                dungeonInfo.ShortageEligible = false;

                dungeonInfo.Rewards = new LfgPlayerQuestReward
                {
                    Mask = 0,  // Role mask - 0 means available for all roles
                    RewardMoney = (int)rewardMoney,
                    RewardXP = (int)rewardXP,
                    Item = rewardItems,
                    Currency = new List<LfgPlayerQuestRewardCurrency>(),
                    BonusCurrency = new List<LfgPlayerQuestRewardCurrency>(),
                    RewardSpellID = null,
                    Unused1 = null,
                    Unused2 = null,
                    Honor = null
                };

                // No shortage rewards in WotLK
                dungeonInfo.ShortageReward = new List<LfgPlayerQuestReward>();

                modernPacket.Dungeons.Add(dungeonInfo);
            }

            uint lockCount = packet.ReadUInt32();

            // PlayerGuid is null for the player's own info
            modernPacket.BlackList.PlayerGuid = null;

            for (int i = 0; i < lockCount; i++)
            {
                uint lockDungeonEntry = packet.ReadUInt32();
                uint lockStatus = packet.ReadUInt32();

                var reason = ConvertLegacyLockStatus(lockStatus);

                // SubReason1/2 provide context (required level vs current level, etc.)
                // Legacy doesn't send this info, so we set reasonable defaults
                int subReason1 = 0;  // Required value (level/ilvl)
                int subReason2 = 0;  // Player's current value

                modernPacket.BlackList.Slot.Add(new LFGBlackListSlot(
                    (int)lockDungeonEntry,
                    reason,
                    subReason1,
                    subReason2,
                    0                       // SoftLock
                ));
            }

            // Titan Rune dungeons exist only in 3.4.3
            foreach (int dungeonId in LfgConstants.TitanRuneDungeonIds)
            {
                int slot = (LfgConstants.LFG_TYPE_HEROIC << LfgSlotTypeShift) | dungeonId;

                modernPacket.BlackList.Slot.Add(new LFGBlackListSlot(
                    slot,
                    LfgLockStatusType.InsufficientExpansion,
                    0, 0, 0
                ));
            }

            // Random queue options (Type 6 - Random)
            foreach (int dungeonId in LfgConstants.TitanRuneRandomIds)
            {
                int slot = (LfgConstants.LFG_TYPE_RANDOM << LfgSlotTypeShift) | dungeonId;

                modernPacket.BlackList.Slot.Add(new LFGBlackListSlot(
                    slot,
                    LfgLockStatusType.InsufficientExpansion,
                    0, 0, 0
                ));
            }

            SendPacketToClient(modernPacket);
        }


        private static byte MapLfgUpdateType(byte legacyType)
        {
            // The two clients number LfgUpdateType differently, so translate every value.
            // Example: legacy UpdateStatus (14) is SuspendedQueue in 3.4.3.
            return legacyType switch
            {
                (byte)LegacyLfgUpdateType.Default            => (byte)LfgUpdateType.Default,
                (byte)LegacyLfgUpdateType.LeaderUnk1         => (byte)LfgUpdateType.LeaderUnk1,
                (byte)LegacyLfgUpdateType.RolecheckAborted   => (byte)LfgUpdateType.RolecheckAborted,
                (byte)LegacyLfgUpdateType.JoinQueue          => (byte)LfgUpdateType.JoinQueue,
                (byte)LegacyLfgUpdateType.RolecheckFailed    => (byte)LfgUpdateType.RolecheckFailed,
                (byte)LegacyLfgUpdateType.RemovedFromQueue   => (byte)LfgUpdateType.RemovedFromQueue,
                (byte)LegacyLfgUpdateType.ProposalFailed     => (byte)LfgUpdateType.ProposalFailed,
                (byte)LegacyLfgUpdateType.ProposalDeclined   => (byte)LfgUpdateType.ProposalDeclined,
                (byte)LegacyLfgUpdateType.GroupFound         => (byte)LfgUpdateType.GroupFound,
                (byte)LegacyLfgUpdateType.AddedToQueue       => (byte)LfgUpdateType.AddedToQueue,
                (byte)LegacyLfgUpdateType.ProposalBegin      => (byte)LfgUpdateType.ProposalBegin,
                (byte)LegacyLfgUpdateType.UpdateStatus       => (byte)LfgUpdateType.UpdateStatus,
                (byte)LegacyLfgUpdateType.GroupMemberOffline => (byte)LfgUpdateType.GroupMemberOffline,
                (byte)LegacyLfgUpdateType.GroupDisbandUnk16  => (byte)LfgUpdateType.GroupDisbandUnk16,
                _  => legacyType
            };
        }

        private static byte MapLfgProposalState(byte legacyState)
        {
            // Success and failed are swapped: legacy 1 = failed, 2 = success; modern 1 = success, 2 = failed.
            return legacyState switch
            {
                1 => 2,
                2 => 1,
                _ => legacyState
            };
        }

        [PacketHandler(Opcode.SMSG_LFG_UPDATE_PLAYER)]
        [PacketHandler(Opcode.SMSG_LFG_UPDATE_PARTY)]
        void HandleLfgUpdatePlayerOrParty(WorldPacket packet)
        {
            byte updateType = packet.ReadUInt8();
            byte hasExtra = packet.ReadUInt8();
            bool isPartyPacket = packet.GetUniversalOpcode(false) == Opcode.SMSG_LFG_UPDATE_PARTY;


            var modernPacket = new LFGUpdateStatus();

            // Use stored queue join time if available, otherwise current time
            // The client uses this time to identify which queue instance to update
            long ticketTime = GetSession().GameState.LfgQueueJoinTime > 0 
                ? GetSession().GameState.LfgQueueJoinTime 
                : DateTimeOffset.UtcNow.ToUnixTimeSeconds();

            modernPacket.Ticket = new RideTicket
            {
                Id = 0,
                RequesterGuid = GetSession().GameState.CurrentPlayerGuid,
                Type = RideType.Lfg,
                Time = ticketTime,
            };
            modernPacket.SubType = LfgConstants.LFG_TYPE_DUNGEON;
            modernPacket.Reason = MapLfgUpdateType(updateType);
            modernPacket.Slots = new List<int>();
            modernPacket.SuspendedPlayers = new List<WowGuid128>();
            modernPacket.QueueMapID = 0;
            modernPacket.IsParty = isPartyPacket;

            // No queue message for proposal endings (8, 9, 10), or for a removal after a group was found
            // (LfgQueueJoinTime is already cleared then). A real leave must show one.
            modernPacket.NotifyUI = (updateType != (byte)LegacyLfgUpdateType.RemovedFromQueue || GetSession().GameState.LfgQueueJoinTime > 0) && updateType != (byte)LegacyLfgUpdateType.ProposalFailed && updateType != (byte)LegacyLfgUpdateType.ProposalDeclined && updateType != (byte)LegacyLfgUpdateType.GroupFound;
            modernPacket.Joined = false;

            if (updateType == (byte)LegacyLfgUpdateType.RemovedFromQueue)
            {
                GetSession().GameState.LfgQueueJoinTime = 0;
                // AzerothCore also sends this right before the dungeon teleport; LfgDungeonMapId is still 0 then.
                GetSession().GameState.LfgDungeonMapId = 0;
                GetSession().GameState.LfgDungeonEntry = 0;
            }
            // LfgJoined is true except for RemovedFromQueue (matches CypherCore)
            modernPacket.LfgJoined = updateType != (byte)LegacyLfgUpdateType.RemovedFromQueue;
            modernPacket.Queued = false;
            modernPacket.Unused = false;

            if (hasExtra != 0)
            {
                byte join = 0;
                byte queued;

                if (isPartyPacket)
                {
                    join = packet.ReadUInt8();
                    queued = packet.ReadUInt8();
                    packet.ReadUInt8(); // five unknown bytes, always 0
                    packet.ReadUInt8();
                    packet.ReadUInt8();
                    packet.ReadUInt8();
                    packet.ReadUInt8();
                }
                else
                {
                    queued = packet.ReadUInt8();
                    packet.ReadUInt8(); // two unknown bytes, always 0
                    packet.ReadUInt8();
                }

                byte dungeonCount = packet.ReadUInt8();

                List<uint> legacyDungeons = new List<uint>();
                for (int i = 0; i < dungeonCount; i++)
                {
                    uint dungeonEntry = packet.ReadUInt32();
                    legacyDungeons.Add(dungeonEntry);
                }

                string comment = packet.ReadCString();

                if (legacyDungeons.Count > 0)
                {
                    foreach (var dungeon in legacyDungeons)
                    {
                        // The client needs (type << 24) | id. In the dungeon the server sends a raw specific id, so use
                        // the typed entry from SMSG_GROUP_LIST; tagging it Random would show as queued.
                        uint storedEntry = GetSession().GameState.LfgDungeonEntry;
                        int encodedSlot;
                        if (updateType == (byte)LegacyLfgUpdateType.UpdateStatus && storedEntry != 0 && (storedEntry & LfgSlotDungeonIdMask) == (dungeon & LfgSlotDungeonIdMask))
                            encodedSlot = (int)storedEntry;
                        else
                            encodedSlot = (LfgConstants.LFG_TYPE_RANDOM << LfgSlotTypeShift) | (int)dungeon;
                        modernPacket.Slots.Add(encodedSlot);
                    }
                    GetSession().GameState.LastLfgSlots = modernPacket.Slots;
                }
                else if (GetSession().GameState.LastLfgSlots != null)
                {
                    foreach (var slot in GetSession().GameState.LastLfgSlots)
                    {
                        modernPacket.Slots.Add(slot);
                    }
                }


                modernPacket.RequestedRoles = (byte)GetSession().GameState.LastLfgRoles;

                modernPacket.Queued = queued != 0;
                // For PARTY packet, use the join flag; for PLAYER packet, infer from dungeonCount
                modernPacket.Joined = isPartyPacket ? (join != 0) : (dungeonCount > 0);

                // Store the queue join time when entering the queue
                // This time is used in RideTicket to identify the queue instance
                if (modernPacket.Queued && GetSession().GameState.LfgQueueJoinTime == 0)
                {
                    GetSession().GameState.LfgQueueJoinTime = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
                    modernPacket.Ticket.Time = GetSession().GameState.LfgQueueJoinTime;
                }
            }
            else
            {
                // No extra data in legacy packet, but we may need to set flags for certain states

                // Status 14 without slots, on purpose: with slots the client announces "You are now queued"
                // while the player is already in the dungeon.
                if (updateType == (byte)LegacyLfgUpdateType.UpdateStatus)
                {
                    modernPacket.RequestedRoles = (byte)GetSession().GameState.LastLfgRoles;
                    modernPacket.Joined = true;
                }
                // For proposal-ending states, include slots and roles
                // For GROUP_FOUND (10), also set Joined=True since player is now in dungeon
                else if ((updateType == (byte)LegacyLfgUpdateType.ProposalFailed || updateType == (byte)LegacyLfgUpdateType.ProposalDeclined || updateType == (byte)LegacyLfgUpdateType.GroupFound) &&
                    GetSession().GameState.LastLfgSlots != null)
                {
                    foreach (var slot in GetSession().GameState.LastLfgSlots)
                    {
                        modernPacket.Slots.Add(slot);
                    }
                    modernPacket.RequestedRoles = (byte)GetSession().GameState.LastLfgRoles;

                    if (updateType == (byte)LegacyLfgUpdateType.GroupFound)
                    {
                        modernPacket.Joined = true;
                        modernPacket.LfgJoined = true;
                    }
                }
            }

            if (updateType == (byte)LegacyLfgUpdateType.ProposalFailed || updateType == (byte)LegacyLfgUpdateType.ProposalDeclined || updateType == (byte)LegacyLfgUpdateType.GroupFound)
            {
                GetSession().GameState.LfgQueueJoinTime = 0;
            }

            // The client needs a non-zero QueueMapID to show "in dungeon" and the teleport option instead of
            // a paused queue. The server never sends the real map for a random queue, so it's known only after
            // entering; until then any other map works, as the server picks the teleport target.
            if (updateType == (byte)LegacyLfgUpdateType.UpdateStatus && modernPacket.Joined && !modernPacket.Queued)
            {
                uint dungeonMap = GetSession().GameState.LfgDungeonMapId;
                if (dungeonMap == 0)
                {
                    // Logged in inside the dungeon: no NEW_WORLD was seen, so the current instance map is the dungeon.
                    const uint EasternKingdomsMapId = 0;
                    const uint KalimdorMapId = 1;
                    const uint OutlandMapId = 530;
                    const uint NorthrendMapId = 571;
                    const uint UtgardeKeepMapId = 574;
                    const uint UtgardePinnacleMapId = 575;

                    uint cur = GetSession().GameState.CurrentMapId ?? 0;
                    bool curIsInstance = cur != EasternKingdomsMapId && cur != KalimdorMapId && cur != OutlandMapId && cur != NorthrendMapId;
                    if (curIsInstance)
                    {
                        dungeonMap = cur;
                        GetSession().GameState.LfgDungeonMapId = cur; // remember for the rest of the session
                    }
                    else
                    {
                        // Group formed but not teleported yet: any non-zero map other than the current one works.
                        dungeonMap = cur == UtgardeKeepMapId ? UtgardePinnacleMapId : UtgardeKeepMapId;
                    }
                }
                modernPacket.QueueMapID = (int)dungeonMap;
            }

            // Don't send the in-dungeon status: the client asks after every world change and would announce
            // "You are now queued" each time. The party update keeps the eye and teleport working.
            if (updateType == (byte)LegacyLfgUpdateType.UpdateStatus && modernPacket.Joined && !modernPacket.Queued)
            {
                return;
            }


            SendPacketToClient(modernPacket);
        }

        [PacketHandler(Opcode.SMSG_LFG_QUEUE_STATUS)]
        void HandleLfgQueueStatus(WorldPacket packet)
        {
            uint dungeonId = packet.ReadUInt32();
            uint avgWaitTime = (uint)packet.ReadInt32();
            uint waitTime = (uint)packet.ReadInt32();
            uint waitTimeTank = (uint)packet.ReadInt32();
            uint waitTimeHealer = (uint)packet.ReadInt32();
            uint waitTimeDps = (uint)packet.ReadInt32();
            byte tankNeeded = packet.ReadUInt8();
            byte healerNeeded = packet.ReadUInt8();
            byte dpsNeeded = packet.ReadUInt8();
            uint queuedTime = packet.ReadUInt32();

            var modernPacket = new LFGQueueStatus();

            long ticketTime = GetSession().GameState.LfgQueueJoinTime > 0 
                ? GetSession().GameState.LfgQueueJoinTime 
                : DateTimeOffset.UtcNow.ToUnixTimeSeconds();

            modernPacket.Ticket = new RideTicket
            {
                Id = 0,
                RequesterGuid = GetSession().GameState.CurrentPlayerGuid,
                Type = RideType.Lfg,
                Time = ticketTime,
            };
            modernPacket.Slot = dungeonId;
            modernPacket.AvgWaitTimeMe = waitTime;
            modernPacket.AvgWaitTime = avgWaitTime;
            modernPacket.AvgWaitTimeByRole = [waitTimeTank, waitTimeHealer, waitTimeDps];
            modernPacket.LastNeeded = [tankNeeded, healerNeeded, dpsNeeded];
            modernPacket.QueuedTime = new Seconds((int)queuedTime);

            if (GetSession().GameState.LastLfgSlots != null && GetSession().GameState.LastLfgSlots.Count > 0)
            {
                modernPacket.Slot = (uint)GetSession().GameState.LastLfgSlots[0];
            }
            else
            {
                // Fallback: encode as normal dungeon
                modernPacket.Slot = (LfgConstants.LFG_TYPE_DUNGEON << LfgSlotTypeShift) | dungeonId;
            }

            SendPacketToClient(modernPacket);
        }

        [PacketHandler(Opcode.SMSG_LFG_ROLE_CHECK_UPDATE)]
        void HandleLfgRoleCheckUpdate(WorldPacket packet)
        {
            uint roleCheckStatus = packet.ReadUInt32();
            byte isBeginning = packet.ReadUInt8();
            byte dungeonCount = packet.ReadUInt8();

            List<uint> dungeons = new List<uint>();
            for (int i = 0; i < dungeonCount; i++)
            {
                dungeons.Add(packet.ReadUInt32());
            }

            byte memberCount = packet.ReadUInt8();
            var members = new List<LFGRoleCheckUpdateMember>();

            for (int i = 0; i < memberCount; i++)
            {

                var guid = packet.ReadGuid().To128(GetSession().GameState);
                byte ready = packet.ReadUInt8();
                uint rolesDesired = packet.ReadUInt32();  // AzerothCore sends roles as uint32, not uint8
                var level = packet.ReadUInt8();
                var roleCheckComplete = ready != 0;
                var member = new LFGRoleCheckUpdateMember(guid, (byte)rolesDesired, level, roleCheckComplete);
                members.Add(member);
            }

            var modernPacket = new LFGRoleCheckUpdate();
            modernPacket.PartyIndex = 0;
            modernPacket.RoleCheckStatus = (byte)roleCheckStatus;
            modernPacket.JoinSlots = dungeons.ConvertAll(d => (int)d);
            modernPacket.BgQueueIDs = new List<ulong>();
            modernPacket.GroupFinderActivityID = 0;
            modernPacket.Members = members;
            modernPacket.IsBeginning = isBeginning != 0;

            SendPacketToClient(modernPacket);
        }

        [PacketHandler(Opcode.SMSG_LFG_PROPOSAL_UPDATE)]
        void HandleLfgProposalUpdate(WorldPacket packet)
        {
            uint dungeonId = packet.ReadUInt32();
            byte state = packet.ReadUInt8();
            uint proposalId = packet.ReadUInt32();
            uint encountersMask = packet.ReadUInt32();
            byte silent = packet.ReadUInt8();
            byte playerCount = packet.ReadUInt8();

            byte mappedState = MapLfgProposalState(state);

            var players = new List<LFGProposalUpdatePlayer>();
            for (int i = 0; i < playerCount; i++)
            {
                var player = new LFGProposalUpdatePlayer();
                player.Roles = (byte)packet.ReadUInt32(); // AzerothCore sends as uint32
                player.Me = packet.ReadUInt8() != 0;
                bool inDungeon = packet.ReadUInt8() != 0;
                player.SameParty = packet.ReadUInt8() != 0;
                player.MyParty = player.SameParty;
                player.Responded = packet.ReadUInt8() != 0;
                player.Accepted = packet.ReadUInt8() != 0;
                players.Add(player);

            }

            var modernPacket = new LFGProposalUpdate();

            long ticketTime = GetSession().GameState.LfgQueueJoinTime > 0 
                ? GetSession().GameState.LfgQueueJoinTime 
                : DateTimeOffset.UtcNow.ToUnixTimeSeconds();

            modernPacket.Ticket = new RideTicket
            {
                Id = 0,
                RequesterGuid = GetSession().GameState.CurrentPlayerGuid,
                Type = RideType.Lfg,
                Time = ticketTime,
            };
            modernPacket.InstanceID = 0;
            modernPacket.ProposalID = (int)proposalId;

            // The client matches proposals by queue slot, not by the assigned dungeon the server sends.
            if (GetSession().GameState.LastLfgSlots != null && GetSession().GameState.LastLfgSlots.Count > 0)
            {
                modernPacket.Slot = GetSession().GameState.LastLfgSlots[0];
            }
            else
            {
                // Fallback: AzerothCore sends dungeonId already encoded as (type << 24 | id)
                modernPacket.Slot = (int)dungeonId;
            }

            modernPacket.State = (LfgProposalState)mappedState;
            modernPacket.CompletedMask = encountersMask;
            modernPacket.EncounterMask = encountersMask;
            modernPacket.Players = players;
            modernPacket.Unused = 0;
            modernPacket.ValidCompletedMask = true;
            modernPacket.ProposalSilent = silent != 0;
            modernPacket.IsRequeue = false;

            SendPacketToClient(modernPacket);
        }

        private static LfgJoinResultEnum ConvertLegacyJoinResult(uint result) => result switch
        {
            0 => LfgJoinResultEnum.Ok,
            1 => LfgJoinResultEnum.RoleCheckFailed,
            2 => LfgJoinResultEnum.GroupFull,
            5 => LfgJoinResultEnum.NoSlots,
            6 => LfgJoinResultEnum.NoSlots, // a party member doesn't meet the requirements; no known value of its own
            7 => LfgJoinResultEnum.MismatchedSlots,
            8 => LfgJoinResultEnum.PartyPlayersFromDifferentRealms,
            9 => LfgJoinResultEnum.MembersNotPresent,
            10 => LfgJoinResultEnum.GetInfoTimeout,
            11 => LfgJoinResultEnum.InvalidSlot,
            12 => LfgJoinResultEnum.DeserterPlayer,
            13 => LfgJoinResultEnum.DeserterParty,
            14 => LfgJoinResultEnum.RandomCooldownPlayer,
            15 => LfgJoinResultEnum.RandomCooldownParty,
            16 => LfgJoinResultEnum.TooManyMembers,
            17 => LfgJoinResultEnum.CantUseDungeons,
            _ => LfgJoinResultEnum.NoLfgObject // 4: internal error
        };

        [PacketHandler(Opcode.SMSG_LFG_JOIN_RESULT)]
        void HandleLfgJoinResult(WorldPacket packet)
        {
            // Legacy format:
            // uint32 result
            // uint32 state
            // only for some failures (AzerothCore: result 6, party doesn't meet requirements):
            //   uint8 playerCount
            //   for each player:
            //     uint64 guid
            //     uint32 lockCount
            //     for each lock:
            //       uint32 dungeonId
            //       uint32 lockStatus

            uint result = packet.ReadUInt32();
            uint state = packet.ReadUInt32();

            var modernPacket = new LFGJoinResult();
            modernPacket.Ticket = RideTicket.CreateDefault(GetSession().GameState.CurrentPlayerGuid);
            modernPacket.Result = (byte)ConvertLegacyJoinResult(result);
            modernPacket.ResultDetail = (byte)state;
            modernPacket.BlackList = new List<LFGBlackListPkt>();
            modernPacket.BlackListNames = new List<string>();

            if (packet.CanRead()) // most failures end after the state
            {
                byte playerCount = packet.ReadUInt8();
                for (int i = 0; i < playerCount; i++)
                {
                    var guid = packet.ReadGuid();
                    uint lockCount = packet.ReadUInt32();

                    var blackList = new LFGBlackListPkt();
                    blackList.PlayerGuid = guid.To128(GetSession().GameState);
                    blackList.Slot = new List<LFGBlackListSlot>();

                    for (int j = 0; j < lockCount; j++)
                    {
                        uint dungeonId = packet.ReadUInt32();
                        uint lockStatus = packet.ReadUInt32();

                        blackList.Slot.Add(new LFGBlackListSlot(
                            (int)dungeonId,
                            ConvertLegacyLockStatus(lockStatus),
                            0, 0, 0
                        ));
                    }

                    modernPacket.BlackList.Add(blackList);
                }
            }

            SendPacketToClient(modernPacket);
        }

        [PacketHandler(Opcode.SMSG_LFG_BOOT_PROPOSAL_UPDATE)]
        void HandleLfgBootPlayer(WorldPacket packet)
        {
            var modernPacket = new LfgBootPlayer();
            modernPacket.Info.VoteInProgress = packet.ReadUInt8() != 0;
            modernPacket.Info.VotePassed = packet.ReadUInt8() != 0;
            modernPacket.Info.MyVoteCompleted = packet.ReadUInt8() != 0;
            modernPacket.Info.MyVote = packet.ReadUInt8() != 0;
            modernPacket.Info.Target = packet.ReadGuid().To128(GetSession().GameState);
            modernPacket.Info.TotalVotes = packet.ReadUInt32();
            modernPacket.Info.BootVotes = packet.ReadUInt32();
            modernPacket.Info.TimeLeft = new Seconds((int)packet.ReadUInt32());
            modernPacket.Info.VotesNeeded = packet.ReadUInt32();
            modernPacket.Info.Reason = packet.ReadCString();

            SendPacketToClient(modernPacket);
        }

        [PacketHandler(Opcode.SMSG_LFG_PLAYER_REWARD)]
        void HandleLfgPlayerReward(WorldPacket packet)
        {
            uint randomDungeonId = packet.ReadUInt32();
            uint actualDungeonId = packet.ReadUInt32();

            var modernPacket = new LFGPlayerReward();
            modernPacket.QueuedSlot = (int)randomDungeonId;
            modernPacket.ActualSlot = (int)actualDungeonId;
            modernPacket.RewardMoney = packet.ReadInt32();
            modernPacket.AddedXP = packet.ReadInt32();

            byte itemCount = packet.ReadUInt8();
            modernPacket.Rewards = new List<LFGPlayerRewards>();

            for (int i = 0; i < itemCount; i++)
            {
                var reward = new LFGPlayerRewards();
                uint itemId = packet.ReadUInt32();
                uint displayId = packet.ReadUInt32();
                reward.Quantity = (int)packet.ReadUInt32();
                reward.BonusQuantity = packet.ReadUInt8(); // isBonusReward
                if (itemId > 0)
                {
                    reward.RewardItem = new();
                    reward.RewardItem.ItemID = itemId;
                }

                reward.RewardCurrency = null;
                modernPacket.Rewards.Add(reward);
            }

            SendPacketToClient(modernPacket);
        }

        [PacketHandler(Opcode.SMSG_LFG_TELEPORT_DENIED)]
        void HandleLfgTeleportDenied(WorldPacket packet)
        {
            uint reason = packet.ReadUInt32();

            var modernPacket = new LfgTeleportDenied((LfgTeleportResult)(reason & 0x0F)); 

            SendPacketToClient(modernPacket);
        }

        [PacketHandler(Opcode.SMSG_LFG_OFFER_CONTINUE)]
        void HandleLfgOfferContinue(WorldPacket packet)
        {
            uint dungeonEntry = packet.ReadUInt32();

            var modernPacket = new LfgOfferContinue((int)dungeonEntry);

            SendPacketToClient(modernPacket);
        }

        [PacketHandler(Opcode.SMSG_LFG_PARTY_INFO)]
        void HandleLfgPartyInfo(WorldPacket packet)
        {
            var modernPacket = new LfgPartyInfo();
            modernPacket.Player = new List<LFGBlackList>();

            byte memberCount = packet.ReadUInt8();
            for (int i = 0; i < memberCount; i++)
            {
                var guid = packet.ReadGuid();
                uint lockCount = packet.ReadUInt32();

                var blackList = new LFGBlackList();
                blackList.PlayerGuid = guid.To128(GetSession().GameState);
                blackList.Slot = new List<LFGBlackListSlot>();

                for (int j = 0; j < lockCount; j++)
                {
                    uint dungeonEntry = packet.ReadUInt32();
                    uint lockStatus = packet.ReadUInt32();

                    blackList.Slot.Add(new LFGBlackListSlot(
                        (int)dungeonEntry,
                        ConvertLegacyLockStatus(lockStatus),
                        0, 0, 0
                    ));
                }

                modernPacket.Player.Add(blackList);
            }

            SendPacketToClient(modernPacket);
        }

        [PacketHandler(Opcode.SMSG_LFG_ROLE_CHOSEN)]
        void HandleRoleChosen(WorldPacket packet)
        {
            var guid = packet.ReadGuid();
            byte accepted = packet.ReadUInt8();
            var roles = (LfgRoles) packet.ReadUInt32();

            var modernPacket = new RoleChosen();
            modernPacket.Player = guid.To128(GetSession().GameState);
            modernPacket.RoleMask = roles;
            modernPacket.Accepted = accepted != 0;

            SendPacketToClient(modernPacket);
        }
    }
}
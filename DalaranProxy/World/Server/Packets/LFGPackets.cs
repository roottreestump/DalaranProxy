using Framework.Constants;
using System;
using System.Collections.Generic;
using DalaranProxy.World.Enums;

namespace DalaranProxy.World.Server.Packets
{
    class DFJoin : ClientPacket
    {
        public DFJoin(WorldPacket packet) : base(packet) { }

        public override void Read()
        {
            QueueAsGroup = _worldPacket.HasBit();
            bool hasPartyIndex = _worldPacket.HasBit();
            Mercenary = _worldPacket.HasBit();
            Roles = (LfgRoles)_worldPacket.ReadUInt8();
            var slotsCount = _worldPacket.ReadInt32();

            if (hasPartyIndex)
                PartyIndex = _worldPacket.ReadUInt8();

            for (var i = 0; i < slotsCount; ++i) // Slots
                Slots.Add(_worldPacket.ReadInt32());
        }

        public bool QueueAsGroup;
        public bool Mercenary;       // Always false in 7.2.5
        public byte? PartyIndex;
        public LfgRoles Roles;
        public List<int> Slots = new();
    }

    class DFLeave : ClientPacket
    {
        public DFLeave(WorldPacket packet) : base(packet) { }

        public override void Read()
        {
            Ticket.Read(_worldPacket);
        }

        public RideTicket Ticket = new();
    }

    class DFProposalResponse : ClientPacket
    {
        public DFProposalResponse(WorldPacket packet) : base(packet) { }

        public override void Read()
        {
            Ticket.Read(_worldPacket);
            InstanceID = _worldPacket.ReadInt64();
            ProposalID = _worldPacket.ReadInt32();
            Accepted = _worldPacket.HasBit();
        }

        public RideTicket Ticket = new();
        public long InstanceID;
        public int ProposalID;
        public bool Accepted;
    }

    class DFSetRoles : ClientPacket
    {
        public DFSetRoles(WorldPacket packet) : base(packet) { }

        public override void Read()
        {
            bool hasPartyIndex = _worldPacket.HasBit();
            RolesDesired = (LfgRoles)_worldPacket.ReadUInt32();
            if (hasPartyIndex)
                PartyIndex = _worldPacket.ReadUInt8();
        }

        public LfgRoles RolesDesired;
        public byte? PartyIndex;
    }

    class DFBootPlayerVote : ClientPacket
    {
        public DFBootPlayerVote(WorldPacket packet) : base(packet) { }

        public override void Read()
        {
            Vote = _worldPacket.HasBit();
        }

        public bool Vote;
    }

    class DFTeleport : ClientPacket
    {
        public DFTeleport(WorldPacket packet) : base(packet) { }

        public override void Read()
        {
            TeleportOut = _worldPacket.HasBit();
        }

        public bool TeleportOut;
    }

    class DFGetSystemInfo : ClientPacket
    {
        public DFGetSystemInfo(WorldPacket packet) : base(packet) { }

        public override void Read()
        {
            Player = _worldPacket.HasBit();
            if (_worldPacket.HasBit())
                PartyIndex = _worldPacket.ReadUInt8();
        }

        public byte? PartyIndex;
        public bool Player;
    }

    class DFGetJoinStatus : ClientPacket
    {
        public DFGetJoinStatus(WorldPacket packet) : base(packet) { }

        public override void Read() { }
    }

    class LfgPlayerInfo : ServerPacket
    {
        public LfgPlayerInfo() : base(Opcode.SMSG_LFG_PLAYER_INFO, ConnectionType.Instance) { }

        public override void Write()
        {
            _worldPacket.WriteInt32(Dungeons.Count);
            BlackList.Write(_worldPacket);

            foreach (var dungeonInfo in Dungeons)
                dungeonInfo.Write(_worldPacket);
        }

        public LFGBlackList BlackList = new();
        public List<LfgPlayerDungeonInfo> Dungeons = new();
    }

    class LfgPartyInfo : ServerPacket
    {
        public LfgPartyInfo() : base(Opcode.SMSG_LFG_PARTY_INFO, ConnectionType.Instance) { }

        public override void Write()
        {
            _worldPacket.WriteInt32(Player.Count);
            foreach (var blackList in Player)
                blackList.Write(_worldPacket);
        }

        public List<LFGBlackList> Player = new();
    }

    class LFGUpdateStatus : ServerPacket
    {
        public LFGUpdateStatus() : base(Opcode.SMSG_LFG_UPDATE_STATUS) { }

        public override void Write()
        {
            Ticket.Write(_worldPacket);

            _worldPacket.WriteUInt8(SubType);
            _worldPacket.WriteUInt8(Reason);
            _worldPacket.WriteInt32(Slots.Count);
            _worldPacket.WriteUInt8(RequestedRoles);
            _worldPacket.WriteInt32(SuspendedPlayers.Count);
            _worldPacket.WriteInt32(QueueMapID);

            foreach (var slot in Slots)
                _worldPacket.WriteInt32(slot);

            foreach (var player in SuspendedPlayers)
                _worldPacket.WritePackedGuid128(player);

            // The 3.4.3 client reads NotifyUI first; without it the queue messages stay silent
            _worldPacket.WriteBit(NotifyUI);
            _worldPacket.WriteBit(IsParty);
            _worldPacket.WriteBit(Joined);
            _worldPacket.WriteBit(LfgJoined);
            _worldPacket.WriteBit(Queued);
            _worldPacket.WriteBit(Unused);

            _worldPacket.FlushBits();
        }

        public RideTicket Ticket = new();
        public byte SubType;
        public byte Reason;
        public List<int> Slots = new();
        public byte RequestedRoles;
        public List<WowGuid128> SuspendedPlayers = new();
        public int QueueMapID;
        public bool NotifyUI;
        public bool IsParty;
        public bool Joined;
        public bool LfgJoined;
        public bool Queued;
        public bool Unused;
    }

    class RoleChosen : ServerPacket
    {
        public RoleChosen() : base(Opcode.SMSG_ROLE_CHOSEN) { }

        public override void Write()
        {
            _worldPacket.WritePackedGuid(Player);
            _worldPacket.WriteUInt8((byte)RoleMask);
            _worldPacket.WriteBit(Accepted);
            _worldPacket.FlushBits();
        }

        public WowGuid128 Player;
        public LfgRoles RoleMask;
        public bool Accepted;
    }

    class LFGRoleCheckUpdate : ServerPacket
    {
        public LFGRoleCheckUpdate() : base(Opcode.SMSG_LFG_ROLE_CHECK_UPDATE) { }

        public override void Write()
        {
            _worldPacket.WriteUInt8(PartyIndex);
            _worldPacket.WriteUInt8(RoleCheckStatus);
            _worldPacket.WriteInt32(JoinSlots.Count);
            _worldPacket.WriteInt32(BgQueueIDs.Count);
            _worldPacket.WriteInt32(GroupFinderActivityID);
            _worldPacket.WriteInt32(Members.Count);

            foreach (var slot in JoinSlots)
                _worldPacket.WriteInt32(slot);

            foreach (ulong bgQueueID in BgQueueIDs)
                _worldPacket.WriteUInt64(bgQueueID);

            _worldPacket.WriteBit(IsBeginning);
            _worldPacket.WriteBit(IsRequeue);
            _worldPacket.FlushBits();

            foreach (var member in Members)
                member.Write(_worldPacket);
        }

        public byte PartyIndex;
        public byte RoleCheckStatus;
        public List<int> JoinSlots = new();
        public List<ulong> BgQueueIDs = new();
        public int GroupFinderActivityID = 0;
        public List<LFGRoleCheckUpdateMember> Members = new();
        public bool IsBeginning;
        public bool IsRequeue;
    }

    class LFGJoinResult : ServerPacket
    {
        public LFGJoinResult() : base(Opcode.SMSG_LFG_JOIN_RESULT) { }

        public override void Write()
        {
            Ticket.Write(_worldPacket);

            _worldPacket.WriteUInt8(Result);
            _worldPacket.WriteUInt8(ResultDetail);
            _worldPacket.WriteInt32(BlackList.Count);
            _worldPacket.WriteInt32(BlackListNames.Count);

            foreach (LFGBlackListPkt blackList in BlackList)
                blackList.Write(_worldPacket);

            foreach (string str in BlackListNames)
                _worldPacket.WriteBits(str.GetByteCount() + 1, 24);

            foreach (string str in BlackListNames)
                if (!str.IsEmpty())
                    _worldPacket.WriteCString(str);
        }

        public RideTicket Ticket = new();
        public byte Result;
        public byte ResultDetail;
        public List<LFGBlackListPkt> BlackList = new();
        public List<string> BlackListNames = new();
    }

    class LFGQueueStatus : ServerPacket
    {
        public LFGQueueStatus() : base(Opcode.SMSG_LFG_QUEUE_STATUS) { }

        public override void Write()
        {
            Ticket.Write(_worldPacket);

            _worldPacket.WriteUInt32(Slot);
            _worldPacket.WriteUInt32(AvgWaitTimeMe);
            _worldPacket.WriteUInt32(AvgWaitTime);

            for (int i = 0; i < LfgRoleCount; i++)
            {
                _worldPacket.WriteUInt32(AvgWaitTimeByRole[i]);
                _worldPacket.WriteUInt8(LastNeeded[i]);
            }

            _worldPacket.WriteInt32(QueuedTime);
        }

        public RideTicket Ticket;
        public uint Slot;
        public uint AvgWaitTimeMe;
        public uint AvgWaitTime;
        private const int LfgRoleCount = 3;   // tank, healer, damage
        public uint[] AvgWaitTimeByRole = new uint[LfgRoleCount];
        public byte[] LastNeeded = new byte[LfgRoleCount];
        public Seconds QueuedTime;
    }

    public struct LFGPlayerRewards
    {
        public LFGPlayerRewards(int id, int quantity, int bonusQuantity, bool isCurrency)
        {
            Quantity = quantity;
            BonusQuantity = bonusQuantity;
            RewardItem = null;
            RewardCurrency = null;

            if (!isCurrency)
            {
                RewardItem = new();
                RewardItem.ItemID = (uint)id;
            }
            else
            {
                RewardCurrency = id;
            }
        }

        public void Write(WorldPacket data)
        {
            data.WriteBit(RewardItem != null);
            data.WriteBit(RewardCurrency.HasValue);

            if (RewardItem != null)
                RewardItem.Write(data);

            data.WriteInt32(Quantity);
            data.WriteInt32(BonusQuantity);

            if (RewardCurrency.HasValue)
                data.WriteInt32(RewardCurrency.Value);
        }

        public ItemInstance RewardItem;
        public int? RewardCurrency;
        public int Quantity;
        public int BonusQuantity;
    }

    class LFGPlayerReward : ServerPacket
    {
        public LFGPlayerReward() : base(Opcode.SMSG_LFG_PLAYER_REWARD) { }

        public override void Write()
        {
            _worldPacket.WriteInt32(QueuedSlot);
            _worldPacket.WriteInt32(ActualSlot);
            _worldPacket.WriteInt32(RewardMoney);
            _worldPacket.WriteInt32(AddedXP);
            _worldPacket.WriteInt32(Rewards.Count);

            foreach (var reward in Rewards)
                reward.Write(_worldPacket);
        }

        public int QueuedSlot;
        public int ActualSlot;
        public int RewardMoney;
        public int AddedXP;
        public List<LFGPlayerRewards> Rewards = new();
    }

    class LfgBootPlayer : ServerPacket
    {
        public LfgBootPlayer() : base(Opcode.SMSG_LFG_BOOT_PLAYER, ConnectionType.Instance) { }

        public override void Write()
        {
            Info.Write(_worldPacket);
        }

        public LfgBootInfo Info = new();
    }

    class LFGProposalUpdate : ServerPacket
    {
        public LFGProposalUpdate() : base(Opcode.SMSG_LFG_PROPOSAL_UPDATE) { }

        public override void Write()
        {
            Ticket.Write(_worldPacket);

            _worldPacket.WriteInt64(InstanceID);
            _worldPacket.WriteInt32(ProposalID);
            _worldPacket.WriteInt32(Slot);
            _worldPacket.WriteInt8((sbyte)State);
            _worldPacket.WriteUInt32(CompletedMask);
            _worldPacket.WriteUInt32(EncounterMask);
            _worldPacket.WriteInt32(Players.Count);
            _worldPacket.WriteUInt8(Unused);
            _worldPacket.WriteBit(ValidCompletedMask);
            _worldPacket.WriteBit(ProposalSilent);
            _worldPacket.WriteBit(IsRequeue);
            _worldPacket.FlushBits();

            foreach (var player in Players)
                player.Write(_worldPacket);
        }

        public RideTicket Ticket;
        public long InstanceID;
        public int ProposalID;
        public int Slot;
        public LfgProposalState State;
        public uint CompletedMask;
        public uint EncounterMask;
        public byte Unused;
        public bool ValidCompletedMask;
        public bool ProposalSilent;
        public bool IsRequeue;
        public List<LFGProposalUpdatePlayer> Players = new();
    }

    class LfgDisabled : ServerPacket
    {
        public LfgDisabled() : base(Opcode.SMSG_LFG_DISABLED, ConnectionType.Instance) { }

        public override void Write() { }
    }

    class LfgOfferContinue : ServerPacket
    {
        public LfgOfferContinue(int slot) : base(Opcode.SMSG_LFG_OFFER_CONTINUE, ConnectionType.Instance)
        {
            Slot = slot;
        }

        public override void Write()
        {
            _worldPacket.WriteInt32(Slot);
        }

        public int Slot;
    }

    class LfgTeleportDenied : ServerPacket
    {
        public LfgTeleportDenied(LfgTeleportResult reason) : base(Opcode.SMSG_LFG_TELEPORT_DENIED, ConnectionType.Instance)
        {
            Reason = reason;
        }

        public override void Write()
        {
            _worldPacket.WriteBits((byte)Reason, 4);
            _worldPacket.FlushBits();
        }

        public LfgTeleportResult Reason;
    }

    //Structs
    public class LFGBlackListSlot
    {   
        public int Slot;
        public LfgLockStatusType Reason;
        public int SubReason1;
        public int SubReason2;
        public int SoftLock;

        public LFGBlackListSlot(int slot, LfgLockStatusType reason, int subReason1, int subReason2, int softLock)
        {
            Slot = slot;
            Reason = reason;
            SubReason1 = subReason1;
            SubReason2 = subReason2;
            SoftLock = softLock;
        }

        public void Write(WorldPacket data)
        {
            data.WriteInt32(Slot);
            data.WriteInt32((int)Reason);
            data.WriteInt32(SubReason1);
            data.WriteInt32(SubReason2);
            data.WriteInt32(SoftLock);
        }
    }

    public class LFGBlackList
    {     
        public WowGuid128? PlayerGuid;
        public List<LFGBlackListSlot> Slot = new();

        public void Write(WorldPacket data)
        {
            data.WriteBit(PlayerGuid != null);
            data.WriteInt32(Slot.Count);
            if (PlayerGuid != null)
                data.WritePackedGuid(PlayerGuid);

            foreach (LFGBlackListSlot slot in Slot)
                slot.Write(data);
        }
    }

    public struct LfgPlayerQuestRewardItem
    {
        public LfgPlayerQuestRewardItem(int itemId, int quantity)
        {
            ItemID = itemId;
            Quantity = quantity;
        }

        public int ItemID;
        public int Quantity;
    }

    public struct LfgPlayerQuestRewardCurrency
    {
        public LfgPlayerQuestRewardCurrency(int currencyId, int quantity)
        {
            CurrencyID = currencyId;
            Quantity = quantity;
        }

        public int CurrencyID;
        public int Quantity;
    }

    public class LfgPlayerQuestReward
    {
        public void Write(WorldPacket data)
        {
            data.WriteUInt8(Mask);
            data.WriteInt32(RewardMoney);
            data.WriteInt32(RewardXP);
            data.WriteInt32(Item.Count);
            data.WriteInt32(Currency.Count);
            data.WriteInt32(BonusCurrency.Count);

            foreach (var item in Item)
            {
                data.WriteInt32(item.ItemID);
                data.WriteInt32(item.Quantity);
            }

            foreach (var currency in Currency)
            {
                data.WriteInt32(currency.CurrencyID);
                data.WriteInt32(currency.Quantity);
            }

            foreach (var bonusCurrency in BonusCurrency)
            {
                data.WriteInt32(bonusCurrency.CurrencyID);
                data.WriteInt32(bonusCurrency.Quantity);
            }

            data.WriteBit(RewardSpellID.HasValue);
            data.WriteBit(Unused1.HasValue);
            data.WriteBit(Unused2.HasValue);
            data.WriteBit(Honor.HasValue);
            data.FlushBits();

            if (RewardSpellID.HasValue)
                data.WriteInt32(RewardSpellID.Value);

            if (Unused1.HasValue)
                data.WriteInt32(Unused1.Value);

            if (Unused2.HasValue)
                data.WriteUInt64(Unused2.Value);

            if (Honor.HasValue)
                data.WriteInt32(Honor.Value);
        }

        public byte Mask;
        public int RewardMoney;
        public int RewardXP;
        public List<LfgPlayerQuestRewardItem> Item = new();
        public List<LfgPlayerQuestRewardCurrency> Currency = new();
        public List<LfgPlayerQuestRewardCurrency> BonusCurrency = new();
        public int? RewardSpellID;                              // Only used by SMSG_LFG_PLAYER_INFO
        public int? Unused1;
        public ulong? Unused2;
        public int? Honor;                                      // Only used by SMSG_REQUEST_PVP_REWARDS_RESPONSE
    }

    public class LfgPlayerDungeonInfo
    {
        public void Write(WorldPacket data)
        {
            data.WriteInt32(Slot);
            data.WriteInt32(CompletionQuantity);
            data.WriteInt32(CompletionLimit);
            data.WriteInt32(CompletionCurrencyID);
            data.WriteInt32(SpecificQuantity);
            data.WriteInt32(SpecificLimit);
            data.WriteInt32(OverallQuantity);
            data.WriteInt32(OverallLimit);
            data.WriteInt32(PurseWeeklyQuantity);
            data.WriteInt32(PurseWeeklyLimit);
            data.WriteInt32(PurseQuantity);
            data.WriteInt32(PurseLimit);
            data.WriteInt32(Quantity);
            data.WriteUInt32(CompletedMask);
            data.WriteUInt32(EncounterMask);
            data.WriteInt32(ShortageReward.Count);
            data.WriteBit(FirstReward);
            data.WriteBit(ShortageEligible);
            data.FlushBits();

            Rewards.Write(data);
            foreach (var shortageReward in ShortageReward)
                shortageReward.Write(data);
        }

        public int Slot;
        public int CompletionQuantity;
        public int CompletionLimit;
        public int CompletionCurrencyID;
        public int SpecificQuantity;
        public int SpecificLimit;
        public int OverallQuantity;
        public int OverallLimit;
        public int PurseWeeklyQuantity;
        public int PurseWeeklyLimit;
        public int PurseQuantity;
        public int PurseLimit;
        public int Quantity;
        public uint CompletedMask;
        public uint EncounterMask;
        public bool FirstReward;
        public bool ShortageEligible;
        public LfgPlayerQuestReward Rewards = new();
        public List<LfgPlayerQuestReward> ShortageReward = new();
    }

    public class LFGRoleCheckUpdateMember
    {
        public LFGRoleCheckUpdateMember(WowGuid128 guid, byte rolesDesired, byte level, bool roleCheckComplete)
        {
            Guid = guid;
            RolesDesired = rolesDesired;
            Level = level;
            RoleCheckComplete = roleCheckComplete;
        }

        public void Write(WorldPacket data)
        {
            data.WritePackedGuid(Guid);
            data.WriteUInt8(RolesDesired);
            data.WriteUInt8(Level);
            data.WriteBit(RoleCheckComplete);
            data.FlushBits();
        }

        public WowGuid128 Guid;
        public byte RolesDesired;
        public byte Level;
        public bool RoleCheckComplete;
    }

    public class LFGBlackListPkt
    {
        public void Write(WorldPacket data)
        {
            data.WriteBit(PlayerGuid != null);
            data.WriteInt32(Slot.Count);

            if (PlayerGuid != null)
                data.WritePackedGuid(PlayerGuid);

            foreach (LFGBlackListSlot slot in Slot)
                slot.Write(data);
        }

        public WowGuid128? PlayerGuid;
        public List<LFGBlackListSlot> Slot = new();
    }


    public class LfgBootInfo
    {
        public void Write(WorldPacket data)
        {
            data.WriteBit(VoteInProgress);
            data.WriteBit(VotePassed);
            data.WriteBit(MyVoteCompleted);
            data.WriteBit(MyVote);
            data.WriteBits(Reason.GetByteCount(), 8);
            data.WritePackedGuid(Target);
            data.WriteUInt32(TotalVotes);
            data.WriteUInt32(BootVotes);
            data.WriteInt32(TimeLeft);
            data.WriteUInt32(VotesNeeded);
            data.WriteString(Reason);
        }

        public bool VoteInProgress;
        public bool VotePassed;
        public bool MyVoteCompleted;
        public bool MyVote;
        public WowGuid128 Target;
        public uint TotalVotes;
        public uint BootVotes;
        public Seconds TimeLeft;
        public uint VotesNeeded;
        public string Reason = string.Empty;
    }

    public struct LFGProposalUpdatePlayer
    {
        public void Write(WorldPacket data)
        {
            data.WriteUInt8(Roles);
            data.WriteBit(Me);
            data.WriteBit(SameParty);
            data.WriteBit(MyParty);
            data.WriteBit(Responded);
            data.WriteBit(Accepted);
            data.FlushBits();
        }

        public byte Roles;
        public bool Me;
        public bool SameParty;
        public bool MyParty;
        public bool Responded;
        public bool Accepted;
    }

    public static class LfgConstants
    {
        // Titan Rune dungeons (3.4.3 Classic-only content, not on 3.3.5a servers)
        public static readonly int[] TitanRuneDungeonIds = 
        {
            // Gamma (Group 174)
            2448, 2449, 2450, 2451, 2452, 2453, 2454, 2455, 2456, 2457, 2458, 2459, 2460, 2461, 2462, 2463,
            // Beta (Group 175)
            2471, 2472, 2473, 2474, 2475, 2476, 2477, 2478, 2479, 2480, 2481, 2482, 2483,
            // Alpha (Group 176)
            2486, 2487, 2488, 2489, 2490, 2491, 2492, 2493, 2494, 2495, 2496, 2497
        };

        // Random Titan Rune queue options (TypeID 6 = Random)
        public static readonly int[] TitanRuneRandomIds =
        {
            2447, // Random Lich King Titan Rune Protocol Gamma
            2470, // Random Lich King Titan Rune Protocol Beta
            2485  // Random Lich King Titan Rune Protocol Alpha
        };

        public const int LFG_TYPE_DUNGEON = 1;
        public const int LFG_TYPE_RAID = 2;
        public const int LFG_TYPE_HEROIC = 5;
        public const int LFG_TYPE_RANDOM = 6;
    }

    public class CliRideTicket
    {
        public WowGuid128 RequesterGuid { get; set; }
        public int Id { get; set; }
        public int Type { get; set; }
        public long Time { get; set; }
        public bool Unknown925 { get; set; }

        public void Write(WorldPacket packet)
        {
            packet.WritePackedGuid128(RequesterGuid);
            packet.WriteInt32(Id);
            packet.WriteInt32(Type);
            packet.WriteInt64(Time);  // Time64
            packet.WriteBit(Unknown925);
            packet.FlushBits();
        }

        public static CliRideTicket Read(WorldPacket packet)
        {
            var ticket = new CliRideTicket();
            ticket.RequesterGuid = packet.ReadPackedGuid128();
            ticket.Id = packet.ReadInt32();
            ticket.Type = packet.ReadInt32();
            ticket.Time = packet.ReadInt64();
            packet.ResetBitPos();
            ticket.Unknown925 = packet.ReadBit();
            return ticket;
        }

        // Create a default/empty ticket for generated responses
        public static CliRideTicket CreateDefault(WowGuid128 playerGuid)
        {
            return new CliRideTicket
            {
                RequesterGuid = playerGuid,
                Id = 0,
                Type = 1, // LFG_TYPE_DUNGEON
                Time = DateTimeOffset.UtcNow.ToUnixTimeSeconds(),
                Unknown925 = false
            };
        }
    }
}

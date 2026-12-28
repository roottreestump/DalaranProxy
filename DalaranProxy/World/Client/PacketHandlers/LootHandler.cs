using Framework;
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
        [PacketHandler(Opcode.SMSG_LOOT_RESPONSE)]
        void HandleLootResponse(WorldPacket packet)
        {
            LootResponse loot = new();
            GetSession().GameState.LastLootTargetGuid = packet.ReadGuid();
            loot.Owner = GetSession().GameState.LastLootTargetGuid.To128(GetSession().GameState);
            loot.LootObj = GetSession().GameState.LastLootTargetGuid.ToLootGuid();
            loot.AcquireReason = (LootType)packet.ReadUInt8();
            if (loot.AcquireReason == LootType.None)
            {
                loot.FailureReason = (LootError)packet.ReadUInt8();
                return;
            }
            loot.LootMethod = GetSession().GameState.GetCurrentLootMethod();

            loot.Coins = packet.ReadUInt32();

            var itemsCount = packet.ReadUInt8();
            for (var i = 0; i < itemsCount; ++i)
            {
                LootItemData lootItem = new();
                lootItem.LootListID = packet.ReadUInt8();
                lootItem.Loot.ItemID = packet.ReadUInt32();
                lootItem.Quantity = packet.ReadUInt32();
                packet.ReadUInt32(); // DisplayID
                lootItem.Loot.RandomPropertiesSeed = packet.ReadUInt32();
                lootItem.Loot.RandomPropertiesID = packet.ReadUInt32();
                var uiType = (LootSlotTypeLegacy)packet.ReadUInt8();
                lootItem.UIType = (LootSlotTypeModern)Enum.Parse(typeof(LootSlotTypeModern), uiType.ToString());
                loot.Items.Add(lootItem);
            }
            SendPacketToClient(loot);
        }

        [PacketHandler(Opcode.SMSG_LOOT_RELEASE)]
        void HandleLootRelease(WorldPacket packet)
        {
            LootReleaseResponse loot = new();
            WowGuid64 owner = packet.ReadGuid();
            loot.Owner = owner.To128(GetSession().GameState);
            loot.LootObj = owner.ToLootGuid();
            packet.ReadBool(); // unk
            SendPacketToClient(loot);
        }

        [PacketHandler(Opcode.SMSG_LOOT_REMOVED)]
        void HandleLootRemoved(WorldPacket packet)
        {
            if (GetSession().GameState.LastLootTargetGuid == null)
            {
                packet.ReadUInt8(); // Consume the slot byte
                return;
            }
            LootRemoved loot = new();
            loot.Owner = GetSession().GameState.LastLootTargetGuid.To128(GetSession().GameState);
            loot.LootObj = GetSession().GameState.LastLootTargetGuid.ToLootGuid();
            loot.LootListID = packet.ReadUInt8();
            SendPacketToClient(loot);
        }

        [PacketHandler(Opcode.SMSG_LOOT_MONEY_NOTIFY)]
        void HandleLootMoneyNotify(WorldPacket packet)
        {
            LootMoneyNotify loot = new();
            loot.Money = packet.ReadUInt32();
            loot.SoleLooter = packet.ReadBool();
            SendPacketToClient(loot);
        }

        [PacketHandler(Opcode.SMSG_LOOT_CLEAR_MONEY)]
        void HandleLootCelarMoney(WorldPacket packet)
        {
            CoinRemoved loot = new();
            loot.LootObj = GetSession().GameState.LastLootTargetGuid.ToLootGuid();
            SendPacketToClient(loot);
        }

        [PacketHandler(Opcode.SMSG_LOOT_START_ROLL)]
        void HandleLootStartRoll(WorldPacket packet)
        {
            StartLootRoll loot = new StartLootRoll();
            WowGuid64 owner = packet.ReadGuid();
            loot.LootObj = owner.ToLootGuid();
            loot.MapID = packet.ReadUInt32();
            loot.Item.LootListID = (byte)packet.ReadUInt32();
            loot.Item.Loot.ItemID = packet.ReadUInt32();
            loot.Item.Loot.RandomPropertiesSeed = packet.ReadUInt32();
            loot.Item.Loot.RandomPropertiesID = packet.ReadUInt32();
            loot.Item.Quantity = packet.ReadUInt32();
            loot.RollTime = packet.ReadUInt32();
            loot.ValidRolls = (RollMask)packet.ReadUInt8();
            SendPacketToClient(loot);

            if (GetSession().GameState.IsPassingOnLoot)
            {
                WorldPacket packet2 = new WorldPacket(Opcode.CMSG_LOOT_ROLL);
                packet2.WriteGuid(owner);
                packet2.WriteUInt32(loot.Item.LootListID);
                packet2.WriteUInt8((byte)RollType.Pass);
                SendPacketToServer(packet2);
            }
        }

        [PacketHandler(Opcode.SMSG_LOOT_ROLL)]
        void HandleLootRoll(WorldPacket packet)
        {
            LootRollBroadcast loot = new LootRollBroadcast();
            WowGuid64 owner = packet.ReadGuid();
            loot.LootObj = owner.ToLootGuid();
            loot.Item.LootListID = (byte)packet.ReadUInt32();
            loot.Player = packet.ReadGuid().To128(GetSession().GameState);
            loot.Item.Loot.ItemID = packet.ReadUInt32();
            loot.Item.Loot.RandomPropertiesSeed = packet.ReadUInt32();
            loot.Item.Loot.RandomPropertiesID = packet.ReadUInt32();
            loot.Item.Quantity = 1;
            loot.Roll = packet.ReadUInt8();

            const int LegacyNoRollNumber = 128; // legacy roll number sent for a choice (pass/greed/...) with no rolled value

            byte rollType = packet.ReadUInt8();
            if (loot.Roll == LegacyNoRollNumber && rollType == 128)
                loot.RollType = RollType.Pass;
            else if (loot.Roll == 0 && rollType == 0)
                loot.RollType = RollType.Need;
            else
                loot.RollType = (RollType) rollType;

            if (loot.Roll == LegacyNoRollNumber)
                loot.Roll = 0;

            loot.Autopassed = packet.ReadBool();

            SendPacketToClient(loot);
        }

        [PacketHandler(Opcode.SMSG_LOOT_ROLL_WON)]
        void HandleLootRollWon(WorldPacket packet)
        {
            LootRollWon loot = new LootRollWon();
            loot.LootObj = packet.ReadGuid().ToLootGuid();
            loot.Item.LootListID = (byte)packet.ReadUInt32();
            loot.Item.Loot.ItemID = packet.ReadUInt32();
            loot.Item.Loot.RandomPropertiesSeed = packet.ReadUInt32();
            loot.Item.Loot.RandomPropertiesID = packet.ReadUInt32();
            loot.Item.Quantity = 1;
            loot.Winner = packet.ReadGuid().To128(GetSession().GameState);
            loot.Roll = packet.ReadUInt8();
            loot.RollType = (RollType)packet.ReadUInt8();
            if (loot.RollType == RollType.Need)
                loot.MainSpec = 128;
            SendPacketToClient(loot);

            LootRollsComplete complete = new LootRollsComplete();
            complete.LootObj = loot.LootObj;
            complete.LootListID = loot.Item.LootListID;
            SendPacketToClient(complete);
        }

        [PacketHandler(Opcode.SMSG_LOOT_ALL_PASSED)]
        void HandleLootAllPassed(WorldPacket packet)
        {
            LootAllPassed loot = new LootAllPassed();
            loot.LootObj = packet.ReadGuid().ToLootGuid();
            loot.Item.LootListID = (byte)packet.ReadUInt32();
            loot.Item.Loot.ItemID = packet.ReadUInt32();
            loot.Item.Loot.RandomPropertiesSeed = packet.ReadUInt32();
            loot.Item.Loot.RandomPropertiesID = packet.ReadUInt32();
            loot.Item.Quantity = 1;
            SendPacketToClient(loot);

            LootRollsComplete complete = new LootRollsComplete();
            complete.LootObj = loot.LootObj;
            complete.LootListID = loot.Item.LootListID;
            SendPacketToClient(complete);
        }

        [PacketHandler(Opcode.SMSG_LOOT_MASTER_LIST)]
        void HandleLootMasterList(WorldPacket packet)
        {
            if (GetSession().GameState.LastLootTargetGuid == null)
                return;

            LootList list = new LootList();
            list.Owner = GetSession().GameState.LastLootTargetGuid.To128(GetSession().GameState);
            list.LootObj = GetSession().GameState.LastLootTargetGuid.ToLootGuid();
            list.Master = GetSession().GameState.CurrentPlayerGuid;
            SendPacketToClient(list);

            MasterLootCandidateList loot = new MasterLootCandidateList();
            loot.LootObj = GetSession().GameState.LastLootTargetGuid.ToLootGuid();
            byte count = packet.ReadUInt8();
            for (byte i = 0; i < count; i++)
            {
                WowGuid128 guid = packet.ReadGuid().To128(GetSession().GameState);
                loot.Players.Add(guid);
            }
            SendPacketToClient(loot);
        }

        [PacketHandler(Opcode.SMSG_LOOT_LIST)]
        void HandleLootList(WorldPacket packet)
        {
            LootList loot = new();

            // Legacy sends full GUID for creature
            WowGuid64 creatureGuid = packet.ReadGuid();
            loot.Owner = creatureGuid.To128(GetSession().GameState);
            loot.LootObj = creatureGuid.ToLootGuid();

            // Store for SMSG_LOOT_REMOVED
            GetSession().GameState.LastLootTargetGuid = creatureGuid;

            // Master looter - legacy sends packed guid or 0
            WowGuid64 masterLootGuid = packet.ReadPackedGuid();
            if (!masterLootGuid.IsEmpty())
                loot.Master = masterLootGuid.To128(GetSession().GameState);

            // Round robin winner / looter - legacy sends packed guid or 0
            WowGuid64 looterGuid = packet.ReadPackedGuid();
            if (!looterGuid.IsEmpty())
                loot.RoundRobinWinner = looterGuid.To128(GetSession().GameState);

            SendPacketToClient(loot);
        }
    }
}

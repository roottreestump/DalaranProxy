using Framework.Constants;
using DalaranProxy.Enums;
using DalaranProxy.World;
using DalaranProxy.World.Enums;
using DalaranProxy.World.Objects;
using DalaranProxy.World.Server.Packets;

namespace DalaranProxy.World.Server
{
    public partial class WorldSocket
    {
        // Handlers for CMSG opcodes coming from the modern client
        [PacketHandler(Opcode.CMSG_LOOT_RELEASE)]
        void HandleLootRelease(LootRelease loot)
        {
            WorldPacket packet = new WorldPacket(Opcode.CMSG_LOOT_RELEASE);
            packet.WriteGuid(loot.Owner.To64(GetSession().GameState));
            SendPacketToServer(packet);
        }

        [PacketHandler(Opcode.CMSG_LOOT_ITEM)]
        void HandleLootItem(LootItemPkt loot)
        {
            foreach (var item in loot.Loot)
            {
                WorldPacket packet = new WorldPacket(Opcode.CMSG_AUTOSTORE_LOOT_ITEM);
                packet.WriteUInt8(item.LootListID);
                SendPacketToServer(packet);
            }
        }

        [PacketHandler(Opcode.CMSG_LOOT_UNIT)]
        void HandleLootUnit(LootUnit loot)
        {
            WorldPacket packet = new WorldPacket(Opcode.CMSG_LOOT_UNIT);
            packet.WriteGuid(loot.Unit.To64(GetSession().GameState));
            SendPacketToServer(packet);
            GetSession().GameState.LastLootTargetGuid = loot.Unit.To64(GetSession().GameState);
        }

        [PacketHandler(Opcode.CMSG_LOOT_MONEY)]
        void HandleLootMoney(LootMoney loot)
        {
            WorldPacket packet = new WorldPacket(Opcode.CMSG_LOOT_MONEY);
            SendPacketToServer(packet);
        }

        [PacketHandler(Opcode.CMSG_SET_LOOT_METHOD)]
        void HandleSetLootMethod(SetLootMethod loot)
        {
            WorldPacket packet = new WorldPacket(Opcode.CMSG_SET_LOOT_METHOD);
            packet.WriteUInt32((uint)loot.LootMethod);
            packet.WriteGuid(loot.LootMasterGUID.To64(GetSession().GameState));
            packet.WriteUInt32(loot.LootThreshold);
            SendPacketToServer(packet);
        }

        [PacketHandler(Opcode.CMSG_OPT_OUT_OF_LOOT)]
        void HandleOptOutOfLoot(OptOutOfLoot loot)
        {
            WorldPacket packet = new WorldPacket(Opcode.CMSG_OPT_OUT_OF_LOOT);
            packet.WriteInt32(loot.PassOnLoot ? 1 : 0);
            SendPacketToServer(packet);
        }

        [PacketHandler(Opcode.CMSG_LOOT_ROLL)]
        void HandleLootRoll(LootRoll loot)
        {
            WorldPacket packet = new WorldPacket(Opcode.CMSG_LOOT_ROLL);
            packet.WriteGuid(loot.LootObj.To64(GetSession().GameState));
            packet.WriteUInt32(loot.LootListID);
            packet.WriteUInt8((byte)loot.RollType);
            SendPacketToServer(packet);
        }

        [PacketHandler(Opcode.CMSG_LOOT_MASTER_GIVE)]
        void HandleLootMasterGive(LootMasterGive loot)
        {
            foreach (var item in loot.Loot)
            {
                WorldPacket packet = new WorldPacket(Opcode.CMSG_LOOT_MASTER_GIVE);
                packet.WriteGuid(item.LootObj.To64(GetSession().GameState));
                packet.WriteUInt8(item.LootListID);
                packet.WriteGuid(loot.TargetGUID.To64(GetSession().GameState));
                SendPacketToServer(packet);
            }
        }
    }
}

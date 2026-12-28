using Framework.Constants;
using Framework.Logging;
using DalaranProxy.Enums;
using DalaranProxy.World;
using DalaranProxy.World.Enums;
using DalaranProxy.World.Objects;
using DalaranProxy.World.Server.Packets;
using System;

namespace DalaranProxy.World.Server
{
    public partial class WorldSocket
    {
        // Handlers for CMSG opcodes coming from the modern client
        [PacketHandler(Opcode.CMSG_BATTLEMASTER_JOIN)]
        void HandleBattlefieldJoin(BattlemasterJoin join)
        {
            GetSession().GameState.LastBattlefieldJoinType = join.BattlefieldListId;
            WorldPacket packet = new WorldPacket(Opcode.CMSG_BATTLEMASTER_JOIN);
            packet.WriteGuid(join.BattlemasterGuid.To64(GetSession().GameState));
            packet.WriteUInt32(join.BattlefieldListId);
            packet.WriteInt32(join.BattlefieldInstanceID);
            packet.WriteBool(join.JoinAsGroup);
            SendPacketToServer(packet);
        }

        [PacketHandler(Opcode.CMSG_BATTLEFIELD_PORT)]
        void HandleBattlefieldPort(BattlefieldPort port)
        {
            WorldPacket packet = new WorldPacket(Opcode.CMSG_BATTLEFIELD_PORT);
            GetSession().GameState.BattleFieldArenaTypes.TryGetValue(port.Ticket.Id, out byte arenaType);
            packet.WriteUInt8(arenaType); // 0 = battleground
            packet.WriteUInt8(0);
            packet.WriteUInt32(GetSession().GameState.GetBattleFieldQueueType(port.Ticket.Id));
            packet.WriteUInt16(0x1F90);
            packet.WriteBool(port.AcceptedInvite);
            SendPacketToServer(packet);
        }

        [PacketHandler(Opcode.CMSG_REQUEST_BATTLEFIELD_STATUS)]
        void HandleRequestBattlefieldStatus(RequestBattlefieldStatus log)
        {
            WorldPacket packet = new WorldPacket(Opcode.CMSG_BATTLEFIELD_STATUS);
            SendPacketToServer(packet);
        }

        [PacketHandler(Opcode.CMSG_PVP_LOG_DATA)]
        void HandlePvPLogData(PVPLogDataRequest log)
        {
            WorldPacket packet = new WorldPacket(Opcode.MSG_PVP_LOG_DATA);
            SendPacketToServer(packet);
        }

        [PacketHandler(Opcode.CMSG_BATTLEFIELD_LEAVE)]
        void HandleBattlefieldLeave(BattlefieldLeave leave)
        {
            WorldPacket packet = new WorldPacket(Opcode.CMSG_BATTLEFIELD_LEAVE);
            packet.WriteUInt8(2);
            packet.WriteUInt8(0);
            packet.WriteUInt32(GetSession().GameState.GetBattleFieldQueueType(1));
            packet.WriteUInt16(0x1F90);
            SendPacketToServer(packet);
        }

        [PacketHandler(Opcode.CMSG_REQUEST_RATED_PVP_INFO)]
        void HandleBattlefieldLeave(RequestRatedPvpInfo packet)
        {
            RatedPvpInfo ratedPvpInfo = new();
            SendPacket(ratedPvpInfo);
        }
    }
}

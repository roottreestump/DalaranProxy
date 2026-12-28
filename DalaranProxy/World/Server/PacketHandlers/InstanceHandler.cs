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
        [PacketHandler(Opcode.CMSG_RESET_INSTANCES)]
        void HandleResetInstances(EmptyClientPacket reset)
        {
            WorldPacket packet = new WorldPacket(Opcode.CMSG_RESET_INSTANCES);
            SendPacketToServer(packet);
        }

        [PacketHandler(Opcode.CMSG_REQUEST_RAID_INFO)]
        void HandleRequestRaidInfo(EmptyClientPacket reset)
        {
            WorldPacket packet = new WorldPacket(Opcode.CMSG_REQUEST_RAID_INFO);
            SendPacketToServer(packet);
        }
    }
}

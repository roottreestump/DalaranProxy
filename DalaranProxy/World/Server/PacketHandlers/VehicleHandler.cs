using Framework.Constants;
using Framework.Logging;
using DalaranProxy.Enums;
using DalaranProxy.World;
using DalaranProxy.World.Enums;
using DalaranProxy.World.Objects;
using DalaranProxy.World.Server.Packets;
using System;
using Game.Networking.Packets;

namespace DalaranProxy.World.Server
{
    public partial class WorldSocket
    {
        [PacketHandler(Opcode.CMSG_REQUEST_VEHICLE_EXIT)]
        void HandleRequestVehicleExit(EmptyClientPacket _packet)
        {
            var packet = new WorldPacket(Opcode.CMSG_REQUEST_VEHICLE_EXIT);
            SendPacketToServer(packet);
        }

        [PacketHandler(Opcode.CMSG_MOVE_DISMISS_VEHICLE)]
        void HandleMoveDismissVehicle(ClientPlayerMovement movement)
        {
            // Modern client sends CMSG_MOVE_DISMISS_VEHICLE, legacy expects CMSG_REQUEST_VEHICLE_EXIT
            var packet = new WorldPacket(Opcode.CMSG_REQUEST_VEHICLE_EXIT);
            SendPacketToServer(packet);
        }
    }
}

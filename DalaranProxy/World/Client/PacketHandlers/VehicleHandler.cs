using Framework;
using Framework.Logging;
using DalaranProxy.Enums;
using DalaranProxy.World.Enums;
using DalaranProxy.World.Objects;
using DalaranProxy.World.Server.Packets;
using System;
using static DalaranProxy.World.Server.Packets.TradeUpdated;

namespace DalaranProxy.World.Client
{
    public partial class WorldClient
    {
        // Handlers for SMSG opcodes coming from the legacy world server
        [PacketHandler(Opcode.SMSG_ON_CANCEL_EXPECTED_RIDE_VEHICLE_AURA)]
        void HandleOnCancelExpectedRideVehicleAura(WorldPacket packet)
        {
            SendPacketToClient(new OnCancelExpectedRideVehicleAura());
        }
    }
}

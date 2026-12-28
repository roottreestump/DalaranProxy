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
        [PacketHandler(Opcode.SMSG_FEATURE_SYSTEM_STATUS)]
        void HandleFeatureSystemStatus(WorldPacket packet)
        {
            GetSession().RealmSocket.SendFeatureSystemStatus();
        }

        // Handlers for SMSG opcodes coming from the legacy world server
        [PacketHandler(Opcode.SMSG_MOTD)]
        void HandleMotd(WorldPacket packet)
        {
            MOTD motd = new MOTD();
            uint count = packet.ReadUInt32();
            for (uint i = 0; i < count; i++)
                motd.Text.Add(packet.ReadCString());
            SendPacketToClient(motd);
            // These packets don't exist in old clients (for vanilla servers we send them after account data times along with others).
            GetSession().RealmSocket.SendSetTimeZoneInformation();
            GetSession().RealmSocket.SendSeasonInfo();
        }
    }
}

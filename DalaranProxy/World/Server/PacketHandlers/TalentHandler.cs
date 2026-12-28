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
        [PacketHandler(Opcode.CMSG_REMOVE_GLYPH)]
        void HandleRemoveGlyph(RemoveGlyph removeGlyph)
        {
            var packet = new WorldPacket(Opcode.CMSG_REMOVE_GLYPH);
            packet.WriteUInt32(removeGlyph.GlyphSlot);
            SendPacketToServer(packet);
        }
    }
}

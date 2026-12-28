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
        [PacketHandler(Opcode.CMSG_CONTACT_LIST)]
        void HandleContactList(ContactListRequest contacts)
        {
            WorldPacket packet = new WorldPacket(Opcode.CMSG_CONTACT_LIST);
            packet.WriteUInt32((uint)contacts.Flags);
            SendPacketToServer(packet);
        }

        [PacketHandler(Opcode.CMSG_ADD_FRIEND)]
        void HandleAddFriend(AddFriend friend)
        {
            WorldPacket packet = new WorldPacket(Opcode.CMSG_ADD_FRIEND);
            packet.WriteCString(friend.Name);
            packet.WriteCString(friend.Note);
            SendPacketToServer(packet);
        }

        [PacketHandler(Opcode.CMSG_ADD_IGNORE)]
        void HandleAddIgnore(AddIgnore ignore)
        {
            WorldPacket packet = new WorldPacket(Opcode.CMSG_ADD_IGNORE);
            packet.WriteCString(ignore.Name);
            SendPacketToServer(packet);
        }

        [PacketHandler(Opcode.CMSG_DEL_FRIEND)]
        [PacketHandler(Opcode.CMSG_DEL_IGNORE)]
        void HandleDelFriend(DelFriend friend)
        {
            WorldPacket packet = new WorldPacket(friend.GetUniversalOpcode());
            packet.WriteGuid(friend.Guid.To64(GetSession().GameState));
            SendPacketToServer(packet);
        }

        [PacketHandler(Opcode.CMSG_SET_CONTACT_NOTES)]
        void HandleSetContactNotes(SetContactNotes friend)
        {

            WorldPacket packet = new WorldPacket(Opcode.CMSG_SET_CONTACT_NOTES);
            packet.WriteGuid(friend.Guid.To64(GetSession().GameState));
            packet.WriteCString(friend.Notes);
            SendPacketToServer(packet);
        }
    }
}

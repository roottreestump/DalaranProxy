using Framework;
using DalaranProxy.Enums;
using DalaranProxy.World.Enums;
using DalaranProxy.World.Objects;
using DalaranProxy.World.Server.Packets;
using System;
using System.Collections.Generic;

namespace DalaranProxy.World.Client
{
    public partial class WorldClient
    {
        // Handlers for SMSG opcodes coming from the legacy world server
        [PacketHandler(Opcode.SMSG_CONTACT_LIST)]
        void HandleContactList(WorldPacket packet)
        {
            ContactList contacts = new ContactList();
            contacts.Flags = (SocialFlag)packet.ReadUInt32();
            var count = packet.ReadUInt32();

            for (var i = 0; i < count; i++)
            {
                ContactInfo contact = new ContactInfo();
                contact.Guid = packet.ReadGuid().To128(GetSession().GameState);
                contact.WowAccountGuid = GetSession().GetGameAccountGuidForPlayer(contact.Guid);
                contact.NativeRealmAddr = GetSession().RealmId.GetAddress();
                contact.VirtualRealmAddr = GetSession().RealmId.GetAddress();
                contact.TypeFlags = (SocialFlag)packet.ReadUInt32();
                contact.Note = packet.ReadCString();
                if (contact.TypeFlags.HasAnyFlag(SocialFlag.Friend))
                {
                    contact.Status = (FriendStatus)packet.ReadUInt8();
                    if (contact.Status != FriendStatus.Offline)
                    {
                        contact.AreaID = packet.ReadUInt32();
                        contact.Level = packet.ReadUInt32();
                        contact.ClassID = (Class)packet.ReadUInt32();
                    }
                }
                contacts.Contacts.Add(contact);
            }

            SendPacketToClient(contacts);
        }

        [PacketHandler(Opcode.SMSG_FRIEND_STATUS)]
        void HandleFriendStatus(WorldPacket packet)
        {
            FriendStatusPkt friend = new FriendStatusPkt();
            friend.FriendResult = (FriendsResult)packet.ReadUInt8();
            friend.Guid = packet.ReadGuid().To128(GetSession().GameState);
            friend.WowAccountGuid = GetSession().GetGameAccountGuidForPlayer(friend.Guid);
            friend.VirtualRealmAddress = GetSession().RealmId.GetAddress();
            switch (friend.FriendResult)
            {
                case FriendsResult.AddedOffline:
                {
                    friend.Notes = packet.ReadCString();
                    break;
                }
                case FriendsResult.AddedOnline:
                {
                    friend.Notes = packet.ReadCString();
                    friend.Status = (FriendStatus)packet.ReadUInt8();
                    friend.AreaID = packet.ReadUInt32();
                    friend.Level = packet.ReadUInt32();
                    friend.ClassID = (Class)packet.ReadUInt32();
                    break;
                }
                case FriendsResult.Online:
                {
                    friend.Status = (FriendStatus)packet.ReadUInt8();
                    friend.AreaID = packet.ReadUInt32();
                    friend.Level = packet.ReadUInt32();
                    friend.ClassID = (Class)packet.ReadUInt32();
                    break;
                }
            }
            SendPacketToClient(friend);

            if (friend.FriendResult == FriendsResult.IgnoreAdded)
                Session.GameState.IgnoredPlayers.Add(friend.Guid);
            else if (friend.FriendResult == FriendsResult.IgnoreRemoved)
                Session.GameState.IgnoredPlayers.Remove(friend.Guid);
        }
    }
}

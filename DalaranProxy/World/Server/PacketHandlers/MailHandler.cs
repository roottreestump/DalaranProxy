using Framework.Constants;
using DalaranProxy.Enums;
using DalaranProxy.World;
using DalaranProxy.World.Enums;
using DalaranProxy.World.Objects;
using DalaranProxy.World.Server.Packets;
using System.Collections.Generic;
using static DalaranProxy.World.Server.Packets.SendMail;

namespace DalaranProxy.World.Server
{
    public partial class WorldSocket
    {
        // Handlers for CMSG opcodes coming from the modern client
        [PacketHandler(Opcode.CMSG_QUERY_NEXT_MAIL_TIME)]
        void HandleMailGetList(EmptyClientPacket mail)
        {
            WorldPacket packet = new WorldPacket(Opcode.MSG_QUERY_NEXT_MAIL_TIME);
            SendPacketToServer(packet);
        }

        [PacketHandler(Opcode.CMSG_MAIL_GET_LIST)]
        void HandleMailGetList(MailGetList mail)
        {
            WorldPacket packet = new WorldPacket(Opcode.CMSG_MAIL_GET_LIST);
            packet.WriteGuid(mail.Mailbox.To64(GetSession().GameState));
            SendPacketToServer(packet);
        }

        [PacketHandler(Opcode.CMSG_MAIL_CREATE_TEXT_ITEM)]
        void HandleMailCreateTextItem(MailCreateTextItem mail)
        {
            WorldPacket packet = new WorldPacket(Opcode.CMSG_MAIL_CREATE_TEXT_ITEM);
            packet.WriteGuid(mail.Mailbox.To64(GetSession().GameState));
            packet.WriteUInt32(mail.MailID);
            SendPacketToServer(packet);
        }

        [PacketHandler(Opcode.CMSG_MAIL_DELETE)]
        void HandleMailDelete(MailDelete mail)
        {
            WorldPacket packet = new WorldPacket(Opcode.CMSG_MAIL_DELETE);
            packet.WriteGuid(GetSession().GameState.CurrentInteractedWithGO.To64(GetSession().GameState));
            packet.WriteUInt32(mail.MailID);
            packet.WriteUInt32(0); // Mail Template Id
            SendPacketToServer(packet);
        }

        [PacketHandler(Opcode.CMSG_MAIL_MARK_AS_READ)]
        void HandleMailMarkAsRead(MailMarkAsRead mail)
        {
            WorldPacket packet = new WorldPacket(Opcode.CMSG_MAIL_MARK_AS_READ);
            packet.WriteGuid(mail.Mailbox.To64(GetSession().GameState));
            packet.WriteUInt32(mail.MailID);
            SendPacketToServer(packet);
        }

        [PacketHandler(Opcode.CMSG_MAIL_RETURN_TO_SENDER)]
        void HandleMailReturnToSender(MailReturnToSender mail)
        {
            WorldPacket packet = new WorldPacket(Opcode.CMSG_MAIL_RETURN_TO_SENDER);
            packet.WriteGuid(GetSession().GameState.CurrentInteractedWithGO.To64(GetSession().GameState));
            packet.WriteUInt32(mail.MailID);
            packet.WriteGuid(mail.SenderGUID.To64(GetSession().GameState));
            SendPacketToServer(packet);
        }

        [PacketHandler(Opcode.CMSG_MAIL_TAKE_ITEM)]
        void HandleMailTakeItem(MailTakeItem mail)
        {
            WorldPacket packet = new WorldPacket(Opcode.CMSG_MAIL_TAKE_ITEM);
            packet.WriteGuid(mail.Mailbox.To64(GetSession().GameState));
            packet.WriteUInt32((uint)mail.MailID);
            packet.WriteUInt32((uint)mail.AttachID);
            SendPacketToServer(packet);
        }

        [PacketHandler(Opcode.CMSG_MAIL_TAKE_MONEY)]
        void HandleMailTakeMoney(MailTakeMoney mail)
        {
            WorldPacket packet = new WorldPacket(Opcode.CMSG_MAIL_TAKE_MONEY);
            packet.WriteGuid(mail.Mailbox.To64(GetSession().GameState));
            packet.WriteUInt32(mail.MailID);
            SendPacketToServer(packet);
        }

        void BuildSendMail(SendMail mail, List<MailAttachment> attachments)
        {
            WorldPacket packet = new WorldPacket(Opcode.CMSG_SEND_MAIL);
            packet.WriteGuid(mail.Mailbox.To64(GetSession().GameState));
            packet.WriteCString(mail.Target);
            packet.WriteCString(mail.Subject);
            packet.WriteCString(mail.Body);
            packet.WriteInt32(mail.StationeryID);
            packet.WriteUInt32(0); // unk
            packet.WriteUInt8((byte)attachments.Count);
            foreach (var item in attachments)
            {
                packet.WriteUInt8(item.AttachPosition);
                packet.WriteGuid(item.ItemGUID.To64(GetSession().GameState));
            }

            packet.WriteUInt32((uint)mail.SendMoney);
            packet.WriteUInt32((uint)mail.Cod);
            packet.WriteUInt64(0); // unk
            packet.WriteUInt8(0); // unk
            SendPacketToServer(packet);
        }

        [PacketHandler(Opcode.CMSG_SEND_MAIL)]
        void HandleSendMail(SendMail mail)
        {
            BuildSendMail(mail, mail.Attachments);
        }
    }
}

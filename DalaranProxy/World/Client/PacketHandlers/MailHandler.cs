using DalaranProxy.Enums;
using DalaranProxy.World.Enums;
using DalaranProxy.World.Objects;
using DalaranProxy.World.Server.Packets;
using System;
using System.Collections.Generic;
using static DalaranProxy.World.Server.Packets.MailQueryNextTimeResult;

namespace DalaranProxy.World.Client
{
    public partial class WorldClient
    {
        // Handlers for SMSG opcodes coming from the legacy world server
        [PacketHandler(Opcode.SMSG_NOTIFY_RECEIVED_MAIL)]
        void HandleNotifyReceivedMail(WorldPacket packet)
        {
            NotifyReceivedMail mail = new NotifyReceivedMail();
            mail.Delay = packet.ReadFloat();
            SendPacketToClient(mail);
        }

        [PacketHandler(Opcode.MSG_QUERY_NEXT_MAIL_TIME)]
        void HandleQueryNextMailTime(WorldPacket packet)
        {
            MailQueryNextTimeResult result = new MailQueryNextTimeResult();
            result.NextMailTime = packet.ReadFloat();

            var count = packet.ReadUInt32();
            for (var i = 0; i < count; ++i)
            {
                MailNextTimeEntry mail = new MailNextTimeEntry();
                mail.SenderGuid = packet.ReadGuid().To128(GetSession().GameState);
                mail.AltSenderID = packet.ReadInt32();
                mail.AltSenderType = (sbyte)packet.ReadInt32();
                mail.StationeryID = packet.ReadInt32();
                mail.TimeLeft = packet.ReadFloat();
                result.Mails.Add(mail);
            }

            SendPacketToClient(result);
        }

        [PacketHandler(Opcode.SMSG_MAIL_LIST_RESULT)]
        void HandleMailListResult(WorldPacket packet)
        {
            MailListResult result = new MailListResult();
            result.TotalNumRecords = packet.ReadInt32();
            var count = packet.ReadUInt8();

            for (var i = 0; i < count; ++i)
            {
                MailListEntry mail = new MailListEntry();

                packet.ReadUInt16(); // Message Size
                mail.MailID = packet.ReadInt32();
                mail.SenderType = (MailType)packet.ReadUInt8();
                switch (mail.SenderType) // Read GUID if MailType.Normal, int32 (entry) if not
                {
                    case MailType.Normal:
                        mail.SenderCharacter = packet.ReadGuid().To128(GetSession().GameState);
                        break;
                    case MailType.Auction:
                    case MailType.Creature:
                    case MailType.GameObject:
                    case MailType.Item:
                        mail.AltSenderID = packet.ReadUInt32();
                        break;
                }

                mail.Cod = packet.ReadUInt32();
                packet.ReadUInt32(); // some byte
                mail.StationeryID = packet.ReadInt32(); // Stationary.dbc ID
                mail.SentMoney = packet.ReadUInt32();
                mail.Flags = packet.ReadUInt32();
                mail.DaysLeft = packet.ReadFloat();
                mail.MailTemplateID = packet.ReadInt32(); // MailTemplate.dbc ID
                mail.Subject = packet.ReadCString();
                mail.Body = packet.ReadCString();

                byte itemsCount = packet.ReadUInt8();
                for (var j = 0; j < itemsCount; ++j)
                {
                    MailAttachedItem mailItem = ReadMailItem(packet);
                    mail.Attachments.Add(mailItem);
                }

                result.Mails.Add(mail);
            }

            if (GetSession().GameState.RequestedItemTextIds.Count == 0)
            {
                foreach (var mail in result.Mails)
                {
                    if (mail.ItemTextId != 0)
                        mail.Body = GetSession().GameState.ItemTexts[mail.ItemTextId];
                }
                SendPacketToClient(result);
            }
            else
                GetSession().GameState.PendingMailListPacket = result;
        }

        [PacketHandler(Opcode.SMSG_QUERY_ITEM_TEXT_RESPONSE)]
        void HandleQueryItemTextResponse(WorldPacket packet)
        {
            // Since 3.0 the text lives on the item: uint8 0 = has text, guid, text (1 = no text, nothing else).
            QueryItemTextResponse response = new QueryItemTextResponse();
            response.Valid = packet.ReadUInt8() == 0;
            if (response.Valid)
            {
                response.Id = packet.ReadGuid().To128(GetSession().GameState);
                response.Text = packet.ReadCString();
            }
            SendPacketToClient(response);
        }

        MailAttachedItem ReadMailItem(WorldPacket packet)
        {
            MailAttachedItem mailItem = new MailAttachedItem();

            mailItem.Position = packet.ReadUInt8();
            mailItem.AttachID = packet.ReadInt32();
            mailItem.Item.ItemID = packet.ReadUInt32();

            byte enchantmentCount = 7;

            for (byte k = 0; k < enchantmentCount; ++k)
            {
                ItemEnchantData enchant = new ItemEnchantData();
                enchant.Slot = k;
                enchant.ID = packet.ReadUInt32();
                enchant.Expiration = packet.ReadUInt32();
                enchant.Charges = packet.ReadInt32();

                if (enchant.ID != 0)
                    mailItem.Enchants.Add(enchant);
            }

            mailItem.Item.RandomPropertiesID = packet.ReadUInt32();
            mailItem.Item.RandomPropertiesSeed = packet.ReadUInt32();

            mailItem.Count = (byte)packet.ReadUInt32();

            mailItem.Charges = packet.ReadInt32();
            mailItem.MaxDurability = packet.ReadUInt32();
            mailItem.Durability = packet.ReadUInt32();

            mailItem.Unlocked = packet.ReadUInt8() > 0;

            return mailItem;
        }

        [PacketHandler(Opcode.SMSG_MAIL_COMMAND_RESULT)]
        void HandleMailCommandResult(WorldPacket packet)
        {
            MailCommandResult mail = new MailCommandResult();
            mail.MailID = packet.ReadUInt32();
            mail.Command = (MailActionType)packet.ReadUInt32();
            mail.ErrorCode = (MailErrorType)packet.ReadUInt32();
            if (mail.ErrorCode == MailErrorType.Equip)
                mail.BagResult = LegacyVersion.ConvertInventoryResult(packet.ReadUInt32());
            else if (mail.Command == MailActionType.AttachmentExpired)
            {
                mail.AttachID = packet.ReadUInt32();
                mail.QtyInInventory = packet.ReadUInt32();
            }
            SendPacketToClient(mail);
        }
    }
}

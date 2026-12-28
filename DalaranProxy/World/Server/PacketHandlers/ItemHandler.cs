using Framework.Constants;
using DalaranProxy.Enums;
using DalaranProxy.World;
using DalaranProxy.World.Enums;
using DalaranProxy.World.Objects;
using DalaranProxy.World.Server.Packets;

namespace DalaranProxy.World.Server
{
    public partial class WorldSocket
    {
        // Handlers for CMSG opcodes coming from the modern client
        [PacketHandler(Opcode.CMSG_BUY_ITEM)]
        void HandleBuyItem(BuyItem item)
        {
            WorldPacket packet = new WorldPacket(Opcode.CMSG_BUY_ITEM);
            packet.WriteGuid(item.VendorGUID.To64(GetSession().GameState));
            packet.WriteUInt32(item.Item.ItemID);
            uint quantity = item.Quantity / GetSession().GameState.GetItemBuyCount(item.Item.ItemID);

            packet.WriteUInt32(item.Muid);
            packet.WriteUInt32(quantity);

            packet.WriteUInt8((byte)item.Slot);
            SendPacketToServer(packet);
        }

        // Right-click on a readable item, e.g. a letter made from mail ("Default Stationery").
        [PacketHandler(Opcode.CMSG_ITEM_TEXT_QUERY)]
        void HandleItemTextQuery(ItemTextQuery query)
        {
            WorldPacket packet = new WorldPacket(Opcode.CMSG_ITEM_TEXT_QUERY);
            packet.WriteGuid(query.Id.To64(GetSession().GameState));
            SendPacketToServer(packet);
        }

        [PacketHandler(Opcode.CMSG_SELL_ITEM)]
        void HandleSellItem(SellItem item)
        {
            WorldPacket packet = new WorldPacket(Opcode.CMSG_SELL_ITEM);
            packet.WriteGuid(item.VendorGUID.To64(GetSession().GameState));
            packet.WriteGuid(item.ItemGUID.To64(GetSession().GameState));
            packet.WriteUInt32(item.Amount);
            SendPacketToServer(packet);
        }

        [PacketHandler(Opcode.CMSG_SPLIT_ITEM)]
        void HandleSplitItem(SplitItem item)
        {
            WorldPacket packet = new WorldPacket(Opcode.CMSG_SPLIT_ITEM);
            byte containerSlot1 = item.FromPackSlot != Enums.Modern.InventorySlots.Bag0 ? ModernVersion.AdjustInventorySlot(item.FromPackSlot) : item.FromPackSlot;
            byte slot1 = item.FromPackSlot == Enums.Modern.InventorySlots.Bag0 ? ModernVersion.AdjustInventorySlot(item.FromSlot) : item.FromSlot;
            byte containerSlot2 = item.ToPackSlot != Enums.Modern.InventorySlots.Bag0 ? ModernVersion.AdjustInventorySlot(item.ToPackSlot) : item.ToPackSlot;
            byte slot2 = item.ToPackSlot == Enums.Modern.InventorySlots.Bag0 ? ModernVersion.AdjustInventorySlot(item.ToSlot) : item.ToSlot;
            packet.WriteUInt8(containerSlot1);
            packet.WriteUInt8(slot1);
            packet.WriteUInt8(containerSlot2);
            packet.WriteUInt8(slot2);
            packet.WriteInt32(item.Quantity);
            SendPacketToServer(packet);
        }

        [PacketHandler(Opcode.CMSG_SWAP_INV_ITEM)]
        void HandleSwapInvItem(SwapInvItem item)
        {
            WorldPacket packet = new WorldPacket(Opcode.CMSG_SWAP_INV_ITEM);
            byte slot1 = ModernVersion.AdjustInventorySlot(item.Slot1);
            byte slot2 = ModernVersion.AdjustInventorySlot(item.Slot2);
            packet.WriteUInt8(slot2);
            packet.WriteUInt8(slot1);

            SendPacketToServer(packet);
        }

        [PacketHandler(Opcode.CMSG_SWAP_ITEM)]
        void HandleSwapItem(SwapItem item)
        {
            WorldPacket packet = new WorldPacket(Opcode.CMSG_SWAP_ITEM);
            byte containerSlotB = item.ContainerSlotB != Enums.Modern.InventorySlots.Bag0 ? ModernVersion.AdjustInventorySlot(item.ContainerSlotB) : item.ContainerSlotB;
            byte slotB = item.ContainerSlotB == Enums.Modern.InventorySlots.Bag0 ? ModernVersion.AdjustInventorySlot(item.SlotB) : item.SlotB;
            byte containerSlotA = item.ContainerSlotA != Enums.Modern.InventorySlots.Bag0 ? ModernVersion.AdjustInventorySlot(item.ContainerSlotA) : item.ContainerSlotA;
            byte slotA = item.ContainerSlotA == Enums.Modern.InventorySlots.Bag0 ? ModernVersion.AdjustInventorySlot(item.SlotA) : item.SlotA;
            packet.WriteUInt8(containerSlotB);
            packet.WriteUInt8(slotB);
            packet.WriteUInt8(containerSlotA);
            packet.WriteUInt8(slotA);
            SendPacketToServer(packet);
        }

        [PacketHandler(Opcode.CMSG_DESTROY_ITEM)]
        void HandleDestroyItem(DestroyItem item)
        {
            WorldPacket packet = new WorldPacket(Opcode.CMSG_DESTROY_ITEM);
            byte containerSlot = item.ContainerId != Enums.Modern.InventorySlots.Bag0 ? ModernVersion.AdjustInventorySlot(item.ContainerId) : item.ContainerId;
            byte slot = item.ContainerId == Enums.Modern.InventorySlots.Bag0 ? ModernVersion.AdjustInventorySlot(item.SlotNum) : item.SlotNum;
            packet.WriteUInt8(containerSlot);
            packet.WriteUInt8(slot);
            packet.WriteUInt32(item.Count);
            SendPacketToServer(packet);
        }

        [PacketHandler(Opcode.CMSG_AUTO_EQUIP_ITEM)]
        [PacketHandler(Opcode.CMSG_AUTOSTORE_BANK_ITEM)]
        [PacketHandler(Opcode.CMSG_AUTOBANK_ITEM)]
        void HandleAutoEquipItem(AutoEquipItem item)
        {
            if (item.Inv.Items.Count == 0)
                return;

            WorldPacket packet = new WorldPacket(item.GetUniversalOpcode());

            // Use the slot info from InvUpdate, not the separate PackSlot/Slot fields
            byte containerSlot = item.Inv.Items[0].ContainerSlot;
            byte slot = item.Inv.Items[0].Slot;

            // Convert slots if in main backpack
            if (containerSlot == Enums.Modern.InventorySlots.Bag0)
                slot = ModernVersion.AdjustInventorySlot(slot);
            else
                containerSlot = ModernVersion.AdjustInventorySlot(containerSlot);

            packet.WriteUInt8(containerSlot);
            packet.WriteUInt8(slot);
            SendPacketToServer(packet);
        }

        [PacketHandler(Opcode.CMSG_AUTO_EQUIP_ITEM_SLOT)]
        void HandleAutoEquipItemSlot(AutoEquipItemSlot item)
        {
            WorldPacket packet = new WorldPacket(Opcode.CMSG_AUTO_EQUIP_ITEM_SLOT);
            packet.WriteGuid(item.Item.To64(GetSession().GameState));
            byte slot = ModernVersion.AdjustInventorySlot(item.ItemDstSlot);
            packet.WriteUInt8(slot);
            SendPacketToServer(packet);
        }

        [PacketHandler(Opcode.CMSG_READ_ITEM)]
        void HandleReadItem(ReadItem item)
        {
            WorldPacket packet = new WorldPacket(Opcode.CMSG_READ_ITEM);
            byte containerSlot = item.PackSlot != Enums.Modern.InventorySlots.Bag0 ? ModernVersion.AdjustInventorySlot(item.PackSlot) : item.PackSlot;
            byte slot = item.PackSlot == Enums.Modern.InventorySlots.Bag0 ? ModernVersion.AdjustInventorySlot(item.Slot) : item.Slot;
            packet.WriteUInt8(containerSlot);
            packet.WriteUInt8(slot);
            SendPacketToServer(packet);
        }

        [PacketHandler(Opcode.CMSG_BUY_BACK_ITEM)]
        void HandleBuyBackItem(BuyBackItem item)
        {
            WorldPacket packet = new WorldPacket(Opcode.CMSG_BUY_BACK_ITEM);
            packet.WriteGuid(item.VendorGUID.To64(GetSession().GameState));
            byte slot = ModernVersion.AdjustInventorySlot((byte)item.Slot);
            packet.WriteUInt32(slot);
            SendPacketToServer(packet);
        }

        [PacketHandler(Opcode.CMSG_REPAIR_ITEM)]
        void HandleRepairItem(RepairItem item)
        {
            WorldPacket packet = new WorldPacket(Opcode.CMSG_REPAIR_ITEM);
            packet.WriteGuid(item.VendorGUID.To64(GetSession().GameState));
            packet.WriteGuid(item.ItemGUID.To64(GetSession().GameState));
            packet.WriteBool(item.UseGuildBank);
            SendPacketToServer(packet);
        }

        [PacketHandler(Opcode.CMSG_SOCKET_GEMS)]
        void HandleSocketGems(SocketGems gems)
        {
            WorldPacket packet = new WorldPacket(Opcode.CMSG_SOCKET_GEMS);
            packet.WriteGuid(gems.ItemGuid.To64(GetSession().GameState));
            for (int i = 0; i < ItemConst.MaxGemSockets; ++i)
                packet.WriteGuid(gems.Gems[i].To64(GetSession().GameState));
            SendPacketToServer(packet);

            // Packet does not exist in old clients.
            SocketGemsSuccess success = new SocketGemsSuccess();
            success.ItemGuid = gems.ItemGuid;
            SendPacket(success);
        }

        [PacketHandler(Opcode.CMSG_OPEN_ITEM)]
        void HandleOpenItem(OpenItem item)
        {
            WorldPacket packet = new WorldPacket(Opcode.CMSG_OPEN_ITEM);
            byte containerSlot = item.PackSlot != Enums.Modern.InventorySlots.Bag0 ? ModernVersion.AdjustInventorySlot(item.PackSlot) : item.PackSlot;
            byte slot = item.PackSlot == Enums.Modern.InventorySlots.Bag0 ? ModernVersion.AdjustInventorySlot(item.Slot) : item.Slot;
            packet.WriteUInt8(containerSlot);
            packet.WriteUInt8(slot);
            SendPacketToServer(packet);
        }

        [PacketHandler(Opcode.CMSG_SET_AMMO)]
        void HandleSetAmmo(SetAmmo ammo)
        {
            WorldPacket packet = new WorldPacket(Opcode.CMSG_SET_AMMO);
            packet.WriteUInt32(ammo.ItemId);
            SendPacketToServer(packet);
        }

        [PacketHandler(Opcode.CMSG_CANCEL_TEMP_ENCHANTMENT)]
        void HandleCancelTempEnchantment(CancelTempEnchantment cancel)
        {
            WorldPacket packet = new WorldPacket(Opcode.CMSG_CANCEL_TEMP_ENCHANTMENT);
            packet.WriteUInt32(cancel.EnchantmentSlot);
            SendPacketToServer(packet);
        }

        [PacketHandler(Opcode.CMSG_WRAP_ITEM)]
        void HandleWrapItem(WrapItem item)
        {
            WorldPacket packet = new WorldPacket(Opcode.CMSG_WRAP_ITEM);
            byte giftBag = item.GiftBag != Enums.Modern.InventorySlots.Bag0 ? ModernVersion.AdjustInventorySlot(item.GiftBag) : item.GiftBag;
            byte giftSlot = item.GiftBag == Enums.Modern.InventorySlots.Bag0 ? ModernVersion.AdjustInventorySlot(item.GiftSlot) : item.GiftSlot;
            byte itemBag = item.ItemBag != Enums.Modern.InventorySlots.Bag0 ? ModernVersion.AdjustInventorySlot(item.ItemBag) : item.ItemBag;
            byte itemSlot = item.ItemBag == Enums.Modern.InventorySlots.Bag0 ? ModernVersion.AdjustInventorySlot(item.ItemSlot) : item.ItemSlot;
            packet.WriteUInt8(giftBag);
            packet.WriteUInt8(giftSlot);
            packet.WriteUInt8(itemBag);
            packet.WriteUInt8(itemSlot);
            SendPacketToServer(packet);
        }
    }
}

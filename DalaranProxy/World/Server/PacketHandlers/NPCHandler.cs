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
        [PacketHandler(Opcode.CMSG_BANKER_ACTIVATE)]
        [PacketHandler(Opcode.CMSG_BINDER_ACTIVATE)]
        [PacketHandler(Opcode.CMSG_LIST_INVENTORY)]
        [PacketHandler(Opcode.CMSG_SPIRIT_HEALER_ACTIVATE)]
        [PacketHandler(Opcode.CMSG_TALK_TO_GOSSIP)]
        [PacketHandler(Opcode.CMSG_TRAINER_LIST)]
        [PacketHandler(Opcode.CMSG_BATTLEMASTER_HELLO)]
        [PacketHandler(Opcode.CMSG_AREA_SPIRIT_HEALER_QUERY)]
        [PacketHandler(Opcode.CMSG_AREA_SPIRIT_HEALER_QUEUE)]
        void HandleInteractWithNPC(InteractWithNPC interact)
        {
            WorldPacket packet = new WorldPacket(interact.GetUniversalOpcode());
            packet.WriteGuid(interact.CreatureGUID.To64(GetSession().GameState));
            SendPacketToServer(packet);
        }

        [PacketHandler(Opcode.CMSG_GOSSIP_SELECT_OPTION)]
        void HandleGossipSelectOption(GossipSelectOption gossip)
        {
            // Decode option index from modern GossipOptionID (-((menuId << 8) | optionIndex))
            const int GossipOptionIndexMask = 0xFF;
            var optionIndex = (int)(-gossip.GossipIndex) & GossipOptionIndexMask;

            if (GetSession().GameState.CurrentGossipOptions.TryGetValue(optionIndex, out var option))
            {
                // OptionIcon 5 = Binder (innkeeper "make this your home")
                if (option.OptionIcon == (byte)GossipOptionIcon.Interact2)
                {
                    // Send SMSG_NPC_INTERACTION_OPEN_RESULT to trigger modern binder flow
                    NPCInteractionOpenResult result = new NPCInteractionOpenResult();
                    result.Npc = GetSession().GameState.CurrentInteractedWithNPC;
                    result.InteractionType = PlayerInteractionType.Binder;
                    result.Success = true;
                    SendPacket(result);

                    GossipComplete complete = new GossipComplete();
                    SendPacket(complete);

                    return; // Don't forward to legacy server yet - wait for CMSG_BINDER_ACTIVATE
                }
            }

            WorldPacket packet = new WorldPacket(Opcode.CMSG_GOSSIP_SELECT_OPTION);
            packet.WriteGuid(gossip.GossipUnit.To64(GetSession().GameState));
            packet.WriteUInt32(gossip.GossipID);
            packet.WriteUInt32((uint)optionIndex);
            SendPacketToServer(packet);
        }

        [PacketHandler(Opcode.CMSG_BUY_BANK_SLOT)]
        void HandleBuyBankSlot(BuyBankSlot bank)
        {
            WorldPacket packet = new WorldPacket(Opcode.CMSG_BUY_BANK_SLOT);
            packet.WriteGuid(bank.Guid.To64(GetSession().GameState));
            SendPacketToServer(packet);
        }

        [PacketHandler(Opcode.CMSG_TRAINER_BUY_SPELL)]
        void HandleTrainerBuySpell(TrainerBuySpell buy)
        {
            WorldPacket packet = new WorldPacket(Opcode.CMSG_TRAINER_BUY_SPELL);
            packet.WriteGuid(buy.TrainerGUID.To64(GetSession().GameState));
            packet.WriteUInt32(buy.SpellID);
            SendPacketToServer(packet);
        }

        [PacketHandler(Opcode.CMSG_CONFIRM_RESPEC_WIPE)]
        void HandleConfirmRespecWipe(ConfirmRespecWipe respec)
        {
            switch (respec.RespecType)
            {
                case SpecResetType.Talents:
                {
                    WorldPacket packet = new WorldPacket(Opcode.MSG_TALENT_WIPE_CONFIRM);
                    packet.WriteGuid(respec.TrainerGUID.To64(GetSession().GameState));
                    SendPacketToServer(packet);
                    break;
                }
                case SpecResetType.PetTalents:
                {
                    WorldPacket packet = new WorldPacket(Opcode.CMSG_PET_UNLEARN);
                    packet.WriteGuid(respec.TrainerGUID.To64(GetSession().GameState));
                    SendPacketToServer(packet);
                    break;
                }
                default:
                {
                    Log.Print(LogType.Error, $"Unhandled respec type {respec.RespecType}.");
                    break;
                }
            }
        }
    }
}

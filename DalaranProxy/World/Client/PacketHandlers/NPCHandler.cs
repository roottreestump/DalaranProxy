using Framework;
using Framework.GameMath;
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
        [PacketHandler(Opcode.SMSG_GOSSIP_MESSAGE)]
        void HandleGossipmessage(WorldPacket packet)
        {
            WowGuid128 gossipGUID = packet.ReadGuid().To128(GetSession().GameState);
            GetSession().GameState.CurrentInteractedWithNPC = gossipGUID;

            const int GossipMenuIdShift = 8;
            int gossipID;
            gossipID = packet.ReadInt32();

            GetSession().GameState.CurrentGossipMenuId = gossipID;
            GetSession().GameState.CurrentGossipOptions.Clear();

            int textID = packet.ReadInt32();

            uint optionsCount = packet.ReadUInt32();

            List<ClientGossipOption> gossipOptions = new();
            for (uint i = 0; i < optionsCount; i++)
            {
                ClientGossipOption option = new ClientGossipOption();
                option.OptionIndex = packet.ReadInt32();
                option.GossipOptionID = -((gossipID << GossipMenuIdShift) | option.OptionIndex);
                option.OptionIcon = packet.ReadUInt8();
                option.OptionFlags = (byte)(packet.ReadBool() ? 1 : 0); // Code Box

                option.OptionCost = packet.ReadInt32();

                option.Text = packet.ReadCString();

                option.Confirm = packet.ReadCString();

                option.GossipOptionID = -((gossipID << GossipMenuIdShift) | option.OptionIndex);

                // Store for later lookup when client selects an option
                GetSession().GameState.CurrentGossipOptions[option.OptionIndex] = option;

                gossipOptions.Add(option);
            }

            uint questsCount = packet.ReadUInt32();

            List<ClientGossipQuest> gossipQuests = new();
            for (uint i = 0; i < questsCount; i++)
            {
                ClientGossipQuest quest = ReadGossipQuestOption(packet);
                gossipQuests.Add(quest);
            }


            // If no gossip options, only quests - send QuestGiverQuestListMessage
            if (optionsCount == 0 && questsCount > 0)
            {
                string greeting = GameData.GetNpcText((uint)textID);

                if (!String.IsNullOrEmpty(greeting))
                {
                    QuestGiverQuestListMessage questList = new QuestGiverQuestListMessage();
                    questList.QuestGiverGUID = gossipGUID;
                    questList.GreetEmoteDelay = 0;
                    questList.GreetEmoteType = 0;
                    questList.QuestOptions = gossipQuests;
                    questList.Greeting = greeting;
                    SendPacketToClient(questList);
                }
                else
                {
                    GetSession().GameState.PendingGossip = new PendingGossipData
                    {
                        GossipGUID = gossipGUID,
                        TextID = textID,
                        QuestOptions = gossipQuests
                    };

                    WorldPacket queryPacket = new WorldPacket(Opcode.CMSG_QUERY_NPC_TEXT);
                    queryPacket.WriteUInt32((uint)textID);
                    queryPacket.WriteGuid(gossipGUID.To64(GetSession().GameState));
                    SendPacket(queryPacket);
                }
            }
            else
            {
                GossipMessagePkt gossip = new GossipMessagePkt();
                gossip.GossipGUID = gossipGUID;
                gossip.GossipID = gossipID;
                gossip.TextID = textID;
                gossip.GossipOptions = gossipOptions;
                gossip.GossipQuests = gossipQuests;
                SendPacketToClient(gossip);
            }
        }

        [PacketHandler(Opcode.SMSG_GOSSIP_COMPLETE)]
        void HandleGossipComplete(WorldPacket packet)
        {
            GossipComplete gossip = new GossipComplete();
            SendPacketToClient(gossip);
        }

        [PacketHandler(Opcode.SMSG_GOSSIP_POI)]
        void HandleGossipPoi(WorldPacket packet)
        {
            GossipPOI poi = new();
            poi.Flags = packet.ReadUInt32();
            poi.Pos = new Vector3(packet.ReadVector2());
            poi.Icon = packet.ReadUInt32();
            poi.Importance = packet.ReadUInt32();
            poi.Name = packet.ReadCString();
            SendPacketToClient(poi);
        }

        [PacketHandler(Opcode.SMSG_BINDER_CONFIRM)]
        void HandleBinderConfirm(WorldPacket packet)
        {
            WowGuid128 binderGuid = packet.ReadGuid().To128(GetSession().GameState);

            PlayerBound playerBound = new PlayerBound();
            playerBound.BinderGUID = binderGuid;
            playerBound.AreaID = GetSession().GameState.CurrentZoneId;
            SendPacketToClient(playerBound);
        }

        [PacketHandler(Opcode.SMSG_VENDOR_INVENTORY)]
        void HandleVendorInventory(WorldPacket packet)
        {
            VendorInventory vendor = new VendorInventory();
            vendor.VendorGUID = packet.ReadGuid().To128(GetSession().GameState);
            GetSession().GameState.CurrentInteractedWithNPC = vendor.VendorGUID;
            byte itemsCount = packet.ReadUInt8();

            if (itemsCount == 0)
            {
                vendor.Reason = packet.ReadUInt8();
                SendPacketToClient(vendor);
                return;
            }

            for (byte i = 0; i < itemsCount; i++)
            {
                VendorItem vendorItem = new();
                vendorItem.Slot = packet.ReadInt32();
                vendorItem.Item.ItemID = packet.ReadUInt32();
                packet.ReadUInt32(); // Display Id
                vendorItem.Quantity = packet.ReadInt32();
                vendorItem.Price = packet.ReadUInt32();
                vendorItem.Durability = packet.ReadInt32();
                vendorItem.StackCount = packet.ReadUInt32();
                vendorItem.ExtendedCostID = packet.ReadInt32();
                GetSession().GameState.SetItemBuyCount(vendorItem.Item.ItemID, vendorItem.StackCount);
                vendor.Items.Add(vendorItem);
            }

            SendPacketToClient(vendor);
        }

        [PacketHandler(Opcode.SMSG_SHOW_BANK)]
        void HandleShowBank(WorldPacket packet)
        {
            ShowBank bank = new ShowBank();
            bank.Guid = packet.ReadGuid().To128(GetSession().GameState);
            GetSession().GameState.CurrentInteractedWithNPC = bank.Guid;
            SendPacketToClient(bank);
        }

        [PacketHandler(Opcode.SMSG_TRAINER_LIST)]
        void HandleTrainerList(WorldPacket packet)
        {
            TrainerList trainer = new TrainerList();
            trainer.TrainerGUID = packet.ReadGuid().To128(GetSession().GameState);
            GetSession().GameState.CurrentInteractedWithNPC = trainer.TrainerGUID;
            trainer.TrainerID = trainer.TrainerGUID.GetEntry();
            trainer.TrainerType = packet.ReadInt32();
            int count = packet.ReadInt32();
            for (int i = 0; i < count; ++i)
            {
                TrainerListSpell spell = new();
                uint spellId = packet.ReadUInt32();
                spell.SpellID = spellId;
                TrainerSpellStateLegacy stateOld = (TrainerSpellStateLegacy)packet.ReadUInt8();
                TrainerSpellStateModern stateNew = (TrainerSpellStateModern)Enum.Parse(typeof(TrainerSpellStateModern), stateOld.ToString());
                spell.Usable = stateNew;
                spell.MoneyCost = packet.ReadUInt32();
                packet.ReadInt32(); // Profession Dialog
                packet.ReadInt32(); // Profession Button
                spell.ReqLevel = packet.ReadUInt8();
                spell.ReqSkillLine = packet.ReadUInt32();
                spell.ReqSkillRank = packet.ReadUInt32();
                spell.ReqAbility[0] = packet.ReadUInt32();
                spell.ReqAbility[1] = packet.ReadUInt32();
                spell.ReqAbility[2] = packet.ReadUInt32();
                trainer.Spells.Add(spell);
            }
            trainer.Greeting = packet.ReadCString();
            SendPacketToClient(trainer);
        }

        [PacketHandler(Opcode.SMSG_TRAINER_BUY_FAILED)]
        void HandleTrainerBuyFailed(WorldPacket packet)
        {
            TrainerBuyFailed buy = new();
            buy.TrainerGUID = packet.ReadGuid().To128(GetSession().GameState);
            buy.SpellID = packet.ReadUInt32();
            buy.TrainerFailedReason = packet.ReadUInt32();
            SendPacketToClient(buy);
            ChatPkt chat = new ChatPkt(GetSession(), ChatMessageTypeModern.System, $"Failed to learn Spell {buy.SpellID} (Reason {buy.TrainerFailedReason}).");
            SendPacketToClient(chat);
        }

        [PacketHandler(Opcode.MSG_TALENT_WIPE_CONFIRM)]
        void HandleTalentWipeConfirm(WorldPacket packet)
        {
            RespecWipeConfirm respec = new();
            respec.TrainerGUID = packet.ReadGuid().To128(GetSession().GameState);
            respec.Cost = packet.ReadUInt32();
            SendPacketToClient(respec);
        }

        [PacketHandler(Opcode.SMSG_SPIRIT_HEALER_CONFIRM)]
        void HandleSpiritHealerConfirm(WorldPacket packet)
        {
            WowGuid128 guid = packet.ReadGuid().To128(GetSession().GameState);

            // Modern client expects NPC_INTERACTION_OPEN_RESULT with type 18 (SpiritHealer)
            NPCInteractionOpenResult result = new NPCInteractionOpenResult();
            result.Npc = guid;
            result.InteractionType = PlayerInteractionType.SpiritHealer;
            result.Success = true;
            SendPacketToClient(result);
        }
    }
}

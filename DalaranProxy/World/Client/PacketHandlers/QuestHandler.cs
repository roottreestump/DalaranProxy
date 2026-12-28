using Framework;
using DalaranProxy.Enums;
using DalaranProxy.World.Enums;
using DalaranProxy.World.Objects;
using DalaranProxy.World.Server.Packets;
using System;
using Framework.Logging;

namespace DalaranProxy.World.Client
{
    public partial class WorldClient
    {
        // Handlers for SMSG opcodes coming from the legacy world server
        [PacketHandler(Opcode.SMSG_QUEST_GIVER_QUEST_DETAILS)]
        void HandleQuestGiverQuestDetails(WorldPacket packet)
        {
            QuestGiverQuestDetails quest = new();
            quest.QuestGiverGUID = packet.ReadGuid().To128(GetSession().GameState);
            GetSession().GameState.CurrentInteractedWithNPC = quest.QuestGiverGUID;

            quest.InformUnit = packet.ReadGuid().To128(GetSession().GameState);

            quest.QuestID = packet.ReadUInt32();
            quest.QuestTitle = packet.ReadCString();
            quest.DescriptionText = packet.ReadCString();
            quest.LogDescription = packet.ReadCString();

            quest.AutoLaunched = packet.ReadBool();

            quest.QuestFlags[0] = packet.ReadUInt32();

            quest.SuggestedPartyMembers = packet.ReadUInt32();

            packet.ReadUInt8(); // Unknown

            ReadExtraQuestInfo(packet, quest.Rewards, false);

            var emoteCount = packet.ReadUInt32();
            for (var i = 0; i < emoteCount; i++)
            {
                quest.DescEmotes[i].Type = packet.ReadUInt32();
                quest.DescEmotes[i].Delay = packet.ReadUInt32();
            }
            SendPacketToClient(quest);
        }

        void ReadExtraQuestInfo(WorldPacket packet, QuestRewards rewards, bool readFlags)
        {
            rewards.ChoiceItemCount = packet.ReadUInt32();
            for (var i = 0; i < rewards.ChoiceItemCount; i++)
            {
                rewards.ChoiceItems[i].Item.ItemID = packet.ReadUInt32();
                rewards.ChoiceItems[i].Quantity = packet.ReadUInt32();
                packet.ReadUInt32(); // Choice Item Display Id
            }

            var rewardCount = packet.ReadUInt32();
            for (var i = 0; i < rewardCount; i++)
            {
                rewards.ItemID[i] = packet.ReadUInt32();
                rewards.ItemQty[i] = packet.ReadUInt32();
                packet.ReadUInt32(); // Reward Item Display Id
            }

            rewards.Money = packet.ReadUInt32();

            rewards.XP = packet.ReadUInt32();

            rewards.Honor = packet.ReadUInt32();

            packet.ReadFloat(); // Honor Multiplier

            if (readFlags)
                packet.ReadUInt32(); // Quest Flags

            rewards.SpellCompletionID = packet.ReadUInt32();

            packet.ReadUInt32(); // Spell Cast Id

            rewards.Title = packet.ReadUInt32();

            rewards.NumSkillUps = packet.ReadUInt32(); // Bonus Talents
            packet.ReadUInt32(); // Arena Points
            packet.ReadUInt32(); // Unk
            for (var i = 0; i < QuestConst.QuestRewardReputationsCount; i++)
                rewards.FactionID[i] = packet.ReadUInt32(); // Reputation Faction

            for (var i = 0; i < QuestConst.QuestRewardReputationsCount; i++)
                rewards.FactionValue[i] = packet.ReadInt32(); // Reputation Value Id

            for (var i = 0; i < QuestConst.QuestRewardReputationsCount; i++)
                packet.ReadInt32(); // Reputation Value
        }

        [PacketHandler(Opcode.SMSG_QUEST_GIVER_STATUS)]
        void HandleQuestGiverStatus(WorldPacket packet)
        {
            QuestGiverStatusPkt response = new QuestGiverStatusPkt();
            response.QuestGiver.Guid = packet.ReadGuid().To128(GetSession().GameState);
            response.QuestGiver.Status = LegacyVersion.ConvertQuestGiverStatus(packet.ReadUInt8());
            SendPacketToClient(response);
        }

        [PacketHandler(Opcode.SMSG_QUEST_GIVER_STATUS_MULTIPLE)]
        void HandleQuestGiverStatusMultple(WorldPacket packet)
        {
            QuestGiverStatusMultiple response = new QuestGiverStatusMultiple();
            int count = packet.ReadInt32();
            for (int i = 0; i < count; i++)
            {
                QuestGiverInfo info = new();
                info.Guid = packet.ReadGuid().To128(GetSession().GameState);
                info.Status = LegacyVersion.ConvertQuestGiverStatus(packet.ReadUInt8());
                response.QuestGivers.Add(info);
            }
            SendPacketToClient(response);
        }

        [PacketHandler(Opcode.SMSG_QUEST_GIVER_QUEST_LIST_MESSAGE)]
        void HandleQuestGiverQuestListMessage(WorldPacket packet)
        {
            QuestGiverQuestListMessage quests = new QuestGiverQuestListMessage();
            quests.QuestGiverGUID = packet.ReadGuid().To128(GetSession().GameState);
            GetSession().GameState.CurrentInteractedWithNPC = quests.QuestGiverGUID;
            quests.Greeting = packet.ReadCString();
            quests.GreetEmoteDelay = packet.ReadUInt32();
            quests.GreetEmoteType = packet.ReadUInt32();

            byte count = packet.ReadUInt8();
            for (int i = 0; i < count; i++)
            {
                ClientGossipQuest quest = ReadGossipQuestOption(packet);
                quests.QuestOptions.Add(quest);
            }
            SendPacketToClient(quests);
        }

        ClientGossipQuest ReadGossipQuestOption(WorldPacket packet)
        {
            ClientGossipQuest quest = new();
            quest.QuestID = packet.ReadUInt32();
            quest.QuestType = packet.ReadInt32();

            quest.QuestLevel = packet.ReadInt32();

            quest.QuestFlags = packet.ReadUInt32();

            quest.Repeatable = packet.ReadBool();

            quest.QuestTitle = packet.ReadCString();
            return quest;
        }

        [PacketHandler(Opcode.SMSG_QUEST_GIVER_REQUEST_ITEMS)]
        void HandleQuestGiverRequestItems(WorldPacket packet)
        {
            QuestGiverRequestItems quest = new QuestGiverRequestItems();
            quest.QuestGiverGUID = packet.ReadGuid().To128(GetSession().GameState);
            GetSession().GameState.CurrentInteractedWithNPC = quest.QuestGiverGUID;
            quest.QuestGiverCreatureID = quest.QuestGiverGUID.GetEntry();
            quest.QuestID = packet.ReadUInt32();
            quest.QuestTitle = packet.ReadCString();
            quest.CompletionText = packet.ReadCString();
            quest.CompEmoteDelay = packet.ReadUInt32();
            quest.CompEmoteType = packet.ReadUInt32();
            quest.AutoLaunched = packet.ReadUInt32() != 0;

            quest.QuestFlags[0] = packet.ReadUInt32();

            quest.SuggestPartyMembers = packet.ReadUInt32();

            quest.MoneyToGet = packet.ReadInt32();

            uint itemsCount = packet.ReadUInt32();
            for (int i = 0; i < itemsCount; i++)
            {
                QuestObjectiveCollect item = new();
                item.ObjectID = packet.ReadUInt32();
                item.Amount = packet.ReadUInt32();
                packet.ReadUInt32(); // Item Display Id
                quest.Collect.Add(item);
            }

            // flags
            const uint LegacyCanCompleteFlags = 0x03;
            const uint StatusFlagsCanComplete = 223;
            const uint StatusFlagsCannotComplete = 219;
            uint statusFlags = packet.ReadUInt32();
            if ((statusFlags & LegacyCanCompleteFlags) != 0)
                quest.StatusFlags = StatusFlagsCanComplete;
            else
                quest.StatusFlags = StatusFlagsCannotComplete;
            packet.ReadUInt32(); // Unk flags 2
            packet.ReadUInt32(); // Unk flags 3
            packet.ReadUInt32(); // Unk flags 4
            SendPacketToClient(quest);
        }

        [PacketHandler(Opcode.SMSG_QUEST_GIVER_OFFER_REWARD_MESSAGE)]
        void HandleQuestGiverOfferRewardMessage(WorldPacket packet)
        {
            QuestGiverOfferRewardMessage quest = new QuestGiverOfferRewardMessage();
            quest.QuestData.QuestGiverGUID = packet.ReadGuid().To128(GetSession().GameState);
            GetSession().GameState.CurrentInteractedWithNPC = quest.QuestData.QuestGiverGUID;
            quest.QuestData.QuestGiverCreatureID = quest.QuestData.QuestGiverGUID.GetEntry();
            quest.QuestData.QuestID = packet.ReadUInt32();
            quest.QuestTitle = packet.ReadCString();
            quest.RewardText = packet.ReadCString();

            quest.QuestData.AutoLaunched = packet.ReadBool();

            quest.QuestData.QuestFlags[0] = packet.ReadUInt32();

            quest.QuestData.SuggestedPartyMembers = packet.ReadUInt32();

            uint emotesCount = packet.ReadUInt32();
            for (int i = 0; i < emotesCount; i++)
            {
                QuestDescEmote emote = new();
                emote.Delay = packet.ReadUInt32();
                emote.Type = packet.ReadUInt32();
            }

            ReadExtraQuestInfo(packet, quest.QuestData.Rewards, true);
            GameData.CacheQuestChoiceItems(quest.QuestData.QuestID, quest.QuestData.Rewards);

            SendPacketToClient(quest);
        }

        [PacketHandler(Opcode.SMSG_QUEST_GIVER_QUEST_COMPLETE)]
        void HandleQuestGiverQuestComplete(WorldPacket packet)
        {
            QuestGiverQuestComplete quest = new QuestGiverQuestComplete();
            quest.QuestID = packet.ReadUInt32();

            GetSession().GameState.CurrentPlayerStorage.CompletedQuests.MarkQuestAsCompleted(quest.QuestID);

            quest.XPReward = packet.ReadUInt32();
            quest.MoneyReward = packet.ReadInt32();

            packet.ReadInt32(); // Honor
            packet.ReadInt32(); // Talents
            packet.ReadInt32(); // Arena Points

            uint itemId = 0;
            uint itemCount = 0;

            quest.ItemReward.ItemID = itemId;

            QuestTemplate questTemplate = GameData.GetQuestTemplate((uint)quest.QuestID);
            if (questTemplate != null && questTemplate.RewardNextQuest == 0)
            {
                quest.LaunchQuest = false;

                // Keeps the quest window open after turning in a quest.
                quest.LaunchGossip = false;
            }

            SendPacketToClient(quest);

            const byte ToastTypeNewItem = 0;
            const byte ToastTypeMoney = 2;
            DisplayToast toast = new();
            toast.QuestID = quest.QuestID;
            if (itemId != 0 && itemCount != 0)
            {
                toast.Quantity = 1;
                toast.Type = ToastTypeNewItem;
                toast.ItemReward.ItemID = itemId;
            }
            else
            {
                toast.Quantity = 60;
                toast.Type = ToastTypeMoney;
            }
            SendPacketToClient(toast);
        }

        [PacketHandler(Opcode.SMSG_QUEST_GIVER_QUEST_FAILED)]
        void HandleQuestGiverQuestFailed(WorldPacket packet)
        {
            QuestGiverQuestFailed quest = new QuestGiverQuestFailed();
            quest.QuestID = packet.ReadUInt32();
            quest.Reason = LegacyVersion.ConvertInventoryResult(packet.ReadUInt32());
            SendPacketToClient(quest);
        }

        [PacketHandler(Opcode.SMSG_QUEST_GIVER_INVALID_QUEST)]
        void HandleQuestGiverInvalidQuest(WorldPacket packet)
        {
            QuestGiverInvalidQuest quest = new QuestGiverInvalidQuest();
            quest.Reason = (QuestFailedReasons)packet.ReadUInt32();
            SendPacketToClient(quest);
        }

        [PacketHandler(Opcode.SMSG_QUEST_UPDATE_COMPLETE)]
        [PacketHandler(Opcode.SMSG_QUEST_UPDATE_FAILED)]
        [PacketHandler(Opcode.SMSG_QUEST_UPDATE_FAILED_TIMER)]
        void HandleQuestUpdateStatus(WorldPacket packet)
        {
            QuestUpdateStatus quest = new QuestUpdateStatus(packet.GetUniversalOpcode(false));
            quest.QuestID = packet.ReadUInt32();
            SendPacketToClient(quest);
        }

        [PacketHandler(Opcode.SMSG_QUEST_UPDATE_ADD_ITEM)]
        void HandleQuestUpdateAddItem(WorldPacket packet)
        {
            uint itemId = packet.ReadUInt32();
            uint count = packet.ReadUInt32();

            QuestObjective objective = GameData.GetQuestObjectiveForItem(itemId);
            if (objective == null)
            {
                var updateFields = GetSession().GameState.GetCachedObjectFieldsLegacy(GetSession().GameState.CurrentPlayerGuid);
                int questsCount = LegacyVersion.GetQuestLogSize();
                for (int i = 0; i < questsCount; i++)
                {
                    QuestLog logEntry = ReadQuestLogEntry(i, null, updateFields);
                    if (logEntry == null || logEntry.QuestID == null)
                        continue;

                    if (GameData.GetQuestTemplate((uint)logEntry.QuestID) == null)
                    {
                        WorldPacket packet2 = new WorldPacket(Opcode.CMSG_QUERY_QUEST_INFO);
                        packet2.WriteUInt32((uint)logEntry.QuestID);
                        SendPacketToServer(packet2);
                    }
                }
            }
        }

        [PacketHandler(Opcode.SMSG_QUEST_UPDATE_ADD_KILL)]
        void HandleQuestUpdateAddKill(WorldPacket packet)
        {
            QuestUpdateAddCredit credit = new QuestUpdateAddCredit();
            credit.QuestID = packet.ReadUInt32();
            var entry = packet.ReadEntry();
            credit.ObjectID = entry.Key;
            credit.ObjectiveType = entry.Value ? QuestObjectiveType.GameObject : QuestObjectiveType.Monster;
            credit.Count = (ushort)packet.ReadUInt32();
            credit.Required = (ushort)packet.ReadUInt32();
            credit.VictimGUID = packet.ReadGuid().To128(GetSession().GameState);
            SendPacketToClient(credit);
        }

        [PacketHandler(Opcode.SMSG_QUEST_CONFIRM_ACCEPT)]
        void HandleQuestConfirmAccept(WorldPacket packet)
        {
            QuestConfirmAccept quest = new QuestConfirmAccept();
            quest.QuestID = packet.ReadUInt32();
            quest.QuestTitle = packet.ReadCString();
            quest.InitiatedBy = packet.ReadGuid().To128(GetSession().GameState);
            SendPacketToClient(quest);
        }

        [PacketHandler(Opcode.MSG_QUEST_PUSH_RESULT)]
        void HandleQuestPushResult(WorldPacket packet)
        {
            QuestPushResult quest = new QuestPushResult();
            quest.SenderGUID = packet.ReadGuid().To128(GetSession().GameState);
            quest.Result = (QuestPushReason)packet.ReadUInt8();
            SendPacketToClient(quest);
        }

        [PacketHandler(Opcode.SMSG_QUERY_QUESTS_COMPLETED_RESPONSE)]
        void HandleQueryQuestsCompletedResponse(WorldPacket packet)
        {
            uint count = packet.ReadUInt32();

            var realmName = GetSession().GameState.CurrentPlayerInfo.Realm.Name;
            var playerName = GetSession().GameState.CurrentPlayerInfo.Name;

            for (uint i = 0; i < count; i++)
            {
                uint questId = packet.ReadUInt32();
                GetSession().AccountMetaDataMgr.MarkQuestAsCompleted(realmName, playerName, questId);
            }

            GetSession().GameState.CurrentPlayerStorage.CompletedQuests.Reload();

            UpdateObject updateObject = new UpdateObject(GetSession());
            ObjectUpdate updateData = new ObjectUpdate(GetSession().GameState.CurrentPlayerGuid, UpdateTypeModern.Values, GetSession());
            GetSession().GameState.CurrentPlayerStorage.CompletedQuests.WriteAllCompletedIntoArray(updateData.ActivePlayerData.QuestCompleted);

            updateObject.ObjectUpdates.Add(updateData);
            SendPacketToClient(updateObject);
        }
    }
}

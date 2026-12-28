using Framework;
using Framework.Logging;
using DalaranProxy.Enums;
using DalaranProxy.World.Enums;
using DalaranProxy.World.Objects;
using DalaranProxy.World.Server.Packets;
using System;
using System.Collections.Generic;
using static DalaranProxy.World.Server.Packets.QueryPageTextResponse;

namespace DalaranProxy.World.Client
{
    public partial class WorldClient
    {
        // Handlers for SMSG opcodes coming from the legacy world server
        [PacketHandler(Opcode.SMSG_QUERY_TIME_RESPONSE)]
        void HandleQueryTimeResponse(WorldPacket packet)
        {
            QueryTimeResponse response = new QueryTimeResponse();
            response.CurrentTime = packet.ReadInt32();
            if (packet.CanRead())
                packet.ReadInt32(); // Next Daily Quest Reset Time
            SendPacketToClient(response);
        }
        [PacketHandler(Opcode.SMSG_QUERY_QUEST_INFO_RESPONSE)]
        void HandleQueryQuestInfoResponse(WorldPacket packet)
        {
            QueryQuestInfoResponse response = new QueryQuestInfoResponse();
            var id = packet.ReadEntry();
            response.QuestID = (uint)id.Key;
            if (id.Value) // entry is masked
            {
                response.Allow = false;
                SendPacketToClient(response);
                return;
            }

            response.Allow = true;
            response.Info = new QuestTemplate();
            QuestTemplate quest = response.Info;

            quest.QuestID = response.QuestID;
            quest.QuestType = packet.ReadInt32();
            quest.QuestLevel = packet.ReadInt32();

            quest.MinLevel = packet.ReadInt32();

            quest.QuestSortID = packet.ReadInt32();
            quest.QuestInfoID = packet.ReadUInt32();

            quest.SuggestedGroupNum = packet.ReadUInt32();

            // StorageIndex picks the quest log counter the client shows. 3.3.5 has 4 counters, by creature/object
            // slot (the PvP kill count shares counter 0); objectives without a counter get the indexes after them.
            const int LegacyQuestObjectivesCount = 4;
            const int LegacyRequiredFactionCount = 2;
            sbyte objectiveCounter = LegacyQuestObjectivesCount;
            for (int i = 0; i < LegacyRequiredFactionCount; i++)
            {
                int factionId = packet.ReadInt32(); // RequiredFactionID
                int factionValue = packet.ReadInt32(); // RequiredFactionValue
                if (factionId != 0 && factionValue != 0)
                {
                    QuestObjective objective = new QuestObjective();
                    objective.QuestID = response.QuestID;
                    objective.Id = QuestObjective.QuestObjectiveCounter++;
                    objective.StorageIndex = objectiveCounter++;
                    objective.Type = QuestObjectiveType.MinReputation;
                    objective.ObjectID = factionId;
                    objective.Amount = factionValue;
                    quest.Objectives.Add(objective);
                }
            }

            quest.RewardNextQuest = packet.ReadUInt32();

            quest.RewardXPDifficulty = packet.ReadUInt32();

            int rewOrReqMoney = packet.ReadInt32();
            if (rewOrReqMoney >= 0)
                quest.RewardMoney = rewOrReqMoney;
            else
            {
                QuestObjective objective = new QuestObjective();
                objective.QuestID = response.QuestID;
                objective.Id = QuestObjective.QuestObjectiveCounter++;
                objective.StorageIndex = objectiveCounter++;
                objective.Type = QuestObjectiveType.Money;
                objective.ObjectID = 0;
                objective.Amount = -rewOrReqMoney;
                quest.Objectives.Add(objective);
            }
            quest.RewardBonusMoney = packet.ReadUInt32();
            quest.RewardDisplaySpell[0] = packet.ReadUInt32();
            quest.RewardSpell = packet.ReadUInt32();
            quest.RewardHonor = packet.ReadUInt32();

            quest.RewardKillHonor = packet.ReadFloat();

            quest.StartItem = packet.ReadUInt32();
            quest.Flags = packet.ReadUInt32();

            quest.RewardTitle = packet.ReadUInt32();
            int requiredPlayerKills = packet.ReadInt32();
            if (requiredPlayerKills != 0)
            {
                QuestObjective objective = new QuestObjective();
                objective.QuestID = response.QuestID;
                objective.Id = QuestObjective.QuestObjectiveCounter++;
                objective.StorageIndex = 0;
                objective.Type = QuestObjectiveType.PlayerKills;
                objective.ObjectID = 0;
                objective.Amount = requiredPlayerKills;
                quest.Objectives.Add(objective);
            }
            packet.ReadUInt32(); // RewardTalents

            quest.RewardArenaPoints = packet.ReadInt32();

            packet.ReadInt32(); // Unk

            for (int i = 0; i < QuestConst.QuestRewardItemCount; i++)
            {
                quest.RewardItems[i] = packet.ReadUInt32();
                quest.RewardAmount[i] = packet.ReadUInt32();
            }

            for (int i = 0; i < QuestConst.QuestRewardChoicesCount; i++)
            {
                QuestInfoChoiceItem choiceItem = new QuestInfoChoiceItem();
                choiceItem.ItemID = packet.ReadUInt32();
                choiceItem.Quantity = packet.ReadUInt32();

                uint displayId = GameData.GetItemDisplayId(choiceItem.ItemID);
                if (displayId != 0)
                    choiceItem.DisplayID = displayId;

                quest.UnfilteredChoiceItems[i] = choiceItem;
            }
            for (int i = 0; i < QuestConst.QuestRewardReputationsCount; i++)
                quest.RewardFactionID[i] = packet.ReadUInt32();

            for (int i = 0; i < QuestConst.QuestRewardReputationsCount; i++)
                quest.RewardFactionValue[i] = packet.ReadInt32();

            for (int i = 0; i < QuestConst.QuestRewardReputationsCount; i++)
                quest.RewardFactionOverride[i] = (int)packet.ReadUInt32();

            quest.POIContinent = packet.ReadUInt32();
            quest.POIx = packet.ReadFloat();
            quest.POIy = packet.ReadFloat();
            quest.POIPriority = packet.ReadUInt32();
            quest.LogTitle = packet.ReadCString();
            quest.LogDescription = packet.ReadCString();
            quest.QuestDescription = packet.ReadCString();
            quest.AreaDescription = packet.ReadCString();

            quest.QuestCompletionLog = packet.ReadCString();

            var reqId = new KeyValuePair<int, bool>[LegacyQuestObjectivesCount];
            const int reqItemFieldCount = 6;
            int[] requiredItemID = new int[reqItemFieldCount];
            int[] requiredItemCount = new int[reqItemFieldCount];
            List<int> objectiveSlotIndices = new List<int>();

            for (int i = 0; i < LegacyQuestObjectivesCount; i++)
            {
                reqId[i] = packet.ReadEntry();
                bool isGo = reqId[i].Value;

                int creatureOrGoId = reqId[i].Key;
                int creatureOrGoAmount = packet.ReadInt32();

                if (creatureOrGoId != 0 && creatureOrGoAmount != 0)
                {
                    QuestObjective objective = new QuestObjective();
                    objective.QuestID = response.QuestID;
                    objective.Id = QuestObjective.QuestObjectiveCounter++;
                    objective.StorageIndex = (sbyte)i;
                    objective.Type = isGo ? QuestObjectiveType.GameObject : QuestObjectiveType.Monster;
                    objective.ObjectID = creatureOrGoId;
                    objective.Amount = Math.Abs(creatureOrGoAmount);
                    quest.Objectives.Add(objective);
                    objectiveSlotIndices.Add(i);
                }

                requiredItemID[i] = packet.ReadInt32();

                requiredItemCount[i] = packet.ReadInt32();
            }
            for (int i = 0; i < reqItemFieldCount; i++)
            {
                requiredItemID[i] = packet.ReadInt32();
                requiredItemCount[i] = packet.ReadInt32();
            }

            for (int i = 0; i < reqItemFieldCount; i++)
            {
                if (requiredItemID[i] != 0 && requiredItemCount[i] != 0)
                {
                    QuestObjective objective = new QuestObjective();
                    objective.QuestID = response.QuestID;
                    objective.Id = QuestObjective.QuestObjectiveCounter++;
                    objective.StorageIndex = objectiveCounter++;
                    objective.Type = QuestObjectiveType.Item;
                    objective.ObjectID = requiredItemID[i];
                    objective.Amount = requiredItemCount[i];
                    quest.Objectives.Add(objective);
                }
            }

            for (int i = 0; i < LegacyQuestObjectivesCount; i++)
            {
                string objectiveText = packet.ReadCString();

                int objectiveIndex = objectiveSlotIndices.IndexOf(i);
                if (objectiveIndex >= 0 && objectiveIndex < quest.Objectives.Count)
                {
                    quest.Objectives[objectiveIndex].Description = objectiveText;
                }
            }

            // Placeholders
            const int ExaltedReputationRank = 7;
            const int QuestAcceptedSoundKitId = 890;
            const int QuestCompleteSoundKitId = 878;
            quest.QuestMaxScalingLevel = 255;
            quest.RewardXPMultiplier = 1;
            quest.RewardMoneyMultiplier = 1;
            quest.RewardArtifactXPMultiplier = 1;
            for (int i = 0; i < QuestConst.QuestRewardReputationsCount; i++)
                quest.RewardFactionCapIn[i] = ExaltedReputationRank;
            quest.AllowableRaces = 511;
            quest.AcceptedSoundKitID = QuestAcceptedSoundKitId;
            quest.CompleteSoundKitID = QuestCompleteSoundKitId;

            GameData.StoreQuestTemplate(response.QuestID, quest);
            SendPacketToClient(response);
        }

        [PacketHandler(Opcode.SMSG_QUERY_CREATURE_RESPONSE)]
        void HandleQueryCreatureResponse(WorldPacket packet)
        {
            QueryCreatureResponse response = new QueryCreatureResponse();
            var id = packet.ReadEntry();
            response.CreatureID = (uint)id.Key;
            if (id.Value) // entry is masked
            {
                response.Allow = false;
                SendPacketToClient(response);
                return;
            }

            response.Allow = true;
            response.Stats = new CreatureTemplate();
            CreatureTemplate creature = response.Stats;

            for (int i = 0; i < CreatureConst.MaxCreatureNames; i++)
                creature.Name[i] = packet.ReadCString();

            creature.Title = packet.ReadCString();

            creature.CursorName = packet.ReadCString();

            creature.Flags[0] = packet.ReadUInt32(); // Type Flags
            creature.Type = packet.ReadInt32();
            creature.Family = packet.ReadInt32();
            creature.Classification = packet.ReadInt32();
            for (int i = 0; i < CreatureConst.MaxCreatureKillCredit; ++i)
                creature.ProxyCreatureID[i] = packet.ReadUInt32();

            int displayIdCount = CreatureConst.MaxCreatureModelIds;
            for (int i = 0; i < displayIdCount; i++)
            {
                uint displayId = packet.ReadUInt32();
                if (displayId != 0)
                    creature.Display.CreatureDisplay.Add(new CreatureXDisplay(displayId, 1, 0));
            }
            creature.HpMulti = packet.ReadFloat();
            creature.EnergyMulti = packet.ReadFloat();
            creature.Leader = packet.ReadBool();

            int questItems = 6;
            for (uint i = 0; i < questItems; ++i)
            {
                uint itemId = packet.ReadUInt32();
                if (itemId != 0)
                    creature.QuestItems.Add(itemId);
            }

            packet.ReadUInt32(); // Movement ID

            // Placeholders
            creature.Flags[0] |= 134217728;
            creature.MovementInfoID = 1693;
            creature.Class = 1;

            GameData.StoreCreatureTemplate(response.CreatureID, creature);
            SendPacketToClient(response);
        }
        [PacketHandler(Opcode.SMSG_QUERY_GAME_OBJECT_RESPONSE)]
        void HandleQueryGameObjectResposne(WorldPacket packet)
        {
            QueryGameObjectResponse response = new QueryGameObjectResponse();
            var id = packet.ReadEntry();
            response.GameObjectID = (uint)id.Key;
            response.Guid = WowGuid128.Empty;
            if (id.Value) // entry is masked
            {
                response.Allow = false;
                SendPacketToClient(response);
                return;
            }

            response.Allow = true;
            response.Stats = new GameObjectStats();
            GameObjectStats gameObject = response.Stats;

            gameObject.Type = packet.ReadUInt32();
            gameObject.DisplayID = packet.ReadUInt32();

            const int MaxGameObjectNames = 4;
            for (int i = 0; i < MaxGameObjectNames; i++)
                gameObject.Name[i] = packet.ReadCString();

            gameObject.IconName = packet.ReadCString();
            gameObject.CastBarCaption = packet.ReadCString();
            gameObject.UnkString = packet.ReadCString();

            const int LegacyMaxGameObjectData = 24;
            for (int i = 0; i < LegacyMaxGameObjectData; i++)
                gameObject.Data[i] = packet.ReadInt32();

            gameObject.Size = packet.ReadFloat();
            uint count = (uint)(6);
            for (uint i = 0; i < count; i++)
            {
                uint itemId = packet.ReadUInt32();
                if (itemId != 0)
                    gameObject.QuestItems.Add(itemId);
            }

            SendPacketToClient(response);
        }
        // Opens a readable game object's page text (books, plaques, monuments).
        [PacketHandler(Opcode.SMSG_PAGE_TEXT)]
        void HandlePageText(WorldPacket packet)
        {
            PageTextPkt page = new PageTextPkt();
            page.GameObjectGUID = packet.ReadGuid().To128(GetSession().GameState);
            SendPacketToClient(page);
        }

        [PacketHandler(Opcode.SMSG_QUERY_PAGE_TEXT_RESPONSE)]
        void HandleQueryPageTextResponse(WorldPacket packet)
        {
            QueryPageTextResponse response = new QueryPageTextResponse();
            response.PageTextID = packet.ReadUInt32();
            response.Allow = true;
            PageTextInfo page = new PageTextInfo();
            page.Id = response.PageTextID;
            page.Text = packet.ReadCString();
            page.NextPageID = packet.ReadUInt32();
            response.Pages.Add(page);
            SendPacketToClient(response);
        }

        [PacketHandler(Opcode.SMSG_QUERY_NPC_TEXT_RESPONSE)]
        void HandleQueryNpcTextResponse(WorldPacket packet)
        {
            QueryNPCTextResponse response = new QueryNPCTextResponse();
            var id = packet.ReadEntry();
            response.TextID = (uint)id.Key;
            if (id.Value) // entry is masked
            {
                response.Allow = false;
                SendPacketToClient(response);
                return;
            }

            response.Allow = true;
            string cachedText = "";

            for (int i = 0; i < CreatureConst.MaxNpcTextOptions; i++)
            {
                response.Probabilities[i] = packet.ReadFloat();
                string maleText = packet.ReadCString().TrimEnd().Replace("\0", "");
                string femaleText = packet.ReadCString().TrimEnd().Replace("\0", "");
                uint language = packet.ReadUInt32();

                ushort[] emoteDelays = new ushort[CreatureConst.MaxGossipTextEmotes];
                ushort[] emotes = new ushort[CreatureConst.MaxGossipTextEmotes];
                for (int j = 0; j < CreatureConst.MaxGossipTextEmotes; j++)
                {
                    emoteDelays[j] = (ushort)packet.ReadUInt32();
                    emotes[j] = (ushort)packet.ReadUInt32();
                }

                // Cache the first non-empty text for QuestGiverQuestListMessage greeting
                if (String.IsNullOrEmpty(cachedText))
                {
                    if (!String.IsNullOrEmpty(maleText))
                        cachedText = maleText;
                    else if (!String.IsNullOrEmpty(femaleText))
                        cachedText = femaleText;
                }

                const string placeholderGossip = "Greetings $N";

                if (String.IsNullOrEmpty(maleText) && String.IsNullOrEmpty(femaleText) ||
                    maleText.Equals(placeholderGossip) && femaleText.Equals(placeholderGossip) && i != 0)
                    response.BroadcastTextID[i] = 0;
                else
                    response.BroadcastTextID[i] = GameData.GetBroadcastTextId(maleText, femaleText, language, emoteDelays, emotes);
            }

            if (!String.IsNullOrEmpty(cachedText))
                GameData.StoreNpcText(response.TextID, cachedText);

            var pendingGossip = GetSession().GameState.PendingGossip;
            if (pendingGossip != null && pendingGossip.TextID == response.TextID)
            {
                // Send the QuestGiverQuestListMessage now that we have the text
                QuestGiverQuestListMessage questList = new QuestGiverQuestListMessage();
                questList.QuestGiverGUID = pendingGossip.GossipGUID;
                questList.GreetEmoteDelay = 0;
                questList.GreetEmoteType = 0;
                questList.QuestOptions = pendingGossip.QuestOptions;
                questList.Greeting = cachedText;
                SendPacketToClient(questList);

                GetSession().GameState.PendingGossip = null;
            }
            else
            {
                SendPacketToClient(response);
            }
        }

        [PacketHandler(Opcode.SMSG_ITEM_QUERY_SINGLE_RESPONSE)]
        void HandleItemQueryResponse(WorldPacket packet)
        {
            var entry = packet.ReadEntry();
            if (entry.Value)
            {
                if (GetSession().GameState.RequestedItemHotfixes.Contains((uint)entry.Key))
                {
                    DBReply reply = new();
                    reply.RecordID = (uint)entry.Key;
                    reply.TableHash = DB2Hash.Item;
                    reply.Status = HotfixStatus.Invalid;
                    reply.Timestamp = (uint)Time.UnixTime;
                    SendPacketToClient(reply);
                }
                if (GetSession().GameState.RequestedItemSparseHotfixes.Contains((uint)entry.Key))
                {
                    DBReply reply2 = new();
                    reply2.RecordID = (uint)entry.Key;
                    reply2.TableHash = DB2Hash.ItemSparse;
                    reply2.Status = HotfixStatus.Invalid;
                    reply2.Timestamp = (uint)Time.UnixTime;
                    SendPacketToClient(reply2);
                }
                return;
            }

            ItemTemplate item = new ItemTemplate();
            item.ReadFromLegacyPacket((uint)entry.Key, packet);

            SendItemUpdatesIfNeeded(item);
            GameData.StoreItemTemplate((uint)entry.Key, item);
        }

        void SendItemUpdatesIfNeeded(ItemTemplate item)
        {
            Server.Packets.HotFixMessage? reply;

            reply = GameData.GenerateItemUpdateIfNeeded(item);
            if (reply != null)
                SendPacketToClient(reply);

            reply = GameData.GenerateItemSparseUpdateIfNeeded(item);
            if (reply != null)
            {
                // TODO: When I send the ItemSpare entry with HotFixMessage it does not work

                SendPacketToClient(reply);

                Server.Packets.DBReply replyA = new();
                replyA.Status = HotfixStatus.Valid;
                replyA.Timestamp = (uint)Time.UnixTime;
                replyA.RecordID = reply.Hotfixes[0].RecordId;
                replyA.TableHash = reply.Hotfixes[0].TableHash;
                replyA.Data = reply.Hotfixes[0].HotfixContent;
                SendPacketToClient(replyA);
            }

            for (byte i = 0; i < ItemConst.MaxProtoSpells; i++)
            {
                reply = GameData.GenerateItemEffectUpdateIfNeeded(item, i);
                if (reply != null)
                    SendPacketToClient(reply);
            }

            if (!GameData.ItemCanHaveModel(item))
                return;

            reply = GameData.GenerateItemAppearanceUpdateIfNeeded(item);
            if (reply != null)
                SendPacketToClient(reply);

            reply = GameData.GenerateItemModifiedAppearanceUpdateIfNeeded(item);
            if (reply != null)
                SendPacketToClient(reply);
        }

        [PacketHandler(Opcode.SMSG_QUERY_PET_NAME_RESPONSE)]
        void HandleQueryPetNameResponse(WorldPacket packet)
        {
            uint petNumber = packet.ReadUInt32();
            WowGuid128 guid = GetSession().GameState.GetPetGuidByNumber(petNumber);
            if (guid == null)
            {
                Log.Print(LogType.Error, $"Pet name query response for unknown pet {petNumber}!");
                return;
            }

            QueryPetNameResponse response = new QueryPetNameResponse();
            response.UnitGUID = guid;
            response.Name = packet.ReadCString();
            if (response.Name.Length == 0)
            {
                response.Allow = false;
                packet.ReadBytes(7); // 0s
                return;
            }

            response.Allow = true;
            response.Timestamp = packet.ReadUInt32();
            var declined = packet.ReadBool();

            const int maxDeclinedNameCases = 5;

            if (declined)
            {
                for (var i = 0; i < maxDeclinedNameCases; i++)
                    response.DeclinedNames.name[i] = packet.ReadCString();
            }
            SendPacketToClient(response);
        }
        [PacketHandler(Opcode.SMSG_ITEM_NAME_QUERY_RESPONSE)]
        void HandleItemNameQueryResponse(WorldPacket packet)
        {
            uint entry = packet.ReadUInt32();
            string name = packet.ReadCString();
            packet.ReadUInt32(); // Inventory Type
            GameData.StoreItemName(entry, name);
        }
        [PacketHandler(Opcode.SMSG_WHO)]
        void HandleWhoResponse(WorldPacket packet)
        {
            WhoResponsePkt response = new WhoResponsePkt();
            response.RequestID = GetSession().GameState.LastWhoRequestId;
            var count = packet.ReadUInt32();
            packet.ReadUInt32(); // Online count
            for (var i = 0; i < count; ++i)
            {
                WhoEntry player = new();
                player.PlayerData.Name = packet.ReadCString();
                player.GuildName = packet.ReadCString();
                player.PlayerData.Level = (byte)packet.ReadUInt32();
                player.PlayerData.ClassID = (Class)packet.ReadUInt32();
                player.PlayerData.RaceID = (Race)packet.ReadUInt32();
                player.PlayerData.Sex = (Gender)packet.ReadUInt8();
                player.AreaID = packet.ReadInt32();

                player.PlayerData.GuidActual = GetSession().GameState.GetPlayerGuidByName(player.PlayerData.Name);
                if (player.PlayerData.GuidActual == null)
                    player.PlayerData.GuidActual = WowGuid128.CreateUnknownPlayerGuid();
                player.PlayerData.AccountID = GetSession().GetGameAccountGuidForPlayer(player.PlayerData.GuidActual);
                player.PlayerData.BnetAccountID = GetSession().GetBnetAccountGuidForPlayer(player.PlayerData.GuidActual);
                player.PlayerData.VirtualRealmAddress = GetSession().RealmId.GetAddress();

                if (!String.IsNullOrEmpty(player.GuildName))
                {
                    player.GuildGUID = GetSession().GetGuildGuid(player.GuildName);
                    player.GuildVirtualRealmAddress = player.PlayerData.VirtualRealmAddress;
                }
                response.Players.Add(player);
                Session.GameState.UpdatePlayerCache(player.PlayerData.GuidActual, new PlayerCache
                {
                    Name = player.PlayerData.Name,
                    RaceId = player.PlayerData.RaceID,
                    ClassId = player.PlayerData.ClassID,
                    SexId = player.PlayerData.Sex,
                    Level = player.PlayerData.Level,
                });
            }
            SendPacketToClient(response);
        }
    }
}

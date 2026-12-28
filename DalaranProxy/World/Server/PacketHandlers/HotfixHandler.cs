using Framework.Constants;
using Framework.Logging;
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
        [PacketHandler(Opcode.CMSG_DB_QUERY_BULK)]
        void HandleDbQueryBulk(DBQueryBulk query)
        {
            foreach (uint id in query.Queries)
            {
                DBReply reply = new();
                reply.RecordID = id;
                reply.TableHash = query.TableHash;
                reply.Status = HotfixStatus.Invalid;
                reply.Timestamp = (uint)Time.UnixTime;

                Log.PrintNet(LogType.Debug, LogNetDir.C2P, $"DB_QUERY_BULK requested ({query.TableHash}) #{id}");

                if (query.TableHash == DB2Hash.BroadcastText)
                {
                    BroadcastText bct = GameData.GetBroadcastText(id);
                    if (bct == null)
                    {
                        bct = new BroadcastText();
                        bct.Entry = id;
                        bct.MaleText = "Clear your cache heya!";
                        bct.FemaleText = "Clear your cache heya!";
                    }

                    reply.Status = HotfixStatus.Valid;
                    reply.Data.WriteCString(bct.MaleText);
                    reply.Data.WriteCString(bct.FemaleText);
                    reply.Data.WriteUInt32(bct.Entry);
                    reply.Data.WriteUInt32(bct.Language);
                    reply.Data.WriteUInt32(0); // ConditionId
                    reply.Data.WriteUInt16(0); // EmotesId
                    reply.Data.WriteUInt8(0); // Flags
                    reply.Data.WriteUInt32(0); // ChatBubbleDurationMs
                    reply.Data.WriteUInt32(0); // VoiceOverPriorityID
                    for (int i = 0; i < 2; ++i)
                        reply.Data.WriteUInt32(0); // SoundEntriesID
                    for (int i = 0; i < 3; ++i)
                        reply.Data.WriteUInt16(bct.Emotes[i]);
                    for (int i = 0; i < 3; ++i)
                        reply.Data.WriteUInt16(bct.EmoteDelays[i]);
                }
                else if (query.TableHash == DB2Hash.Item)
                {
                    ItemTemplate item = GameData.GetItemTemplate(id);
                    if (item != null)
                    {
                        reply.Status = HotfixStatus.Valid;
                        GameData.WriteItemHotfix(item, reply.Data);
                    }
                    else if (!GetSession().GameState.RequestedItemHotfixes.Contains(id) &&
                              GetSession().WorldClient != null && GetSession().WorldClient.IsConnected())
                    {
                        GetSession().GameState.RequestedItemHotfixes.Add(id);
                        WorldPacket packet2 = new WorldPacket(Opcode.CMSG_ITEM_QUERY_SINGLE);
                        packet2.WriteUInt32(id);
                        SendPacketToServer(packet2);
                        continue;
                    }
                }
                else if (query.TableHash == DB2Hash.ItemSparse)
                {
                    ItemTemplate item = GameData.GetItemTemplate(id);
                    if (item != null)
                    {
                        reply.Status = HotfixStatus.Valid;
                        GameData.WriteItemSparseHotfix(item, reply.Data);
                    }
                    else if (!GetSession().GameState.RequestedItemSparseHotfixes.Contains(id) &&
                              GetSession().WorldClient != null && GetSession().WorldClient.IsConnected())
                    {
                        GetSession().GameState.RequestedItemSparseHotfixes.Add(id);
                        WorldPacket packet2 = new WorldPacket(Opcode.CMSG_ITEM_QUERY_SINGLE);
                        packet2.WriteUInt32(id);
                        SendPacketToServer(packet2);
                        continue;
                    }
                }

                SendPacket(reply);
            }
        }

        [PacketHandler(Opcode.CMSG_HOTFIX_REQUEST)]
        void HandleHotfixRequest(HotfixRequest request)
        {
            HotfixConnect connect = new HotfixConnect();
            foreach (uint id in request.Hotfixes)
            {
                HotfixRecord record;
                if (GameData.Hotfixes.TryGetValue(id, out record))
                {
                    Log.Print(LogType.Debug, $"Hotfix record {record.RecordId} from {record.TableHash}.");
                    connect.Hotfixes.Add(record);
                }
            }
            SendPacket(connect);
        }
    }
}

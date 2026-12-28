using Framework;
using DalaranProxy.Enums;
using DalaranProxy.World.Enums;
using DalaranProxy.World.Objects;
using DalaranProxy.World.Server.Packets;
using System;

namespace DalaranProxy.World.Client
{
    public partial class WorldClient
    {
        // Handlers for SMSG opcodes coming from the legacy world server
        [PacketHandler(Opcode.SMSG_TAXI_NODE_STATUS)]
        void HandleTaxiNodeStatus(WorldPacket packet)
        {
            TaxiNodeStatusPkt taxi = new();
            taxi.FlightMaster = packet.ReadGuid().To128(GetSession().GameState);
            bool learned = packet.ReadBool();
            taxi.Status = learned ? TaxiNodeStatus.Learned : TaxiNodeStatus.Unlearned;
            SendPacketToClient(taxi);
        }
        [PacketHandler(Opcode.SMSG_SHOW_TAXI_NODES)]
        void HandleShowTaxiNodes(WorldPacket packet)
        {
            uint playerFlags = GetSession().GameState.GetLegacyFieldValueUInt32(GetSession().GameState.CurrentPlayerGuid, PlayerField.PLAYER_FLAGS);
            if (playerFlags.HasAnyFlag(PlayerFlags.GM))
            {
                ChatPkt chat = new ChatPkt(GetSession(), ChatMessageTypeModern.System, "Disable GM mode before talking to taxi master or your game will freeze.");
                SendPacketToClient(chat);
                return;
            }

            ShowTaxiNodes taxi = new();
            bool hasWindowInfo = packet.ReadUInt32() != 0;  // Legacy format uses uint32
            if (hasWindowInfo)
            {
                taxi.WindowInfo = new();
                taxi.WindowInfo.UnitGUID = packet.ReadGuid().To128(GetSession().GameState);
                taxi.WindowInfo.CurrentNode = GetSession().GameState.CurrentTaxiNode = packet.ReadUInt32();
            }

            // 3.3.5a sends 7 x uint64 taxi masks - read them directly as uint64
            while (packet.CanRead())
            {
                ulong mask = packet.ReadUInt64();
                taxi.CanLandNodes.Add(mask);
                taxi.CanUseNodes.Add(mask);
            }

            GetSession().GameState.UsableTaxiNodes = taxi.CanUseNodes;
            SendPacketToClient(taxi);
        }
        [PacketHandler(Opcode.SMSG_NEW_TAXI_PATH)]
        void HandleNewTaxiPath(WorldPacket packet)
        {
            NewTaxiPath taxi = new();
            SendPacketToClient(taxi);
        }
        [PacketHandler(Opcode.SMSG_ACTIVATE_TAXI_REPLY)]
        void HandleActivateTaxiReply(WorldPacket packet)
        {
            ActivateTaxiReply reply = (ActivateTaxiReply)packet.ReadUInt32();
            // Ok status needs to be sent after the monster move packet.
                ActivateTaxiReplyPkt taxi = new();
                taxi.Reply = reply;
                SendPacketToClient(taxi);
                GetSession().GameState.IsWaitingForTaxiStart = false;
            // }
        }
    }
}

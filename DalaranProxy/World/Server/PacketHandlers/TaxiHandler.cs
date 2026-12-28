using Framework.Constants;
using DalaranProxy.Enums;
using DalaranProxy.World;
using DalaranProxy.World.Enums;
using DalaranProxy.World.Objects;
using DalaranProxy.World.Server.Packets;
using System;
using System.Collections.Generic;
using Framework.Logging;

namespace DalaranProxy.World.Server
{
    public partial class WorldSocket
    {
        // Handlers for CMSG opcodes coming from the modern client
        [PacketHandler(Opcode.CMSG_TAXI_NODE_STATUS_QUERY)]
        [PacketHandler(Opcode.CMSG_TAXI_QUERY_AVAILABLE_NODES)]
        void HandleTaxiNodesQuery(InteractWithNPC interact)
        {
            WorldPacket packet = new WorldPacket(interact.GetUniversalOpcode());
            packet.WriteGuid(interact.CreatureGUID.To64(GetSession().GameState));
            SendPacketToServer(packet);
        }

        [PacketHandler(Opcode.CMSG_ENABLE_TAXI_NODE)]
        void HandleEnableTaxiNode(InteractWithNPC interact)
        {
            WorldPacket packet = new WorldPacket(Opcode.CMSG_TALK_TO_GOSSIP);
            packet.WriteGuid(interact.CreatureGUID.To64(GetSession().GameState));
            SendPacketToServer(packet);
        }

        [PacketHandler(Opcode.CMSG_ACTIVATE_TAXI)]
        void HandleActivateTaxi(ActivateTaxi taxi)
        {
            // direct path exist
            if (TaxiPathExist(GetSession().GameState.CurrentTaxiNode, taxi.Node))
            {
                WorldPacket packet = new WorldPacket(Opcode.CMSG_ACTIVATE_TAXI);
                packet.WriteGuid(taxi.FlightMaster.To64(GetSession().GameState));
                packet.WriteUInt32(GetSession().GameState.CurrentTaxiNode);
                packet.WriteUInt32(taxi.Node);
                SendPacketToServer(packet);
            }
            else // find shortest path
            {
                HashSet<uint> path = GetTaxiPath(GetSession().GameState.CurrentTaxiNode, taxi.Node, GetSession().GameState.UsableTaxiNodes);
                Log.Print(LogType.Debug, $"GetTaxiPath from {GetSession().GameState.CurrentTaxiNode} to {taxi.Node}, path count: {path.Count}, nodes: {string.Join(",", path)}");
                if (path.Count <= 1) // no nodes found
                    return;

                WorldPacket packet = new WorldPacket(Opcode.CMSG_ACTIVATE_TAXI_EXPRESS);
                packet.WriteGuid(taxi.FlightMaster.To64(GetSession().GameState));
                packet.WriteUInt32((uint)path.Count); // node count
                foreach (uint itr in path)
                    packet.WriteUInt32(itr);
                SendPacketToServer(packet);
            }
            GetSession().GameState.IsWaitingForTaxiStart = true;
        }
        bool TaxiPathExist(uint from, uint to)
        {
            foreach (var itr in GameData.TaxiPaths)
            {
                if (itr.Value.From == from && itr.Value.To == to ||
                    itr.Value.From == to && itr.Value.To == from)
                    return true;
            }
            return false;
        }
        bool IsTaxiNodeKnown(uint node, List<ulong> usableNodes)
        {
            int field = (int)((node - 1) / 64);
            ulong submask = 1UL << (int)((node - 1) % 64);
            if (field >= usableNodes.Count)
                return false;
            return (usableNodes[field] & submask) == submask;
        }
        // Shortest known route including both ends, or only 'from' if there is none.
        HashSet<uint> GetTaxiPath(uint from, uint to, List<ulong> usableNodes)
        {
            var graph = GameData.TaxiNodesGraph;
            var distances = new Dictionary<uint, int> { [from] = 0 };
            var previous = new Dictionary<uint, uint>();
            var visited = new HashSet<uint>();
            var queue = new PriorityQueue<uint, int>();
            queue.Enqueue(from, 0);

            while (queue.TryDequeue(out var node, out var distance) && node != to)
            {
                if (!visited.Add(node) || !IsTaxiNodeKnown(node, usableNodes))
                    continue;

                for (uint next = 0; next < graph.GetLength(1); next++)
                {
                    var length = graph[node, next];
                    if (length == 0 || !IsTaxiNodeKnown(next, usableNodes))
                        continue;

                    var total = distance + length;
                    if (distances.TryGetValue(next, out var best) && best <= total)
                        continue;

                    distances[next] = total;
                    previous[next] = node;
                    queue.Enqueue(next, total);
                }
            }

            var route = new List<uint>();
            for (var node = to; previous.TryGetValue(node, out var before); node = before)
                route.Add(node);
            route.Add(from);
            route.Reverse();
            return new HashSet<uint>(route);
        }
    }
}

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
        [PacketHandler(Opcode.SMSG_INITIALIZE_FACTIONS)]
        void HandleInitializeFactions(WorldPacket packet)
        {
            if (!GetSession().GameState.IsFirstEnterWorld)
                return;

            InitializeFactions factions = new InitializeFactions();
            uint count = packet.ReadUInt32();
            for (uint i = 0; i < count; i ++)
            {
                factions.FactionFlags[i] = (ReputationFlags)packet.ReadUInt8();
                factions.FactionStandings[i] = packet.ReadInt32();
            }
            SendPacketToClient(factions);
        }

        [PacketHandler(Opcode.SMSG_SET_FACTION_STANDING)]
        void HandleSetFactionStanding(WorldPacket packet)
        {
            SetFactionStanding standing = new();
            packet.ReadFloat(); // Reputation loss

            standing.ShowVisual = packet.ReadBool();

            var count = packet.ReadInt32();
            for (var i = 0; i < count; i++)
            {
                FactionStandingData faction = new();
                faction.Index = packet.ReadInt32();
                faction.Standing = packet.ReadInt32();
                standing.Factions.Add(faction);
            }
            SendPacketToClient(standing);
        }

        [PacketHandler(Opcode.SMSG_SET_FORCED_REACTIONS)]
        void HandleSetForcedReaction(WorldPacket packet)
        {
            SetForcedReactions reactions = new();
            var count = packet.ReadInt32();
            for (var i = 0; i < count; i++)
            {
                ForcedReaction reaction = new();
                reaction.Faction = packet.ReadInt32();
                reaction.Reaction = packet.ReadInt32();
                reactions.Reactions.Add(reaction);
            }
            SendPacketToClient(reactions);
        }

        [PacketHandler(Opcode.SMSG_SET_FACTION_VISIBLE)]
        void HandleSetFactionVisible(WorldPacket packet)
        {
            SetFactionVisible faction = new(true);
            faction.FactionIndex = packet.ReadUInt32();
            SendPacketToClient(faction);
        }
    }
}

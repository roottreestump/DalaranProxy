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
        [PacketHandler(Opcode.SMSG_INIT_WORLD_STATES)]
        void HandleInitWorldStates(WorldPacket packet)
        {
            InitWorldStates states = new InitWorldStates();
            states.MapID = packet.ReadUInt32();
            GetSession().GameState.CurrentMapId = states.MapID;
            states.ZoneID = packet.ReadUInt32();
            states.AreaID = packet.ReadUInt32();

            GetSession().GameState.HasWsgAllyFlagCarrier = false;
            GetSession().GameState.HasWsgHordeFlagCarrier = false;

            const int WsgFlagStateOnPlayer = 2;
            ushort count = packet.ReadUInt16();
            for (ushort i = 0; i < count; i++)
            {
                uint variable = packet.ReadUInt32();
                int value = packet.ReadInt32();
                if (variable != 0 || value != 0)
                    states.AddState(variable, value);

                if (variable == (uint)WorldStates.WsgFlagStateAlliance)
                    GetSession().GameState.HasWsgAllyFlagCarrier = value == WsgFlagStateOnPlayer;
                else if (variable == (uint)WorldStates.WsgFlagStateHorde)
                    GetSession().GameState.HasWsgHordeFlagCarrier = value == WsgFlagStateOnPlayer;
            }
            states.AddClassicStates();
            SendPacketToClient(states);
            SendPacketToClient(new AllAccountCriteria());

            if (GetSession().GameState.HasWsgHordeFlagCarrier || GetSession().GameState.HasWsgAllyFlagCarrier)
            {
                WorldPacket packet2 = new WorldPacket(Opcode.MSG_BATTLEGROUND_PLAYER_POSITIONS);
                SendPacket(packet2);
            }

            if (GetSession().GameState.CurrentZoneId != states.ZoneID)
            {
                string oldZoneName = GameData.GetAreaName(GetSession().GameState.CurrentZoneId);
                string newZoneName = GameData.GetAreaName(states.ZoneID);
                GetSession().GameState.CurrentZoneId = states.ZoneID;
                if (!String.IsNullOrEmpty(oldZoneName) && !String.IsNullOrEmpty(newZoneName))
                {
                    foreach (var channel in GameData.GetChatChannelsWithFlags(ChannelFlags.AutoJoin | ChannelFlags.ZoneBased))
                    {
                        SendChatLeaveChannel(1, channel.Name + " - " + oldZoneName);
                        SendChatJoinChannel(1, channel.Name + " - " + newZoneName, "");
                    }
                }
            }
        }

        [PacketHandler(Opcode.SMSG_UPDATE_WORLD_STATE)]
        void HandleUpdateWorldState(WorldPacket packet)
        {
            UpdateWorldState update = new UpdateWorldState();
            update.VariableID = packet.ReadUInt32();
            update.Value = packet.ReadInt32();
            SendPacketToClient(update);

            const int WsgFlagStateOnPlayer = 2;

            if (update.VariableID == (uint)WorldStates.WsgFlagStateAlliance)
            {
                WorldPacket packet2 = new WorldPacket(Opcode.MSG_BATTLEGROUND_PLAYER_POSITIONS);
                SendPacket(packet2);
                GetSession().GameState.HasWsgAllyFlagCarrier = update.Value == WsgFlagStateOnPlayer;
            }    
            else if (update.VariableID == (uint)WorldStates.WsgFlagStateHorde)
            {
                WorldPacket packet2 = new WorldPacket(Opcode.MSG_BATTLEGROUND_PLAYER_POSITIONS);
                SendPacket(packet2);
                GetSession().GameState.HasWsgHordeFlagCarrier = update.Value == WsgFlagStateOnPlayer;
            }
        }
    }
}

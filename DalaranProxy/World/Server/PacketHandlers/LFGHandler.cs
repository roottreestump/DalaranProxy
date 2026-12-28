using DalaranProxy.World.Enums;
using DalaranProxy.World.Server.Packets;
using System.Collections.Generic;

namespace DalaranProxy.World.Server
{
    public partial class WorldSocket
    {
        [PacketHandler(Opcode.CMSG_DF_GET_SYSTEM_INFO)]
        void HandleDFGetSystemInfo(DFGetSystemInfo packet)
        {
            WorldPacket legacyPacket = new WorldPacket(Opcode.CMSG_LFG_PLAYER_LOCK_INFO_REQUEST);
            SendPacketToServer(legacyPacket);
        }

        [PacketHandler(Opcode.CMSG_DF_GET_JOIN_STATUS)]
        void HandleDFGetJoinStatus(DFGetJoinStatus packet)
        {
            WorldPacket legacyPacket = new WorldPacket(Opcode.CMSG_DF_GET_JOIN_STATUS);
            SendPacketToServer(legacyPacket);
        }

        // Premade group finder; 3.3.5 has none.
        [PacketHandler(Opcode.CMSG_LFG_LIST_GET_STATUS)]
        void HandleLfgListGetStatus(EmptyClientPacket packet)
        {
        }

        [PacketHandler(Opcode.CMSG_DF_JOIN)]
        void HandleDFJoin(DFJoin packet)
        {
            WorldPacket legacyPacket = new WorldPacket(Opcode.CMSG_LFG_JOIN);
            legacyPacket.WriteUInt32((uint)packet.Roles);
            legacyPacket.WriteUInt8(0); // NoPartialClear
            legacyPacket.WriteUInt8(0); // Achievements
            legacyPacket.WriteUInt8((byte)packet.Slots.Count);

            const int LfgSlotDungeonIdMask = 0xFFFFFF;   // low 24 bits of a slot are the dungeon id
            foreach (var slot in packet.Slots)
            {
                var dungeonId = slot & LfgSlotDungeonIdMask;
                legacyPacket.WriteUInt32((uint)dungeonId);
            }

            GetSession().GameState.LastLfgSlots = packet.Slots;
            GetSession().GameState.LastLfgRoles = packet.Roles;
            GetSession().GameState.LfgDungeonMapId = 0;          // reset; recaptured on dungeon entry (NEW_WORLD)
            GetSession().GameState.LfgDungeonEntry = 0;          // reset; recaptured from SMSG_GROUP_LIST

            // "needs" bytes: AC says the count is hardcoded to 3
            const int LfgNeedsCount = 3;
            for(int i = 0; i < LfgNeedsCount; i++)
                legacyPacket.WriteUInt8(0);

            legacyPacket.WriteCString(""); // Comment

            SendPacketToServer(legacyPacket);
        }

        [PacketHandler(Opcode.CMSG_DF_LEAVE)]
        void HandleDFLeave(DFLeave packet)
        {
            WorldPacket legacyPacket = new WorldPacket(Opcode.CMSG_LFG_LEAVE);
            SendPacketToServer(legacyPacket);
        }

        [PacketHandler(Opcode.CMSG_DF_PROPOSAL_RESPONSE)]
        void HandleDFProposalResponse(DFProposalResponse packet)
        {
            WorldPacket legacyPacket = new WorldPacket(Opcode.CMSG_LFG_PROPOSAL_RESULT);
            legacyPacket.WriteUInt32((uint) packet.ProposalID);
            legacyPacket.WriteUInt8((byte) (packet.Accepted ? 1 : 0));
            SendPacketToServer(legacyPacket);
        }

        [PacketHandler(Opcode.CMSG_DF_SET_ROLES)]
        void HandleDFSetRoles(DFSetRoles packet)
        {
            WorldPacket legacyPacket = new WorldPacket(Opcode.CMSG_LFG_SET_ROLES);
            legacyPacket.WriteUInt8((byte)packet.RolesDesired);
            SendPacketToServer(legacyPacket);
        }

        [PacketHandler(Opcode.CMSG_DF_TELEPORT)]
        void HandleDFTeleport(DFTeleport packet)
        {
            WorldPacket legacyPacket = new WorldPacket(Opcode.CMSG_LFG_TELEPORT);
            legacyPacket.WriteUInt8(packet.TeleportOut ? (byte)1 : (byte)0);
            SendPacketToServer(legacyPacket);
        }

        [PacketHandler(Opcode.CMSG_DF_BOOT_PLAYER_VOTE)]
        void HandleDFBootPlayerVote(DFBootPlayerVote packet)
        {
            WorldPacket legacyPacket = new WorldPacket(Opcode.CMSG_LFG_SET_BOOT_VOTE);
            legacyPacket.WriteUInt8(packet.Vote ? (byte)1 : (byte)0);
            SendPacketToServer(legacyPacket);
        }
    }
}

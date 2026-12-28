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
        [PacketHandler(Opcode.CMSG_GAME_OBJ_USE)]
        void HandleGameObjUse(GameObjUse use)
        {
            WorldPacket packet = new WorldPacket(Opcode.CMSG_GAME_OBJ_USE);
            packet.WriteGuid(use.Guid.To64(GetSession().GameState));
            SendPacketToServer(packet);
        }

        [PacketHandler(Opcode.CMSG_GAME_OBJ_REPORT_USE)]
        void HandleGameObjReportUse(GameObjReportUse use)
        {
            // If we already handled this via CMSG_CAST_SPELL conversion, skip forwarding
            // DON'T clear PendingGameObjectCast - HandleSpellStart needs it!
            if (GetSession().GameState.PendingGameObjectCast != null &&
                GetSession().GameState.PendingGameObjectCast.TargetGUID.Low == use.Guid.Low)
            {
                return;
            }

            GetSession().GameState.CurrentInteractedWithGO = use.Guid;
            WorldPacket legacyPacket = new WorldPacket(Opcode.CMSG_GAME_OBJ_REPORT_USE);
            legacyPacket.WriteGuid(use.Guid.To64(GetSession().GameState));
            SendPacketToServer(legacyPacket);
        }
    }
}

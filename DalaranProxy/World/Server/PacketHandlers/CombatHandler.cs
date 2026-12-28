using Framework.Constants;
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
        [PacketHandler(Opcode.CMSG_ATTACK_SWING)]
        void HandleAttackSwing(AttackSwing attack)
        {
            WorldPacket packet = new WorldPacket(Opcode.CMSG_ATTACK_SWING);
            packet.WriteGuid(attack.Victim.To64(GetSession().GameState));
            SendPacketToServer(packet);
        }
        [PacketHandler(Opcode.CMSG_ATTACK_STOP)]
        void HandleAttackSwing(AttackStop attack)
        {
            WorldPacket packet = new WorldPacket(Opcode.CMSG_ATTACK_STOP);
            SendPacketToServer(packet);
        }
        [PacketHandler(Opcode.CMSG_SET_SHEATHED)]
        void HandleSetSheathed(SetSheathed sheath)
        {
            WorldPacket packet = new WorldPacket(Opcode.CMSG_SET_SHEATHED);
            packet.WriteInt32(sheath.SheathState);
            SendPacketToServer(packet);
        }
    }
}

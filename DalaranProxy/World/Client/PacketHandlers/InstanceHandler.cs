using DalaranProxy.Enums;
using DalaranProxy.World.Enums;
using DalaranProxy.World.Objects;
using DalaranProxy.World.Server.Packets;
using System;
using System.Collections.Generic;

namespace DalaranProxy.World.Client
{
    public partial class WorldClient
    {
        // Handlers for SMSG opcodes coming from the legacy world server
        [PacketHandler(Opcode.SMSG_UPDATE_INSTANCE_OWNERSHIP)]
        void HandleUpdateInstanceOwnership(WorldPacket packet)
        {
            UpdateInstanceOwnership instance = new UpdateInstanceOwnership();
            instance.IOwnInstance = packet.ReadUInt32();
            SendPacketToClient(instance);
        }

        [PacketHandler(Opcode.SMSG_INSTANCE_RESET)]
        void HandleInstanceReset(WorldPacket packet)
        {
            InstanceReset reset = new InstanceReset();
            reset.MapID = packet.ReadUInt32();
            SendPacketToClient(reset);
        }

        [PacketHandler(Opcode.SMSG_INSTANCE_RESET_FAILED)]
        void HandleInstanceResetFailed(WorldPacket packet)
        {
            InstanceResetFailed reset = new InstanceResetFailed();
            reset.ResetFailedReason = (ResetFailedReason)packet.ReadUInt32();
            reset.MapID = packet.ReadUInt32();
            SendPacketToClient(reset);
        }

        [PacketHandler(Opcode.SMSG_RESET_FAILED_NOTIFY)]
        void HandleResetFailedNotify(WorldPacket packet)
        {
            ResetFailedNotify reset = new ResetFailedNotify();
            packet.ReadUInt32(); // Map ID
            SendPacketToClient(reset);
        }

        [PacketHandler(Opcode.SMSG_RAID_INSTANCE_INFO)]
        void HandleRaidInstanceInfo(WorldPacket packet)
        {
            RaidInstanceInfo infos = new RaidInstanceInfo();
            int count = packet.ReadInt32();
            for (var i = 0; i < count; ++i)
            {
                InstanceLock instance = new InstanceLock();
                instance.MapID = packet.ReadUInt32();

                instance.DifficultyID = (DifficultyModern)packet.ReadUInt32();
                instance.InstanceID = packet.ReadUInt64();
                instance.Locked = packet.ReadBool();
                instance.Extended = packet.ReadBool();
                instance.TimeRemaining = packet.ReadInt32();
                infos.LockList.Add(instance);
            }
            SendPacketToClient(infos);
        }

        [PacketHandler(Opcode.SMSG_INSTANCE_SAVE_CREATED)]
        void HandleInstanceSaveCreated(WorldPacket packet)
        {
            InstanceSaveCreated save = new InstanceSaveCreated();
            save.Gm = packet.ReadUInt32() != 0;
            SendPacketToClient(save);
        }

        [PacketHandler(Opcode.SMSG_RAID_GROUP_ONLY)]
        void HandleRaidGroupOnly(WorldPacket packet)
        {
            RaidGroupOnly save = new RaidGroupOnly();
            save.Delay = packet.ReadInt32();
            save.Reason = (RaidGroupReason)packet.ReadUInt32();
            SendPacketToClient(save);
        }

        [PacketHandler(Opcode.SMSG_RAID_INSTANCE_MESSAGE)]
        void HandleRaidInstanceMessage(WorldPacket packet)
        {
            RaidInstanceMessage instance = new RaidInstanceMessage();
            instance.Type = (InstanceResetWarningType)packet.ReadUInt32();
            instance.MapID = packet.ReadUInt32();

            instance.DifficultyID = (DifficultyModern)packet.ReadUInt32();

            packet.ReadUInt32(); // time

            if (instance.Type == InstanceResetWarningType.Welcome)
            {
                instance.Locked = packet.ReadBool();
                instance.Extended = packet.ReadBool();
            }

            SendPacketToClient(instance);
        }
    }
}

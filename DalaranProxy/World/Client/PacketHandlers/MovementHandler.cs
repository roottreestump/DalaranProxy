using Framework.GameMath;
using Framework.Logging;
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
        [PacketHandler(Opcode.MSG_MOVE_START_FORWARD)]
        [PacketHandler(Opcode.MSG_MOVE_START_BACKWARD)]
        [PacketHandler(Opcode.MSG_MOVE_STOP)]
        [PacketHandler(Opcode.MSG_MOVE_START_STRAFE_LEFT)]
        [PacketHandler(Opcode.MSG_MOVE_START_STRAFE_RIGHT)]
        [PacketHandler(Opcode.MSG_MOVE_STOP_STRAFE)]
        [PacketHandler(Opcode.MSG_MOVE_START_ASCEND)]
        [PacketHandler(Opcode.MSG_MOVE_START_DESCEND)]
        [PacketHandler(Opcode.MSG_MOVE_STOP_ASCEND)]
        [PacketHandler(Opcode.MSG_MOVE_JUMP)]
        [PacketHandler(Opcode.MSG_MOVE_START_TURN_LEFT)]
        [PacketHandler(Opcode.MSG_MOVE_START_TURN_RIGHT)]
        [PacketHandler(Opcode.MSG_MOVE_STOP_TURN)]
        [PacketHandler(Opcode.MSG_MOVE_START_PITCH_UP)]
        [PacketHandler(Opcode.MSG_MOVE_START_PITCH_DOWN)]
        [PacketHandler(Opcode.MSG_MOVE_STOP_PITCH)]
        [PacketHandler(Opcode.MSG_MOVE_SET_RUN_MODE)]
        [PacketHandler(Opcode.MSG_MOVE_SET_WALK_MODE)]
        [PacketHandler(Opcode.MSG_MOVE_TELEPORT)]
        [PacketHandler(Opcode.MSG_MOVE_SET_FACING)]
        [PacketHandler(Opcode.MSG_MOVE_SET_PITCH)]
        [PacketHandler(Opcode.MSG_MOVE_TOGGLE_COLLISION_CHEAT)]
        [PacketHandler(Opcode.MSG_MOVE_GRAVITY_CHNG)]
        [PacketHandler(Opcode.MSG_MOVE_ROOT)]
        [PacketHandler(Opcode.MSG_MOVE_UNROOT)]
        [PacketHandler(Opcode.MSG_MOVE_START_SWIM)]
        [PacketHandler(Opcode.MSG_MOVE_STOP_SWIM)]
        [PacketHandler(Opcode.MSG_MOVE_START_SWIM_CHEAT)]
        [PacketHandler(Opcode.MSG_MOVE_STOP_SWIM_CHEAT)]
        [PacketHandler(Opcode.MSG_MOVE_HEARTBEAT)]
        [PacketHandler(Opcode.MSG_MOVE_FALL_LAND)]
        [PacketHandler(Opcode.MSG_MOVE_UPDATE_CAN_FLY)]
        [PacketHandler(Opcode.MSG_MOVE_UPDATE_CAN_TRANSITION_BETWEEN_SWIM_AND_FLY)]
        [PacketHandler(Opcode.MSG_MOVE_HOVER)]
        [PacketHandler(Opcode.MSG_MOVE_FEATHER_FALL)]
        [PacketHandler(Opcode.MSG_MOVE_WATER_WALK)]
        void HandleMovementMessages(WorldPacket packet)
        {
            MoveUpdate moveUpdate = new MoveUpdate();
            moveUpdate.MoverGUID = packet.ReadPackedGuid().To128(GetSession().GameState);
            moveUpdate.MoveInfo = new();
            moveUpdate.MoveInfo.ReadMovementInfoLegacy(packet, GetSession().GameState);
            moveUpdate.MoveInfo.Flags = (uint)(((MovementFlagWotLK)moveUpdate.MoveInfo.Flags).CastFlags<MovementFlagModern>());
            moveUpdate.MoveInfo.ValidateMovementInfo();
            SendPacketToClient(moveUpdate);
        }

        [PacketHandler(Opcode.MSG_MOVE_KNOCK_BACK)]
        void HandleMoveKnockBack(WorldPacket packet)
        {
            MoveUpdateKnockBack knockback = new MoveUpdateKnockBack();
            knockback.MoverGUID = packet.ReadPackedGuid().To128(GetSession().GameState);
            knockback.MoveInfo = new();
            knockback.MoveInfo.ReadMovementInfoLegacy(packet, GetSession().GameState);
            knockback.MoveInfo.Flags = (uint)(((MovementFlagWotLK)knockback.MoveInfo.Flags).CastFlags<MovementFlagModern>());
            knockback.MoveInfo.JumpSinAngle = packet.ReadFloat();
            knockback.MoveInfo.JumpCosAngle = packet.ReadFloat();
            knockback.MoveInfo.JumpHorizontalSpeed = packet.ReadFloat();
            knockback.MoveInfo.JumpVerticalSpeed = packet.ReadFloat();
            knockback.MoveInfo.ValidateMovementInfo();
            SendPacketToClient(knockback);
        }

        [PacketHandler(Opcode.SMSG_MOVE_KNOCK_BACK)]
        void HandleMoveForceKnockBack(WorldPacket packet)
        {
            MoveKnockBack knockback = new MoveKnockBack();
            knockback.MoverGUID = packet.ReadPackedGuid().To128(GetSession().GameState);
            knockback.MoveCounter = packet.ReadUInt32();
            knockback.Direction = packet.ReadVector2();
            knockback.HorizontalSpeed = packet.ReadFloat();
            knockback.VerticalSpeed = packet.ReadFloat();
            SendPacketToClient(knockback);
        }

        [PacketHandler(Opcode.SMSG_CONTROL_UPDATE)]
        void HandleControlUpdate(WorldPacket packet)
        {
            ControlUpdate control = new ControlUpdate();
            control.Guid = packet.ReadPackedGuid().To128(GetSession().GameState);
            control.HasControl = packet.ReadBool();
            SendPacketToClient(control);


            // Modern client needs SMSG_MOVE_SET_ACTIVE_MOVER to switch active mover
            MoveSetActiveMover activeMover = new MoveSetActiveMover();
            if (control.HasControl)
            {
                // Gaining control of unit (vehicle) - set it as active mover
                activeMover.MoverGUID = control.Guid;
            }
            else
            {
                // Losing control - restore player as active mover
                activeMover.MoverGUID = GetSession().GameState.CurrentPlayerGuid;
            }
            SendPacketToClient(activeMover);
        }

        [PacketHandler(Opcode.MSG_MOVE_TELEPORT_ACK)]
        void HandleMoveTeleportAck(WorldPacket packet)
        {
            WowGuid128 guid = packet.ReadPackedGuid().To128(GetSession().GameState);

            if (GetSession().GameState.IsInTaxiFlight &&
                GetSession().GameState.CurrentPlayerGuid == guid)
            {
                ControlUpdate control = new ControlUpdate();
                control.Guid = guid;
                control.HasControl = true;
                SendPacketToClient(control);
                GetSession().GameState.IsInTaxiFlight = false;
            }

            MoveTeleport teleport = new MoveTeleport();
            teleport.MoverGUID = guid;
            teleport.MoveCounter = packet.ReadUInt32();
            MovementInfo moveInfo = new();
            moveInfo.ReadMovementInfoLegacy(packet, GetSession().GameState);
            moveInfo.Flags = (uint)(((MovementFlagWotLK)moveInfo.Flags).CastFlags<MovementFlagModern>());
            moveInfo.ValidateMovementInfo();

            // When on transport, use transport-relative position
            if (moveInfo.TransportGuid != null)
            {
                teleport.TransportGUID = moveInfo.TransportGuid;
                teleport.Position = moveInfo.TransportOffset;
                teleport.Orientation = moveInfo.TransportOrientation;
            }
            else
            {
                teleport.Position = moveInfo.Position;
                teleport.Orientation = moveInfo.Orientation;
            }

            if (moveInfo.TransportSeat > 0)
            {
                teleport.Vehicle = new();
                teleport.Vehicle.VehicleSeatIndex = moveInfo.TransportSeat;
            }
            SendPacketToClient(teleport);
        }

        [PacketHandler(Opcode.SMSG_TRANSFER_PENDING)]
        void HandleTransferPending(WorldPacket packet)
        {
            if (GetSession().GameState.IsWaitingForWorldPortAck)
            {
                Log.Print(LogType.Error, "Skipping SMSG_TRANSFER_PENDING, client is already being teleported.");
                return;
            }

            TransferPending transfer = new TransferPending();
            transfer.MapID = GetSession().GameState.PendingTransferMapId = packet.ReadUInt32();
            transfer.OldMapPosition = Vector3.Zero;
            SendPacketToClient(transfer);
            GetSession().GameState.IsFirstEnterWorld = false;
            GetSession().GameState.IsWaitingForNewWorld = true;

            SuspendToken suspend = new();
            suspend.SequenceIndex = 3;
            suspend.Reason = 1;
            SendPacketToClient(suspend);
        }

        [PacketHandler(Opcode.SMSG_TRANSFER_ABORTED)]
        void HandleTransferAborted(WorldPacket packet)
        {
            TransferAborted transfer = new TransferAborted();

            transfer.MapID = packet.ReadUInt32();

            transfer.Reason = (TransferAbortReasonModern)packet.ReadUInt8();

            transfer.Arg = packet.ReadUInt8();

            SendPacketToClient(transfer);
            GetSession().GameState.IsWaitingForNewWorld = false;
        }

        [PacketHandler(Opcode.SMSG_NEW_WORLD)]
        void HandleNewWorld(WorldPacket packet)
        {
            NewWorld teleport = new NewWorld();
            GetSession().GameState.CurrentMapId = teleport.MapID = packet.ReadUInt32();
            teleport.Position = packet.ReadVector3();
            teleport.Orientation = packet.ReadFloat();
            teleport.Reason = 4;
            GetSession().GameState.IsFirstEnterWorld = false;

            // The server never sends the dungeon's map for a random queue, so remember it on entry
            // (see QueueMapID in LFGHandler). Continents are skipped; CMSG_DF_JOIN resets it.
            const uint EasternKingdomsMapId = 0;
            const uint KalimdorMapId = 1;
            const uint OutlandMapId = 530;
            const uint NorthrendMapId = 571;
            if (GetSession().GameState.LastLfgSlots != null &&
                teleport.MapID != EasternKingdomsMapId && teleport.MapID != KalimdorMapId &&
                teleport.MapID != OutlandMapId && teleport.MapID != NorthrendMapId)
            {
                GetSession().GameState.LfgDungeonMapId = teleport.MapID;
            }

            if (GetSession().GameState.IsWaitingForNewWorld)
            {
                GetSession().GameState.IsWaitingForNewWorld = false;
                GetSession().GameState.IsWaitingForWorldPortAck = true;
                SendPacketToClient(teleport);
                if (teleport.MapID > 1)
                {
                    UpdateLastInstance instance = new();
                    instance.MapID = teleport.MapID;
                    SendPacketToClient(instance);

                    ResumeToken resume = new();
                    resume.SequenceIndex = 3;
                    resume.Reason = 1;
                    SendPacketToClient(resume);
                }

                WorldServerInfo info = new();
                if (teleport.MapID > 1)
                {
                    const uint DungeonGroupSize = 5;
                    info.DifficultyID = (uint)DifficultyModern.Normal;
                    info.InstanceGroupSize = DungeonGroupSize;
                }
                SendPacketToClient(info);
            }
        }

        // for server controlled units
        [PacketHandler(Opcode.SMSG_MOVE_SPLINE_SET_FLIGHT_BACK_SPEED)]
        [PacketHandler(Opcode.SMSG_MOVE_SPLINE_SET_FLIGHT_SPEED)]
        [PacketHandler(Opcode.SMSG_MOVE_SPLINE_SET_PITCH_RATE)]
        [PacketHandler(Opcode.SMSG_MOVE_SPLINE_SET_RUN_BACK_SPEED)]
        [PacketHandler(Opcode.SMSG_MOVE_SPLINE_SET_RUN_SPEED)]
        [PacketHandler(Opcode.SMSG_MOVE_SPLINE_SET_SWIM_BACK_SPEED)]
        [PacketHandler(Opcode.SMSG_MOVE_SPLINE_SET_SWIM_SPEED)]
        [PacketHandler(Opcode.SMSG_MOVE_SPLINE_SET_TURN_RATE)]
        [PacketHandler(Opcode.SMSG_MOVE_SPLINE_SET_WALK_BACK_SPEED)]
        void HandleMoveSplineSetSpeed(WorldPacket packet)
        {
            MoveSplineSetSpeed speed = new MoveSplineSetSpeed(packet.GetUniversalOpcode(false));
            speed.MoverGUID = packet.ReadPackedGuid().To128(GetSession().GameState);
            speed.Speed = packet.ReadFloat();
            SendPacketToClient(speed);
        }

        [PacketHandler(Opcode.SMSG_FORCE_WALK_SPEED_CHANGE)]
        [PacketHandler(Opcode.SMSG_FORCE_RUN_SPEED_CHANGE)]
        [PacketHandler(Opcode.SMSG_FORCE_RUN_BACK_SPEED_CHANGE)]
        [PacketHandler(Opcode.SMSG_FORCE_SWIM_SPEED_CHANGE)]
        [PacketHandler(Opcode.SMSG_FORCE_SWIM_BACK_SPEED_CHANGE)]
        [PacketHandler(Opcode.SMSG_FORCE_TURN_RATE_CHANGE)]
        [PacketHandler(Opcode.SMSG_FORCE_FLIGHT_SPEED_CHANGE)]
        [PacketHandler(Opcode.SMSG_FORCE_FLIGHT_BACK_SPEED_CHANGE)]
        [PacketHandler(Opcode.SMSG_FORCE_PITCH_RATE_CHANGE)]
        void HandleMoveForceSpeedChange(WorldPacket packet)
        {
            var originalOpcode = packet.GetUniversalOpcode(false);
            string opcodeName = originalOpcode.ToString().Replace("SMSG_FORCE_", "SMSG_MOVE_SET_").Replace("_CHANGE", "");

            Opcode universalOpcode = Opcodes.GetUniversalOpcode(opcodeName);

            MoveSetSpeed speed = new MoveSetSpeed(universalOpcode);
            speed.MoverGUID = packet.ReadPackedGuid().To128(GetSession().GameState);
            speed.MoveCounter = packet.ReadUInt32();

            if (packet.GetUniversalOpcode(false) == Opcode.SMSG_FORCE_RUN_SPEED_CHANGE)
            {
                packet.ReadUInt8(); // unk byte
            }

            speed.Speed = packet.ReadFloat();
            SendPacketToClient(speed);
        }

        // for other players
        [PacketHandler(Opcode.MSG_MOVE_SET_FLIGHT_BACK_SPEED)]
        [PacketHandler(Opcode.MSG_MOVE_SET_FLIGHT_SPEED)]
        [PacketHandler(Opcode.MSG_MOVE_SET_PITCH_RATE)]
        [PacketHandler(Opcode.MSG_MOVE_SET_RUN_BACK_SPEED)]
        [PacketHandler(Opcode.MSG_MOVE_SET_RUN_SPEED)]
        [PacketHandler(Opcode.MSG_MOVE_SET_SWIM_BACK_SPEED)]
        [PacketHandler(Opcode.MSG_MOVE_SET_SWIM_SPEED)]
        [PacketHandler(Opcode.MSG_MOVE_SET_TURN_RATE)]
        [PacketHandler(Opcode.MSG_MOVE_SET_WALK_SPEED)]
        void HandleMoveUpdateSpeed(WorldPacket packet)
        {
            string opcodeName = packet.GetUniversalOpcode(false).ToString();
            Opcode universalOpcode = Opcodes.GetUniversalOpcode("S" + opcodeName);

            WowGuid128 moverGuid = packet.ReadPackedGuid().To128(GetSession().GameState);

            // Read and discard MovementInfo from legacy packet (we don't need it for modern format)
            MovementInfo moveInfo = new MovementInfo();
            moveInfo.ReadMovementInfoLegacy(packet, GetSession().GameState);

            float speed = packet.ReadFloat();

            MoveSetSpeed speedPacket = new MoveSetSpeed(universalOpcode);
            speedPacket.MoverGUID = moverGuid;
            speedPacket.MoveCounter = 0;
            speedPacket.Speed = speed;
            SendPacketToClient(speedPacket);
        }

        [PacketHandler(Opcode.SMSG_MOVE_SPLINE_ROOT)]
        [PacketHandler(Opcode.SMSG_MOVE_SPLINE_UNROOT)]
        [PacketHandler(Opcode.SMSG_MOVE_SPLINE_ENABLE_GRAVITY)]
        [PacketHandler(Opcode.SMSG_MOVE_SPLINE_DISABLE_GRAVITY)]
        [PacketHandler(Opcode.SMSG_MOVE_SPLINE_SET_FEATHER_FALL)]
        [PacketHandler(Opcode.SMSG_MOVE_SPLINE_SET_NORMAL_FALL)]
        [PacketHandler(Opcode.SMSG_MOVE_SPLINE_SET_HOVER)]
        [PacketHandler(Opcode.SMSG_MOVE_SPLINE_UNSET_HOVER)]
        [PacketHandler(Opcode.SMSG_MOVE_SPLINE_SET_WATER_WALK)]
        [PacketHandler(Opcode.SMSG_MOVE_SPLINE_SET_LAND_WALK)]
        [PacketHandler(Opcode.SMSG_MOVE_SPLINE_START_SWIM)]
        [PacketHandler(Opcode.SMSG_MOVE_SPLINE_STOP_SWIM)]
        [PacketHandler(Opcode.SMSG_MOVE_SPLINE_SET_RUN_MODE)]
        [PacketHandler(Opcode.SMSG_MOVE_SPLINE_SET_WALK_MODE)]
        [PacketHandler(Opcode.SMSG_MOVE_SPLINE_SET_FLYING)]
        [PacketHandler(Opcode.SMSG_MOVE_SPLINE_UNSET_FLYING)]
        void HandleSplineMovementMessages(WorldPacket packet)
        {
            MoveSplineSetFlag spline = new MoveSplineSetFlag(packet.GetUniversalOpcode(false));
            spline.MoverGUID = packet.ReadPackedGuid().To128(GetSession().GameState);
            SendPacketToClient(spline);
        }

        [PacketHandler(Opcode.SMSG_MOVE_ROOT)]
        [PacketHandler(Opcode.SMSG_MOVE_UNROOT)]
        [PacketHandler(Opcode.SMSG_MOVE_SET_WATER_WALK)]
        [PacketHandler(Opcode.SMSG_MOVE_SET_LAND_WALK)]
        [PacketHandler(Opcode.SMSG_MOVE_SET_HOVERING)]
        [PacketHandler(Opcode.SMSG_MOVE_UNSET_HOVERING)]
        [PacketHandler(Opcode.SMSG_MOVE_SET_CAN_FLY)]
        [PacketHandler(Opcode.SMSG_MOVE_UNSET_CAN_FLY)]
        [PacketHandler(Opcode.SMSG_MOVE_ENABLE_TRANSITION_BETWEEN_SWIM_AND_FLY)]
        [PacketHandler(Opcode.SMSG_MOVE_DISABLE_TRANSITION_BETWEEN_SWIM_AND_FLY)]
        [PacketHandler(Opcode.SMSG_MOVE_DISABLE_GRAVITY)]
        [PacketHandler(Opcode.SMSG_MOVE_ENABLE_GRAVITY)]
        [PacketHandler(Opcode.SMSG_MOVE_SET_FEATHER_FALL)]
        [PacketHandler(Opcode.SMSG_MOVE_SET_NORMAL_FALL)]
        void HandleMoveForceFlagChange(WorldPacket packet)
        {
            MoveSetFlag flag = new MoveSetFlag(packet.GetUniversalOpcode(false));
            flag.MoverGUID = packet.ReadPackedGuid().To128(GetSession().GameState);
            flag.MoveCounter = packet.ReadUInt32();
            SendPacketToClient(flag);
        }

        [PacketHandler(Opcode.SMSG_COMPRESSED_MOVES)]
        void HandleCompressedMoves(WorldPacket packet)
        {
            var uncompressedSize = packet.ReadInt32();

            WorldPacket pkt = packet.Inflate(uncompressedSize);

            while (pkt.CanRead())
            {
                var size = pkt.ReadUInt8();
                var opc = pkt.ReadUInt16();
                var data = pkt.ReadBytes((uint)(size - 2));

                var pkt2 = new WorldPacket(opc, data);
                pkt2.SetReceiveTime(pkt.GetReceivedTime());
                HandlePacket(pkt2);
            }
        }

        [PacketHandler(Opcode.SMSG_ON_MONSTER_MOVE)]
        [PacketHandler(Opcode.SMSG_MONSTER_MOVE_TRANSPORT)]
        void HandleMonsterMove(WorldPacket packet)
        {
            WowGuid128 guid = packet.ReadPackedGuid().To128(GetSession().GameState);
            ServerSideMovement moveSpline = new();

            if (packet.GetUniversalOpcode(false) == Opcode.SMSG_MONSTER_MOVE_TRANSPORT)
            {
                moveSpline.TransportGuid = packet.ReadPackedGuid().To128(GetSession().GameState);
                moveSpline.TransportSeat = packet.ReadInt8();
            }

            packet.ReadBool(); // "Toggle AnimTierInTrans"

            moveSpline.StartPosition = packet.ReadVector3();
            moveSpline.SplineId = packet.ReadUInt32();
            SplineTypeLegacy type = (SplineTypeLegacy)packet.ReadUInt8();
            switch (type)
            {
                case SplineTypeLegacy.FacingSpot:
                {
                    moveSpline.SplineType = SplineTypeModern.FacingSpot;
                    moveSpline.FinalFacingSpot = packet.ReadVector3();
                    break;
                }
                case SplineTypeLegacy.FacingTarget:
                {
                    moveSpline.SplineType = SplineTypeModern.FacingTarget;
                    moveSpline.FinalFacingGuid = packet.ReadGuid().To128(GetSession().GameState);
                    moveSpline.FinalOrientation = 0.0f;
                    break;
                }
                case SplineTypeLegacy.FacingAngle:
                {
                    moveSpline.SplineType = SplineTypeModern.FacingAngle;
                    moveSpline.FinalOrientation = packet.ReadFloat();
                    MovementInfo.ClampOrientation(ref moveSpline.FinalOrientation);
                    break;
                }
                case SplineTypeLegacy.Stop:
                {
                    moveSpline.SplineType = SplineTypeModern.None;
                    MonsterMove moveStop = new MonsterMove(guid, moveSpline);
                    SendPacketToClient(moveStop);
                    return;
                }
            }

            bool hasAnimTier;
            bool hasTrajectory;
            bool hasCatmullRom;
            bool hasTaxiFlightFlags;

            var splineFlags = (SplineFlagWotLK)packet.ReadUInt32();
            hasAnimTier = splineFlags.HasAnyFlag(SplineFlagWotLK.AnimationTier);
            hasTrajectory = splineFlags.HasAnyFlag(SplineFlagWotLK.Trajectory);
            hasCatmullRom = splineFlags.HasAnyFlag(SplineFlagWotLK.Flying | SplineFlagWotLK.CatmullRom);
            hasTaxiFlightFlags = splineFlags == (SplineFlagWotLK.WalkMode | SplineFlagWotLK.Flying);
            moveSpline.SplineFlags = ConvertWotLKSplineFlags(splineFlags);


            if (hasAnimTier)
            {
                packet.ReadUInt8(); // Animation State
                packet.ReadInt32(); // Async-time in ms
            }

            moveSpline.SplineTimeFull = packet.ReadUInt32();

            if (hasTrajectory)
            {
                packet.ReadFloat(); // Vertical Speed
                packet.ReadInt32(); // Async-time in ms
            }

            moveSpline.SplineCount = packet.ReadUInt32();

            if (hasCatmullRom)
            {
                for (var i = 0; i < moveSpline.SplineCount; i++)
                {
                    Vector3 vec = packet.ReadVector3();

                    if (moveSpline != null)
                        moveSpline.SplinePoints.Add(vec);
                }
                moveSpline.SplineFlags |= SplineFlagModern.UncompressedPath;
                moveSpline.SplineFlags |= SplineFlagModern.CatmullRom;
            }
            else
            {
                moveSpline.EndPosition = packet.ReadVector3();

                Vector3 mid = (moveSpline.StartPosition + moveSpline.EndPosition) * 0.5f;

                for (var i = 1; i < moveSpline.SplineCount; i++)
                {
                    var vec = packet.ReadPackedVector3();

                    vec = mid - vec;

                    moveSpline.SplinePoints.Add(vec);
                }
            }

            const long TaxiSplineAfterCreateWindowMs = 1000;
            bool isTaxiFlight = (hasTaxiFlightFlags &&
                                (GetSession().GameState.IsWaitingForTaxiStart ||
                                 Math.Abs(packet.GetReceivedTime() - GetSession().GameState.CurrentPlayerCreateTime) <= TaxiSplineAfterCreateWindowMs) &&
                                 GetSession().GameState.CurrentPlayerGuid == guid);

            if (isTaxiFlight)
            {
                // Exact sequence of packets from sniff.
                // Client instantly teleports to destination if anything is left out.

                ServerSideMovement stopSpline = new();
                stopSpline.StartPosition = moveSpline.StartPosition;
                stopSpline.SplineId = moveSpline.SplineId - 2;
                MonsterMove moveStop = new MonsterMove(guid, stopSpline);
                SendPacketToClient(moveStop);

                ControlUpdate update = new();
                update.Guid = guid;
                update.HasControl = false;
                SendPacketToClient(update);

                stopSpline.SplineId = moveSpline.SplineId - 1;
                moveStop = new MonsterMove(guid, stopSpline);
                SendPacketToClient(moveStop);

                update = new();
                update.Guid = guid;
                update.HasControl = false;
                SendPacketToClient(update);

                moveSpline.SplineFlags = SplineFlagModern.Flying |
                                         SplineFlagModern.CatmullRom |
                                         SplineFlagModern.CanSwim |
                                         SplineFlagModern.UncompressedPath |
                                         SplineFlagModern.Unknown5 |
                                         SplineFlagModern.Steering |
                                         SplineFlagModern.Unknown10;

                if (!hasCatmullRom && moveSpline.EndPosition != Vector3.Zero)
                    moveSpline.SplinePoints.Add(moveSpline.EndPosition);
            }

            MonsterMove monsterMove = new MonsterMove(guid, moveSpline);
            SendPacketToClient(monsterMove);

            if (isTaxiFlight)
            {
                if (GetSession().GameState.IsWaitingForTaxiStart)
                {
                    ActivateTaxiReplyPkt taxi = new();
                    taxi.Reply = ActivateTaxiReply.Ok;
                    SendPacketToClient(taxi);
                    GetSession().GameState.IsWaitingForTaxiStart = false;
                }
                GetSession().GameState.IsInTaxiFlight = true;
            }
        }


        private static SplineFlagModern ConvertWotLKSplineFlags(SplineFlagWotLK legacy)
        {
            SplineFlagModern modern = SplineFlagModern.None;

            // AnimTier flags (low bits 0-2, same in both)
            const uint SplineAnimTierMask = 0x7;
            modern |= (SplineFlagModern)((uint)legacy & SplineAnimTierMask);

            // Direct name matches
            if (legacy.HasFlag(SplineFlagWotLK.Done)) modern |= SplineFlagModern.Done;
            if (legacy.HasFlag(SplineFlagWotLK.Falling)) modern |= SplineFlagModern.Falling;
            if (legacy.HasFlag(SplineFlagWotLK.NoSpline)) modern |= SplineFlagModern.NoSpline;
            if (legacy.HasFlag(SplineFlagWotLK.Flying)) modern |= SplineFlagModern.Flying;
            if (legacy.HasFlag(SplineFlagWotLK.CatmullRom)) modern |= SplineFlagModern.CatmullRom;
            if (legacy.HasFlag(SplineFlagWotLK.Cyclic)) modern |= SplineFlagModern.Cyclic;
            if (legacy.HasFlag(SplineFlagWotLK.EnterCycle)) modern |= SplineFlagModern.EnterCycle;
            if (legacy.HasFlag(SplineFlagWotLK.Frozen)) modern |= SplineFlagModern.Frozen;
            if (legacy.HasFlag(SplineFlagWotLK.TransportExit)) modern |= SplineFlagModern.TransportExit;
            if (legacy.HasFlag(SplineFlagWotLK.Animation)) modern |= SplineFlagModern.Animation;
            if (legacy.HasFlag(SplineFlagWotLK.UncompressedPath)) modern |= SplineFlagModern.UncompressedPath;

            // Name mismatches
            if (legacy.HasFlag(SplineFlagWotLK.Transport)) modern |= SplineFlagModern.TransportEnter;
            if (legacy.HasFlag(SplineFlagWotLK.UsePathSmoothing)) modern |= SplineFlagModern.SmoothGroundPath;

            // WalkMode is intentionally not mapped: the modern client uses movement speed to
            // determine walk/run, not flags, and setting Unknown5 | CanSwim crashed the client.

            return modern;
        }
    }
}

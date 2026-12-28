using Framework.GameMath;
using DalaranProxy.World.Server.Packets;
using System;
using System.Collections;
using System.Linq;
using Framework.IO;
using Framework.Logging;
using DalaranProxy.World.Enums;
using ActivePlayerDynamicField = DalaranProxy.World.Enums.V3_4_3_54261.ActivePlayerDynamicField;
using ActivePlayerField = DalaranProxy.World.Enums.V3_4_3_54261.ActivePlayerField;
using ContainerDynamicField = DalaranProxy.World.Enums.V3_4_3_54261.ContainerDynamicField;
using ContainerField = DalaranProxy.World.Enums.V3_4_3_54261.ContainerField;
using CorpseDynamicField = DalaranProxy.World.Enums.V3_4_3_54261.CorpseDynamicField;
using CorpseField = DalaranProxy.World.Enums.V3_4_3_54261.CorpseField;
using DynamicObjectDynamicField = DalaranProxy.World.Enums.V3_4_3_54261.DynamicObjectDynamicField;
using DynamicObjectField = DalaranProxy.World.Enums.V3_4_3_54261.DynamicObjectField;
using GameObjectDynamicField = DalaranProxy.World.Enums.V3_4_3_54261.GameObjectDynamicField;
using GameObjectField = DalaranProxy.World.Enums.V3_4_3_54261.GameObjectField;
using ItemDynamicField = DalaranProxy.World.Enums.V3_4_3_54261.ItemDynamicField;
using ItemField = DalaranProxy.World.Enums.V3_4_3_54261.ItemField;
using ObjectField = DalaranProxy.World.Enums.V3_4_3_54261.ObjectField;
using PlayerDynamicField = DalaranProxy.World.Enums.V3_4_3_54261.PlayerDynamicField;
using PlayerField = DalaranProxy.World.Enums.V3_4_3_54261.PlayerField;
using UnitDynamicField = DalaranProxy.World.Enums.V3_4_3_54261.UnitDynamicField;
using UnitField = DalaranProxy.World.Enums.V3_4_3_54261.UnitField;


namespace DalaranProxy.World.Objects.Version.V3_4_3_54261
{
    // Bits of the changed-object-type mask written at the start of a 3.4.3 values update
    // (one bit per update field block, in TypeId order).
    [Flags]
    enum ChangedObjectTypeMask : uint
    {
        Object               = 0x0001,
        Item                 = 0x0002,
        Container            = 0x0004,
        AzeriteEmpoweredItem = 0x0008,
        AzeriteItem          = 0x0010,
        Unit                 = 0x0020,
        Player               = 0x0040,
        ActivePlayer         = 0x0080,
        GameObject           = 0x0100,
        DynamicObject        = 0x0200,
    }

    public class ObjectUpdateBuilder
    {
        public ObjectUpdateBuilder(ObjectUpdate updateData, GameSessionData gameState)
        {
            m_alreadyWritten = false;
            m_updateData = updateData;
            m_gameState = gameState;

            Enums.ObjectType objectType = updateData.Guid.GetObjectType();
            if (updateData.CreateData != null)
            {
                objectType = updateData.CreateData.ObjectType;
                if (updateData.CreateData.ThisIsYou)
                    objectType = Enums.ObjectType.ActivePlayer;
            }
            if (objectType == Enums.ObjectType.Player && m_gameState.CurrentPlayerGuid == updateData.Guid)
                objectType = Enums.ObjectType.ActivePlayer;

            // If it's an Item but has ContainerData, treat it as a Container
            if (objectType == Enums.ObjectType.Item && 
                updateData.ContainerData != null &&
                (updateData.ContainerData.NumSlots.HasValue || 
                 updateData.ContainerData.Slots.Any(s => s != null)))
            {
                objectType = Enums.ObjectType.Container;
            }


            m_objectType = ObjectTypeConverter.ConvertToWotlk(objectType);
            m_objectTypeMask = Enums.ObjectTypeMask.Object;

            switch (m_objectType)
            {
                case Enums.ObjectTypeWotlk.Item:
                    m_objectTypeMask |= Enums.ObjectTypeMask.Item;
                    break;
                case Enums.ObjectTypeWotlk.Container:
                    m_objectTypeMask |= Enums.ObjectTypeMask.Item;
                    m_objectTypeMask |= Enums.ObjectTypeMask.Container;
                    break;
                case Enums.ObjectTypeWotlk.Unit:
                    m_objectTypeMask |= Enums.ObjectTypeMask.Unit;
                    break;
                case Enums.ObjectTypeWotlk.Player:
                    m_objectTypeMask |= Enums.ObjectTypeMask.Unit;
                    m_objectTypeMask |= Enums.ObjectTypeMask.Player;
                    break;
                case Enums.ObjectTypeWotlk.ActivePlayer:
                    m_objectTypeMask |= Enums.ObjectTypeMask.Unit;
                    m_objectTypeMask |= Enums.ObjectTypeMask.Player;
                    m_objectTypeMask |= Enums.ObjectTypeMask.ActivePlayer;
                    break;
                case Enums.ObjectTypeWotlk.GameObject:
                    m_objectTypeMask |= Enums.ObjectTypeMask.GameObject;
                    break;
                case Enums.ObjectTypeWotlk.DynamicObject:
                    m_objectTypeMask |= Enums.ObjectTypeMask.DynamicObject;
                    break;
                case Enums.ObjectTypeWotlk.Corpse:
                    m_objectTypeMask |= Enums.ObjectTypeMask.Corpse;
                    break;
                default:
                    throw new ArgumentOutOfRangeException("Unsupported object type!");
            }

            m_gameState.ObjectCacheMutex.WaitOne();
            m_gameState.ObjectCacheModern.Add(updateData.Guid);
            m_gameState.ObjectCacheMutex.ReleaseMutex();
        }

        protected bool m_alreadyWritten;
        protected ObjectUpdate m_updateData;
        protected Enums.ObjectTypeWotlk m_objectType;
        protected Enums.ObjectTypeMask m_objectTypeMask;
        protected CreateObjectBits m_createBits;
        protected GameSessionData m_gameState;

        public void WriteToPacket(WorldPacket packet)
        {
            packet.WriteUInt8((byte)m_updateData.Type);
            packet.WritePackedGuid128(m_updateData.Guid);

            if (m_updateData.Type != Enums.UpdateTypeModern.Values)
            {
                packet.WriteUInt8((byte)m_objectType);
                SetCreateObjectBits();
                BuildMovementUpdate(packet); 
            }

            if (m_updateData.Type == Enums.UpdateTypeModern.CreateObject1 ||
                m_updateData.Type == Enums.UpdateTypeModern.CreateObject2)
            {
                BuildValuesCreate(packet);
            }
            else
            {
                BuildValuesUpdate(packet);
            }
        }

        public void SetCreateObjectBits()
        {
            m_createBits.Clear();
            m_createBits.PlayHoverAnim = m_updateData.CreateData != null & m_updateData.CreateData.MoveInfo != null && m_updateData.CreateData.MoveInfo.Hover;
            m_createBits.MovementUpdate = m_updateData.CreateData != null & m_updateData.CreateData.MoveInfo != null && m_objectTypeMask.HasAnyFlag(Enums.ObjectTypeMask.Unit);
            m_createBits.MovementTransport = m_updateData.CreateData != null & m_updateData.CreateData.MoveInfo != null && m_updateData.CreateData.MoveInfo.TransportGuid != null && !m_updateData.CreateData.MoveInfo.TransportGuid.IsEmpty() && m_objectType == Enums.ObjectTypeWotlk.GameObject;
            m_createBits.Stationary = m_updateData.CreateData != null & m_updateData.CreateData.MoveInfo != null && !m_objectTypeMask.HasAnyFlag(Enums.ObjectTypeMask.Unit);
            // Without a known server path clock, omit ServerTime: the client would calibrate the
            // transport clock of every transport from it.
            m_createBits.ServerTime = m_updateData.CreateData != null & m_updateData.CreateData.MoveInfo != null && m_updateData.Guid.GetHighType() == Enums.HighGuidType.Transport &&
                (m_updateData.CreateData.MoveInfo.TransportPathTimer != 0 || m_gameState.TransportClockOffset != null);
            m_createBits.CombatVictim = m_updateData.CreateData != null && m_updateData.CreateData.AutoAttackVictim != null;
            m_createBits.Vehicle = m_updateData.CreateData != null & m_updateData.CreateData.MoveInfo != null && m_updateData.CreateData.MoveInfo.VehicleId != 0;
            m_createBits.Rotation = m_updateData.CreateData != null & m_updateData.CreateData.MoveInfo != null && m_objectType == Enums.ObjectTypeWotlk.GameObject;
            m_createBits.ThisIsYou = m_createBits.ActivePlayer = m_objectType == Enums.ObjectTypeWotlk.ActivePlayer;
        }

        #region WriteCreateGameObjectData
        // Based on CypherCore UpdateFields.cs line 5132-5166

        private void WriteCreateGameObjectData(WorldPacket data, byte flags)
        {
            GameObjectData goData = m_updateData.GameObjectData;

            // DisplayID, SpellVisualID, StateSpellVisualID
            data.WriteInt32(goData?.DisplayID ?? 0);
            data.WriteUInt32(goData?.SpellVisualID ?? 0);
            data.WriteUInt32(goData?.StateSpellVisualID ?? 0);

            // SpawnTrackingStateAnimID, SpawnTrackingStateAnimKitID
            data.WriteUInt32(goData?.StateAnimID ?? 0);
            data.WriteUInt32(goData?.StateAnimKitID ?? 0);

            // StateWorldEffectIDs - dynamic array (count + values)
            int stateWorldEffectsCount = 0;
            data.WriteInt32(stateWorldEffectsCount);

            // GUIDs
            data.WritePackedGuid128(goData?.CreatedBy ?? new WowGuid128());
            data.WritePackedGuid128(goData?.GuildGUID ?? new WowGuid128());

            // Flags
            data.WriteUInt32(goData?.Flags ?? 0);

            // ParentRotation (Quaternion - 4 floats)
            if (goData?.ParentRotation != null && goData.ParentRotation.Length >= 4)
            {
                data.WriteFloat(goData.ParentRotation[0] ?? 0);
                data.WriteFloat(goData.ParentRotation[1] ?? 0);
                data.WriteFloat(goData.ParentRotation[2] ?? 0);
                data.WriteFloat(goData.ParentRotation[3] ?? 0);
            }
            else
            {
                data.WriteFloat(0);
                data.WriteFloat(0);
                data.WriteFloat(0);
                data.WriteFloat(1); // W = 1 for identity quaternion
            }

            // FactionTemplate, Level
            data.WriteInt32(goData?.FactionTemplate ?? 0);
            data.WriteInt32(goData?.Level ?? 0);

            // State, TypeID, PercentHealth
            data.WriteInt8((sbyte)(goData?.State ?? 0));
            data.WriteInt8((sbyte)(goData?.TypeID ?? 0));
            const int FullHealthPercent = 100;
            data.WriteUInt8((byte)(goData?.PercentHealth ?? FullHealthPercent));

            // ArtKit
            data.WriteInt32(goData?.ArtKit ?? 0);

            // EnableDoodadSets.Size
            data.WriteInt32(0);

            // CustomParam
            data.WriteUInt32(goData?.CustomParam ?? 0);

            // WorldEffects.Size
            data.WriteInt32(0);

            // EnableDoodadSets values (size 0, nothing to write)
            // WorldEffects values (size 0, nothing to write)
        }

        #endregion

        public void BuildMovementUpdate(WorldPacket data)
        {
            int PauseTimesCount = 0;

            data.WriteBit(m_createBits.NoBirthAnim);
            data.WriteBit(m_createBits.EnablePortals);
            data.WriteBit(m_createBits.PlayHoverAnim);
            data.WriteBit(m_createBits.MovementUpdate);
            data.WriteBit(m_createBits.MovementTransport);
            data.WriteBit(m_createBits.Stationary);
            data.WriteBit(m_createBits.CombatVictim);
            data.WriteBit(m_createBits.ServerTime);
            data.WriteBit(m_createBits.Vehicle);
            data.WriteBit(m_createBits.AnimKit);
            data.WriteBit(m_createBits.Rotation);
            data.WriteBit(m_createBits.AreaTrigger);
            data.WriteBit(m_createBits.GameObject);
            data.WriteBit(m_createBits.SmoothPhasing);
            data.WriteBit(m_createBits.ThisIsYou);
            data.WriteBit(m_createBits.SceneObject);
            data.WriteBit(m_createBits.ActivePlayer);
            data.WriteBit(m_createBits.Conversation);
            data.FlushBits();

            if (m_createBits.MovementUpdate)
            {
                MovementInfo moveInfo = m_updateData.CreateData.MoveInfo;
                bool hasSpline = m_updateData.CreateData.MoveSpline != null;

                // For ActivePlayer, MoverGUID MUST be the player's GUID
                WowGuid128 moverGuid = m_updateData.Guid;

                if (m_objectType == Enums.ObjectTypeWotlk.ActivePlayer)
                {
                    moverGuid = m_updateData.Guid;
                }

                moveInfo.WriteMovementInfoModern(data, moverGuid);

                // HasMovementSpline - marks that spline data is present in packet
                if (hasSpline)
                    WriteCreateObjectSplineDataBlock(m_updateData.CreateData.MoveSpline, data);
            }

            data.WriteInt32(PauseTimesCount);


            // Write stationary position for creatures without movement
            if (m_updateData.CreateData.StationaryPosition.HasValue)
            {
                data.WriteFloat(m_updateData.CreateData.StationaryPosition.Value.X);
                data.WriteFloat(m_updateData.CreateData.StationaryPosition.Value.Y);
                data.WriteFloat(m_updateData.CreateData.StationaryPosition.Value.Z);
                data.WriteFloat(m_updateData.CreateData.StationaryOrientation);
            }
            else if (m_createBits.Stationary)
            {
                data.WriteFloat(m_updateData.CreateData.MoveInfo.Position.X);
                data.WriteFloat(m_updateData.CreateData.MoveInfo.Position.Y);
                data.WriteFloat(m_updateData.CreateData.MoveInfo.Position.Z);
                data.WriteFloat(m_updateData.CreateData.MoveInfo.Orientation);
            }

            if (m_createBits.CombatVictim)
                data.WritePackedGuid128(m_updateData.CreateData.AutoAttackVictim); // CombatVictim

            if (m_createBits.ServerTime)
            {
                // Server transport path clock. Until the transport clock override is active, the client
                // calibrates its transport clock from this (see GameSessionData.TransportClockOffset).
                uint serverTime = m_updateData.CreateData.MoveInfo.TransportPathTimer;
                if (serverTime == 0)
                    serverTime = m_gameState.GetTransportClockNow();
                data.WriteUInt32(serverTime);
            }

            if (m_createBits.Vehicle)
            {
                data.WriteUInt32(m_updateData.CreateData.MoveInfo.VehicleId); // RecID
                data.WriteFloat(m_updateData.CreateData.MoveInfo.VehicleOrientation); // InitialRawFacing
            }

            if (m_createBits.AnimKit)
            {
                data.WriteUInt16(0); // AiID
                data.WriteUInt16(0); // MovementID
                data.WriteUInt16(0); // MeleeID
            }

            if (m_createBits.Rotation)
                data.WriteInt64(m_updateData.CreateData.MoveInfo.Rotation.GetPackedRotation()); // Rotation

            if (m_createBits.MovementTransport)
                m_updateData.CreateData.MoveInfo.WriteTransportInfoModern(data);

            if (m_createBits.GameObject)
            {
                bool bit8 = false;
                uint Int1 = 0;

                data.WriteUInt32(0); // WorldEffectID

                data.WriteBit(bit8);
                data.FlushBits();
                if (bit8)
                    data.WriteUInt32(Int1);
            }

            if (m_createBits.ActivePlayer)
            {
                bool hasSceneInstanceIDs = false;
                bool hasRuneState = false;
                bool hasActionButtons = m_gameState.ActionButtons.Count != 0;

                data.WriteBit(hasSceneInstanceIDs);
                data.WriteBit(hasRuneState);
                data.WriteBit(hasActionButtons);
                data.FlushBits();

                if (hasSceneInstanceIDs)
                {
                    var sceneInstanceIDs = 0;
                    data.WriteInt32(sceneInstanceIDs);
                    for (var i = 0; i < sceneInstanceIDs; ++i)
                        data.WriteInt32(0); // SceneInstanceIDs
                }

                if (hasRuneState)
                {
                    byte RechargingRuneMask = 0;
                    byte UsableRuneMask = 0;
                    data.WriteUInt8(RechargingRuneMask);
                    data.WriteUInt8(UsableRuneMask);

                    uint runeCount = 0;
                    data.WriteUInt32(runeCount);
                    for (var i = 0; i < runeCount; ++i)
                        data.WriteUInt8(0); // RuneCooldown
                }

                if (hasActionButtons)
                {
                    for (int i = 0; i < 132; i++)
                        data.WriteInt32(m_gameState.ActionButtons[i]);

                    for (int i = 132; i < PlayerConst.MaxActionButtons; i++)
                        data.WriteInt32(0);
                }
            }
        }

        public static void WriteCreateObjectSplineDataBlock(ServerSideMovement moveSpline, WorldPacket data)
        {
            data.WriteUInt32(moveSpline.SplineId);                                          // ID

            if (!moveSpline.SplineFlags.HasAnyFlag(Enums.SplineFlagModern.Cyclic))          // Destination
                data.WriteVector3(moveSpline.EndPosition);
            else
                data.WriteVector3(Vector3.Zero);

            bool hasSplineMove = data.WriteBit(moveSpline.SplineCount != 0);
            data.FlushBits();

            if (hasSplineMove)
            {
                data.WriteUInt32((uint)moveSpline.SplineFlags);                             // SplineFlags
                data.WriteUInt32(moveSpline.SplineTime);                                    // Elapsed
                data.WriteUInt32(moveSpline.SplineTimeFull);                                // Duration
                data.WriteFloat(1.0f);                                                      // DurationModifier
                data.WriteFloat(1.0f);                                                      // NextDurationModifier
                data.WriteBits((byte)moveSpline.SplineType, 2);                             // Face
                bool hasFadeObjectTime = data.WriteBit(false);
                data.WriteBits(moveSpline.SplineCount, 16);
                data.WriteBit(false);                                                       // HasSplineFilter
                data.WriteBit(false);                                                       // HasSpellEffectExtraData
                data.WriteBit(false);                                                       // HasJumpExtraData
                data.WriteBit(false);                                                       // HasAnimationTierTransition
                data.FlushBits();

                switch (moveSpline.SplineType)
                {
                    case Enums.SplineTypeModern.FacingSpot:
                        data.WriteVector3(moveSpline.FinalFacingSpot);  // FaceSpot
                        break;
                    case Enums.SplineTypeModern.FacingTarget:
                        data.WritePackedGuid128(moveSpline.FinalFacingGuid); // FaceGUID
                        break;
                    case Enums.SplineTypeModern.FacingAngle:
                        data.WriteFloat(moveSpline.FinalOrientation);   // FaceDirection
                        break;
                }

                if (hasFadeObjectTime)
                    data.WriteInt32(0); // FadeObjectTime

                foreach (var vec in moveSpline.SplinePoints)
                    data.WriteVector3(vec);
            }
        }



        public void BuildValuesCreate(WorldPacket packet)
        {
            var buffer = new WorldPacket();

            // Write UpdateFieldFlags byte (not typesMask like Update)
            UpdateFieldFlag flags = GetUpdateFieldFlags();
            buffer.WriteUInt8((byte)flags);

            // Always write ObjectFieldData first
            UF.ObjectFieldData objectData = new UF.ObjectFieldData(m_updateData.ObjectData);
            objectData.WriteCreate(buffer);


            switch (m_objectType)
            {
                case ObjectTypeWotlk.Item:
                    if (m_updateData.ItemData != null)
                    {
                        var itemData = new UF.ItemData(m_updateData.ItemData, m_updateData.ObjectData.EntryID);
                        itemData.WriteCreate(buffer, flags);
                    }
                    break;

                case ObjectTypeWotlk.Container:
                    if (m_updateData.ItemData != null)
                    {
                        var itemData = new UF.ItemData(m_updateData.ItemData, m_updateData.ObjectData.EntryID);
                        itemData.WriteCreate(buffer, flags);
                    }
                    if (m_updateData.ContainerData != null)
                    {
                        var containerData = new UF.ContainerData(m_updateData.ContainerData);
                        containerData.WriteCreate(buffer, flags);
                    }
                    break;

                case ObjectTypeWotlk.Unit:
                    if (m_updateData.UnitData != null)
                    {
                        var unitData = new UF.UnitData(m_updateData.UnitData);
                        unitData.WriteCreate(buffer, flags);
                    }
                    break;

                case ObjectTypeWotlk.Player:
                    if (m_updateData.UnitData != null)
                    {
                        var unitData = new UF.UnitData(m_updateData.UnitData);
                        unitData.WriteCreate(buffer, flags);
                    }
                    if (m_updateData.PlayerData != null)
                    {
                        var playerData = new UF.PlayerData(m_updateData.PlayerData);
                        playerData.WriteCreate(buffer, flags);
                    }
                    break;

                case ObjectTypeWotlk.ActivePlayer:
                    if (m_updateData.UnitData != null)
                    {
                        var unitData = new UF.UnitData(m_updateData.UnitData);
                        unitData.WriteCreate(buffer, flags);
                    }
                    if (m_updateData.PlayerData != null)
                    {
                        var playerData = new UF.PlayerData(m_updateData.PlayerData);
                        playerData.WriteCreate(buffer, flags);
                    }
                    if (m_updateData.ActivePlayerData != null)
                    {
                        var activePlayerData = new UF.ActivePlayerData(m_updateData.ActivePlayerData, true);
                        m_gameState.HasPetStable = false; // a fresh active player has no PetStable
                        activePlayerData.WriteCreate(buffer, flags);
                    }
                    break;

                case ObjectTypeWotlk.GameObject:
                    if (m_updateData.GameObjectData != null)
                    {
                        var gameObjectData = new UF.GameObjectFieldData(m_updateData.GameObjectData);
                        gameObjectData.WriteCreate(buffer, flags);
                    }
                    break;
                case ObjectTypeWotlk.Corpse:
                    if (m_updateData.CorpseData != null)
                    {
                        var corpseData = new UF.CorpseData(m_updateData.CorpseData);
                        corpseData.WriteCreate(buffer, flags);
                    }
                    break;
                case ObjectTypeWotlk.DynamicObject:
                    if (m_updateData.DynamicObjectData != null)
                    {
                        var dynamicObjectData = new UF.DynamicObjectData(m_updateData.DynamicObjectData);
                        dynamicObjectData.WriteCreate(buffer, flags);
                    }
                    break;
            }

            packet.WriteUInt32((uint)buffer.GetSize());
            packet.WriteBytes(buffer.GetData());
        }

        /// <summary>
        /// Builds values using the new UpdateFields classes for Values update packets
        /// </summary>
        public void BuildValuesUpdate(WorldPacket packet)
        {
            var buffer = new WorldPacket();

            uint typesMask = 0;



            UF.ObjectFieldData objectData = null;
            UF.ItemData itemData = null;
            UF.ContainerData containerData = null;
            UF.UnitData unitData = null;
            UF.PlayerData playerData = null;
            UF.ActivePlayerData activePlayerData = null;
            UF.GameObjectFieldData gameObjectData = null;
            UF.DynamicObjectData  dynamicData = null;

            if (m_updateData.ObjectData != null)
            {
                objectData = new UF.ObjectFieldData(m_updateData.ObjectData);
                typesMask |= (uint)ChangedObjectTypeMask.Object;
            }

            switch (m_objectType)
            {
                case ObjectTypeWotlk.Item:
                    if (m_updateData.ItemData != null)
                    {
                        itemData = new UF.ItemData(m_updateData.ItemData, m_updateData.ObjectData?.EntryID);
                        typesMask |= (uint)ChangedObjectTypeMask.Item;
                    }
                    break;

                case ObjectTypeWotlk.Container:
                    if (m_updateData.ItemData != null)
                    {
                        itemData = new UF.ItemData(m_updateData.ItemData, m_updateData.ObjectData?.EntryID);
                        typesMask |= (uint)ChangedObjectTypeMask.Item;
                    }

                    if (m_updateData.ContainerData != null && 
                        (m_updateData.ContainerData.NumSlots.HasValue || 
                         m_updateData.ContainerData.Slots.Any(s => s != null)))
                    {
                        containerData = new UF.ContainerData(m_updateData.ContainerData);
                        typesMask |= (uint)ChangedObjectTypeMask.Container;
                    }


                    break;

                case ObjectTypeWotlk.Unit:
                    if (m_updateData.UnitData != null)
                    {
                        unitData = new UF.UnitData(m_updateData.UnitData);
                        typesMask |= (uint)ChangedObjectTypeMask.Unit;
                    }
                    break;

                case ObjectTypeWotlk.Player:
                    if (m_updateData.UnitData != null)
                    {
                        unitData = new UF.UnitData(m_updateData.UnitData);
                        typesMask |= (uint)ChangedObjectTypeMask.Unit;
                    }
                    if (m_updateData.PlayerData != null)
                    {
                        playerData = new UF.PlayerData(m_updateData.PlayerData);
                        typesMask |= (uint)ChangedObjectTypeMask.Player;
                    }
                    break;

                case ObjectTypeWotlk.ActivePlayer:
                    if (m_updateData.UnitData != null)
                    {
                        unitData = new UF.UnitData(m_updateData.UnitData);
                        typesMask |= (uint)ChangedObjectTypeMask.Unit;
                    }
                    if (m_updateData.PlayerData != null)
                    {
                        playerData = new UF.PlayerData(m_updateData.PlayerData);
                        typesMask |= (uint)ChangedObjectTypeMask.Player;
                    }
                    if (m_updateData.ActivePlayerData != null)
                    {
                        activePlayerData = new UF.ActivePlayerData(m_updateData.ActivePlayerData);
                        // Every update touching block 102 also carries "has PetStable"; a fresh object
                        // would say no and the client would drop the stable list it holds. Keep it
                        // (present but unchanged, so only the flag is written).
                        if (m_gameState.HasPetStable && !activePlayerData.PetStable.HasValue())
                            activePlayerData.PetStable.SetValue(new UF.StableInfo());
                        typesMask |= (uint)ChangedObjectTypeMask.ActivePlayer;
                    }
                    break;
                case ObjectTypeWotlk.GameObject:
                    if (m_updateData.GameObjectData != null)
                    {
                        gameObjectData = new UF.GameObjectFieldData(m_updateData.GameObjectData);
                        typesMask |= (uint)ChangedObjectTypeMask.GameObject;
                    }
                    break;
                case ObjectTypeWotlk.DynamicObject:
                    if (m_updateData.DynamicObjectData != null)
                    {
                        dynamicData = new UF.DynamicObjectData(m_updateData.DynamicObjectData);
                        typesMask |= (uint)ChangedObjectTypeMask.DynamicObject;
                    }
                    break;
            }



            buffer.WriteUInt32(typesMask);

            // Write each block's update IN ORDER (must match TypeId order from WPP)
            UpdateFieldFlag flags = GetUpdateFieldFlags();

            if ((typesMask & (uint)ChangedObjectTypeMask.Object) != 0 && objectData != null)
                objectData.WriteUpdate(buffer, flags);

            if ((typesMask & (uint)ChangedObjectTypeMask.Item) != 0 && itemData != null)
                itemData.WriteUpdate(buffer, flags);

            if ((typesMask & (uint)ChangedObjectTypeMask.Container) != 0 && containerData != null)
                containerData.WriteUpdate(buffer, flags);

            // Skip AzeriteEmpoweredItem and AzeriteItem - not used in WotLK

            if ((typesMask & (uint)ChangedObjectTypeMask.Unit) != 0 && unitData != null)
                unitData.WriteUpdate(buffer, flags);

            if ((typesMask & (uint)ChangedObjectTypeMask.Player) != 0 && playerData != null)
                playerData.WriteUpdate(buffer, flags);

            if ((typesMask & (uint)ChangedObjectTypeMask.ActivePlayer) != 0 && activePlayerData != null)
                activePlayerData.WriteUpdate(buffer, flags);

            if ((typesMask & (uint)ChangedObjectTypeMask.GameObject) != 0 && gameObjectData != null)
                gameObjectData.WriteUpdate(buffer, flags);
            if ((typesMask & (uint)ChangedObjectTypeMask.DynamicObject) != 0 && dynamicData != null)
                dynamicData.WriteUpdate(buffer, flags);

            // Ensure bits are flushed before getting size
            buffer.FlushBits();



            packet.WriteUInt32((uint)buffer.GetSize());
            packet.WriteBytes(buffer.GetData());
        }

        private UpdateFieldFlag GetUpdateFieldFlags()
        {
            UpdateFieldFlag flags = UpdateFieldFlag.None;

            if (m_objectType == ObjectTypeWotlk.ActivePlayer)
            {
                flags = UpdateFieldFlag.Owner | UpdateFieldFlag.PartyMember;
            }
            else if (m_objectType == ObjectTypeWotlk.Item || m_objectType == ObjectTypeWotlk.Container)
            {
                // Items owned by the player
                flags = UpdateFieldFlag.Owner;
            }
            else if (m_objectTypeMask.HasAnyFlag(ObjectTypeMask.Player))
            {
                // Other players: always sent as PartyMember (no actual party check)
                flags |= UpdateFieldFlag.PartyMember;
            }

            return flags;
        }

    }
}

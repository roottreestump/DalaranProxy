using Framework;
using Framework.Constants;
using DalaranProxy.Enums;
using DalaranProxy.World;
using DalaranProxy.World.Enums;
using DalaranProxy.World.Objects;
using DalaranProxy.World.Server.Packets;
using System;
using System.Threading;
using Framework.Logging;

namespace DalaranProxy.World.Server
{
    public partial class WorldSocket
    {
        // A still-unstarted client cast older than this is considered lost.
        private const int PendingCastTimeoutMs = 10000;

        // Handlers for CMSG opcodes coming from the modern client
        SpellCastTargetFlags ConvertSpellTargetFlags(SpellTargetData target)
        {
            SpellCastTargetFlags targetFlags = SpellCastTargetFlags.None;
                if (target.Flags.HasFlag(SpellCastTargetFlags.Unit))
                    targetFlags |= SpellCastTargetFlags.Unit;
                if (target.Flags.HasFlag(SpellCastTargetFlags.CorpseEnemy))
                    targetFlags |= SpellCastTargetFlags.CorpseEnemy;
                if (target.Flags.HasFlag(SpellCastTargetFlags.GameObject))
                    targetFlags |= SpellCastTargetFlags.GameObject;
                if (target.Flags.HasFlag(SpellCastTargetFlags.CorpseAlly))
                    targetFlags |= SpellCastTargetFlags.CorpseAlly;
                if (target.Flags.HasFlag(SpellCastTargetFlags.UnitMinipet))
                    targetFlags |= SpellCastTargetFlags.UnitMinipet;
            if (target.Item != null & !target.Item.IsEmpty())
            {
                if (target.Flags.HasFlag(SpellCastTargetFlags.Item))
                    targetFlags |= SpellCastTargetFlags.Item;
                if (target.Flags.HasFlag(SpellCastTargetFlags.TradeItem))
                    targetFlags |= SpellCastTargetFlags.TradeItem;
            }
            if (target.SrcLocation != null)
                targetFlags |= SpellCastTargetFlags.SourceLocation;
            if (target.DstLocation != null)
                targetFlags |= SpellCastTargetFlags.DestLocation;
            if (!String.IsNullOrEmpty(target.Name))
                targetFlags |= SpellCastTargetFlags.String;
            return targetFlags;
        }
        void WriteSpellTargets(SpellTargetData target, SpellCastTargetFlags targetFlags, WorldPacket packet)
        {
            packet.WriteUInt32((uint)targetFlags);

            if (targetFlags.HasAnyFlag(SpellCastTargetFlags.Unit | SpellCastTargetFlags.CorpseEnemy | SpellCastTargetFlags.GameObject |
                SpellCastTargetFlags.CorpseAlly | SpellCastTargetFlags.UnitMinipet))
                packet.WritePackedGuid(target.Unit.To64(GetSession().GameState));

            // Check if the user wants to target the "Will not be traded" slot
            if (targetFlags.HasFlag(SpellCastTargetFlags.TradeItem) && target.Item == WowGuid128.Create(HighGuidType703.Uniq, 10))
                packet.WritePackedGuid(new WowGuid64((ulong) TradeSlots.NonTraded));
            else if (targetFlags.HasFlag(SpellCastTargetFlags.Item))
                packet.WritePackedGuid(target.Item.To64(GetSession().GameState));

            if (targetFlags.HasAnyFlag(SpellCastTargetFlags.SourceLocation))
            {
                packet.WritePackedGuid(target.SrcLocation.Transport.To64(GetSession().GameState));
                packet.WriteVector3(target.SrcLocation.Location);
            }

            if (targetFlags.HasAnyFlag(SpellCastTargetFlags.DestLocation))
            {
                packet.WritePackedGuid(target.DstLocation.Transport.To64(GetSession().GameState));
                packet.WriteVector3(target.DstLocation.Location);
            }

            if (targetFlags.HasAnyFlag(SpellCastTargetFlags.String))
                packet.WriteCString(target.Name);
        }
        public void SendCastRequestFailed(ClientCastRequest castRequest, bool isPet)
        {
            if (!castRequest.HasStarted)
            {
                SpellPrepare prepare2 = new SpellPrepare();
                prepare2.ClientCastID = castRequest.ClientGUID;
                prepare2.ServerCastID = castRequest.ServerGUID;
                SendPacket(prepare2);
            }

            if (isPet)
            {
                PetCastFailed failed = new();
                failed.SpellID = castRequest.SpellId;
                failed.Reason = (uint)SpellCastResultClassic.SpellInProgress;
                failed.CastID = castRequest.ServerGUID;
                SendPacket(failed);
            }
            else
            {
                CastFailed failed = new();
                failed.SpellID = castRequest.SpellId;
                failed.SpellXSpellVisualID = castRequest.SpellXSpellVisualId;
                failed.Reason = (uint)SpellCastResultClassic.SpellInProgress;
                failed.CastID = castRequest.ServerGUID;
                SendPacket(failed);
            }    
        }
        [PacketHandler(Opcode.CMSG_CAST_SPELL)]
        void HandleCastSpell(CastSpell cast)
        {
            const int OpeningSpellId = 3365;
            const int AttackingSpellId = 8386;
            const sbyte GameObjectTypeGoober = 10;

            if (cast.Cast.SpellID == OpeningSpellId &&
                cast.Cast.Target.Flags.HasAnyFlag(SpellCastTargetFlags.GameObject) &&
                !cast.Cast.Target.Unit.IsEmpty() &&
                GetSession().GameState.GameObjectTypes.TryGetValue(cast.Cast.Target.Unit, out sbyte goType) &&
                goType == GameObjectTypeGoober
                )
            {
                // Store the pending cast info for when server responds
                GetSession().GameState.PendingGameObjectCast = new PendingGameObjectCast
                {
                    ClientCastGUID = cast.Cast.CastID,
                    SpellXSpellVisualId = cast.Cast.SpellXSpellVisualID,
                    TargetGUID = cast.Cast.Target.Unit
                };
                WorldPacket packet2 = new WorldPacket(Opcode.CMSG_CAST_SPELL);
                packet2.WriteUInt8(1); // cast count
                packet2.WriteUInt32(AttackingSpellId); // Attacking instead of Opening!
                packet2.WriteUInt8(0); // cast flags
                packet2.WriteUInt32((uint)SpellCastTargetFlags.GameObject); // target flags
                packet2.WritePackedGuid(cast.Cast.Target.Unit.To64(GetSession().GameState)); // target GUID
                SendPacketToServer(packet2);
                return;
            }

            // Artificial lag is needed for spell packets,
            // or spells will bug out and glow if spammed.
            if (Settings.ServerSpellDelay > 0)
                Thread.Sleep(Settings.ServerSpellDelay);

            if (GameData.NextMeleeSpells.Contains(cast.Cast.SpellID) ||
                GameData.AutoRepeatSpells.Contains(cast.Cast.SpellID))
            {
                ClientCastRequest castRequest = new ClientCastRequest();
                castRequest.Timestamp = Environment.TickCount;
                castRequest.SpellId = cast.Cast.SpellID;
                castRequest.SpellXSpellVisualId = cast.Cast.SpellXSpellVisualID;
                castRequest.ClientGUID = cast.Cast.CastID;

                if (GetSession().GameState.CurrentClientSpecialCast != null)
                {
                    castRequest.ServerGUID = WowGuid128.Create(HighGuidType703.Cast, SpellCastSource.Normal, (uint)GetSession().GameState.CurrentMapId, cast.Cast.SpellID, 10000 + cast.Cast.CastID.GetCounter());
                    SendCastRequestFailed(castRequest, false);
                    return;
                }
                else
                {
                    castRequest.ServerGUID = WowGuid128.Create(HighGuidType703.Cast, SpellCastSource.Normal, (uint)GetSession().GameState.CurrentMapId, cast.Cast.SpellID, cast.Cast.SpellID + GetSession().GameState.CurrentPlayerGuid.GetCounter());

                    SpellPrepare prepare = new SpellPrepare();
                    prepare.ClientCastID = cast.Cast.CastID;
                    prepare.ServerCastID = castRequest.ServerGUID;
                    SendPacket(prepare);

                    GetSession().GameState.CurrentClientSpecialCast = castRequest;
                } 
            }
            else
            {
                ClientCastRequest castRequest = new ClientCastRequest();
                castRequest.Timestamp = Environment.TickCount;
                castRequest.SpellId = cast.Cast.SpellID;
                castRequest.SpellXSpellVisualId = cast.Cast.SpellXSpellVisualID;
                castRequest.ClientGUID = cast.Cast.CastID;
                castRequest.ServerGUID = WowGuid128.Create(HighGuidType703.Cast, SpellCastSource.Normal, (uint)GetSession().GameState.CurrentMapId, cast.Cast.SpellID, 10000 + cast.Cast.CastID.GetCounter());

                if (GetSession().GameState.CurrentClientNormalCast != null)
                {
                    if (GetSession().GameState.CurrentClientNormalCast.HasStarted)
                    {
                        SendCastRequestFailed(castRequest, false);
                    }
                    else
                    {
                        // Sometimes we dont clear the CurrentCast when we dont get the correct SMSG_SPELL_GO
                        if (GetSession().GameState.CurrentClientNormalCast.Timestamp + PendingCastTimeoutMs < castRequest.Timestamp)
                        {
                            Log.Print(LogType.Warn, $"Clearing CurrentClientNormalCast because of 10 sec timeout! (oldSpell:{GetSession().GameState.CurrentClientNormalCast.SpellId} newSpell:{castRequest.SpellId})");
                            Log.Print(LogType.Warn, "Are you playing on a server with another patch?");
                            SendCastRequestFailed(GetSession().GameState.CurrentClientNormalCast, false);
                            GetSession().GameState.CurrentClientNormalCast = null;
                            foreach (var pending in GetSession().GameState.PendingClientCasts)
                                SendCastRequestFailed(pending, false);
                            GetSession().GameState.PendingClientCasts.Clear();
                            SendCastRequestFailed(castRequest, false);
                        }
                        else
                            GetSession().GameState.PendingClientCasts.Add(castRequest);
                    }
                    return;
                }

                GetSession().GameState.CurrentClientNormalCast = castRequest;
            }

            SpellCastTargetFlags targetFlags = ConvertSpellTargetFlags(cast.Cast.Target);

            WorldPacket packet = new WorldPacket(Opcode.CMSG_CAST_SPELL);
            packet.WriteUInt8(0); // cast count
            packet.WriteUInt32(cast.Cast.SpellID);
            packet.WriteUInt8((byte)cast.Cast.SendCastFlags);
            WriteSpellTargets(cast.Cast.Target, targetFlags, packet);
            SendPacketToServer(packet);
        }
        [PacketHandler(Opcode.CMSG_PET_CAST_SPELL)]
        void HandlePetCastSpell(PetCastSpell cast)
        {
            // Artificial lag is needed for spell packets,
            // or spells will bug out and glow if spammed.
            if (Settings.ServerSpellDelay > 0)
                Thread.Sleep(Settings.ServerSpellDelay);

            ClientCastRequest castRequest = new ClientCastRequest();
            castRequest.Timestamp = Environment.TickCount;
            castRequest.SpellId = cast.Cast.SpellID;
            castRequest.SpellXSpellVisualId = cast.Cast.SpellXSpellVisualID;
            castRequest.ClientGUID = cast.Cast.CastID;
            castRequest.ServerGUID = WowGuid128.Create(HighGuidType703.Cast, SpellCastSource.Normal, (uint)GetSession().GameState.CurrentMapId, cast.Cast.SpellID, 10000 + cast.Cast.CastID.GetCounter());
            castRequest.MissilePitch = cast.Cast.MissileTrajectory.Pitch;
            castRequest.MissileSpeed = cast.Cast.MissileTrajectory.Speed;
            castRequest.PetGUID = cast.PetGUID;

            if (GetSession().GameState.CurrentClientPetCast != null)
            {
                if (GetSession().GameState.CurrentClientPetCast.HasStarted)
                {
                    SendCastRequestFailed(castRequest, true);
                }
                else
                {
                    if (GetSession().GameState.CurrentClientPetCast.Timestamp + PendingCastTimeoutMs < castRequest.Timestamp)
                    {
                        Log.Print(LogType.Warn, $"Clearing CurrentClientPetCast because of 10 sec timeout! (oldSpell:{GetSession().GameState.CurrentClientPetCast.SpellId} newSpell:{castRequest.SpellId})");
                        SendCastRequestFailed(GetSession().GameState.CurrentClientPetCast, true);
                        GetSession().GameState.CurrentClientPetCast = null;
                        foreach (var pending in GetSession().GameState.PendingClientPetCasts)
                            SendCastRequestFailed(pending, true);
                        GetSession().GameState.PendingClientPetCasts.Clear();
                        SendCastRequestFailed(castRequest, true);
                    }
                    else
                        GetSession().GameState.PendingClientPetCasts.Add(castRequest);
                }
                return;
            }

            GetSession().GameState.CurrentClientPetCast = castRequest;

            SpellCastTargetFlags targetFlags = ConvertSpellTargetFlags(cast.Cast.Target);

            // Calculate legacy cast flags - only set HasTrajectory (0x02) if we have trajectory data
            byte legacyCastFlags = 0;
            bool hasTrajectory = cast.Cast.MissileTrajectory.Pitch != 0 || cast.Cast.MissileTrajectory.Speed != 0;
            if (hasTrajectory)
                legacyCastFlags |= (byte)CastFlag.HasTrajectory;

            WorldPacket packet = new WorldPacket(Opcode.CMSG_PET_CAST_SPELL);
            packet.WriteGuid(cast.PetGUID.To64(GetSession().GameState));
            packet.WriteUInt8(0); // cast count
            packet.WriteUInt32(cast.Cast.SpellID);
            packet.WriteUInt8(legacyCastFlags);
            WriteSpellTargets(cast.Cast.Target, targetFlags, packet);

            if (hasTrajectory)
            {
                packet.WriteFloat(cast.Cast.MissileTrajectory.Pitch);
                packet.WriteFloat(cast.Cast.MissileTrajectory.Speed);

                if (cast.Cast.MoveUpdate != null)
                {
                    packet.WriteUInt8(1); // hasMovementData = true
                    packet.WriteUInt32(LegacyVersion.GetCurrentOpcode(Opcode.MSG_MOVE_STOP));
                    packet.WritePackedGuid(cast.PetGUID.To64(GetSession().GameState));
                    cast.Cast.MoveUpdate.WriteMovementInfoLegacy(packet, GetSession().GameState);
                }
                else
                {
                    packet.WriteUInt8(0); // hasMovementData = false
                }
            }

            SendPacketToServer(packet);
        }
        [PacketHandler(Opcode.CMSG_USE_ITEM)]
        void HandleUseItem(UseItem use)
        {


            byte containerSlot = use.PackSlot != Enums.Modern.InventorySlots.Bag0 ? ModernVersion.AdjustInventorySlot(use.PackSlot) : use.PackSlot;
            byte slot = use.PackSlot == Enums.Modern.InventorySlots.Bag0 ? ModernVersion.AdjustInventorySlot(use.Slot) : use.Slot;



            // Artificial lag is needed for spell packets,
            // or spells will bug out and glow if spammed.
            if (Settings.ServerSpellDelay > 0)
                Thread.Sleep(Settings.ServerSpellDelay);

            ClientCastRequest castRequest = new ClientCastRequest();
            castRequest.Timestamp = Environment.TickCount;
            castRequest.SpellId = use.Cast.SpellID;
            castRequest.SpellXSpellVisualId = use.Cast.SpellXSpellVisualID;
            castRequest.ClientGUID = use.Cast.CastID;
            castRequest.ServerGUID = WowGuid128.Create(HighGuidType703.Cast, SpellCastSource.Normal, (uint)GetSession().GameState.CurrentMapId, use.Cast.SpellID, 10000 + use.Cast.CastID.GetCounter());
            castRequest.ItemGUID = use.CastItem;

            if (GetSession().GameState.CurrentClientNormalCast != null)
            {
                if (GetSession().GameState.CurrentClientNormalCast.HasStarted)
                {
                    SendCastRequestFailed(castRequest, false);
                }
                else
                {
                    // Sometimes we dont clear the CurrentCast when we dont get the correct SMSG_SPELL_GO
                    if (GetSession().GameState.CurrentClientNormalCast.Timestamp + PendingCastTimeoutMs < castRequest.Timestamp)
                    {
                        Log.Print(LogType.Warn, $"Clearing CurrentClientNormalCast because of 10 sec timeout! (oldSpell:{GetSession().GameState.CurrentClientNormalCast.SpellId} newSpell:{castRequest.SpellId})");
                        SendCastRequestFailed(GetSession().GameState.CurrentClientNormalCast, false);
                        GetSession().GameState.CurrentClientNormalCast = null;
                        foreach (var pending in GetSession().GameState.PendingClientCasts)
                            SendCastRequestFailed(pending, false);
                        GetSession().GameState.PendingClientCasts.Clear();
                        SendCastRequestFailed(castRequest, false);
                    }
                    else
                        GetSession().GameState.PendingClientCasts.Add(castRequest);
                }
                return;
            }

            GetSession().GameState.CurrentClientNormalCast = castRequest;

            WorldPacket packet = new WorldPacket(Opcode.CMSG_USE_ITEM);

            packet.WriteUInt8(containerSlot);  // Bag
            packet.WriteUInt8(slot);           // Slot
            packet.WriteUInt8(0);                                           // Cast Count
            packet.WriteUInt32(use.Cast.SpellID);                           // Spell ID
            packet.WriteGuid(use.CastItem.To64(GetSession().GameState));    // Item GUID
            if (use.Cast.Misc != null && use.Cast.Misc.Length > 0)
            {
                packet.WriteUInt32(use.Cast.Misc[0]);                                          // Glyph Index

            }
            else
            {
                packet.WriteUInt32(0);                                          // Glyph Index
            }
            packet.WriteUInt8(0);                                           // Cast Flags

            SpellCastTargetFlags targetFlags = ConvertSpellTargetFlags(use.Cast.Target);
            WriteSpellTargets(use.Cast.Target, targetFlags, packet);
            SendPacketToServer(packet);
        }
        [PacketHandler(Opcode.CMSG_CANCEL_CAST)]
        void HandleCancelCast(CancelCast cast)
        {
            // Artificial lag is needed for spell packets,
            // or spells will bug out and glow if spammed.
            if (Settings.ServerSpellDelay > 0)
                Thread.Sleep(Settings.ServerSpellDelay);

            WorldPacket packet = new WorldPacket(Opcode.CMSG_CANCEL_CAST);
            packet.WriteUInt8(0);
            packet.WriteUInt32(cast.SpellID);
            SendPacketToServer(packet);
        }
        [PacketHandler(Opcode.CMSG_CANCEL_CHANNELLING)]
        void HandleCancelChannelling(CancelChannelling cast)
        {
            // Artificial lag is needed for spell packets,
            // or spells will bug out and glow if spammed.
            if (Settings.ServerSpellDelay > 0)
                Thread.Sleep(Settings.ServerSpellDelay);

            WorldPacket packet = new WorldPacket(Opcode.CMSG_CANCEL_CHANNELLING);
            packet.WriteInt32(cast.SpellID);
            SendPacketToServer(packet);
        }
        [PacketHandler(Opcode.CMSG_CANCEL_AUTO_REPEAT_SPELL)]
        void HandleCancelAutoRepeatSpell(CancelAutoRepeatSpell spell)
        {
            // Artificial lag is needed for spell packets,
            // or spells will bug out and glow if spammed.
            if (Settings.ServerSpellDelay > 0)
                Thread.Sleep(Settings.ServerSpellDelay);

            WorldPacket packet = new WorldPacket(Opcode.CMSG_CANCEL_AUTO_REPEAT_SPELL);
            SendPacketToServer(packet);
        }
        [PacketHandler(Opcode.CMSG_CANCEL_AURA)]
        void HandleCancelAura(CancelAura aura)
        {
            WorldPacket packet = new WorldPacket(Opcode.CMSG_CANCEL_AURA);
            packet.WriteUInt32(aura.SpellID);
            SendPacketToServer(packet);
        }
        [PacketHandler(Opcode.CMSG_CANCEL_MOUNT_AURA)]
        void HandleCancelMountAura(EmptyClientPacket cancel)
        {
            WorldPacket packet = new WorldPacket(Opcode.CMSG_CANCEL_MOUNT_AURA);
            SendPacketToServer(packet);
        }
        [PacketHandler(Opcode.CMSG_LEARN_TALENT)]
        void HandleLearnTalent(LearnTalent talent)
        {
            WorldPacket packet = new WorldPacket(Opcode.CMSG_LEARN_TALENT);
            packet.WriteUInt32(talent.TalentID);
            packet.WriteUInt32(talent.Rank);
            SendPacketToServer(packet);
        }
        [PacketHandler(Opcode.CMSG_LEARN_PREVIEW_TALENTS)]
        void HandleLearnPreviewTalents(LearnPreviewTalents preview)
        {
            WorldPacket packet = new WorldPacket(Opcode.CMSG_LEARN_PREVIEW_TALENTS);
            packet.WriteInt32(preview.Talents.Count);
            foreach (var talent in preview.Talents)
            {
                packet.WriteUInt32(talent.TalentID);
                packet.WriteUInt32(talent.Rank);
            }
            SendPacketToServer(packet);
        }
        [PacketHandler(Opcode.CMSG_LEARN_PREVIEW_TALENTS_PET)]
        void HandleLearnPreviewTalentsPet(LearnPreviewTalentsPet preview)
        {
            WorldPacket packet = new WorldPacket(Opcode.CMSG_LEARN_PREVIEW_TALENTS_PET);
            packet.WriteGuid(preview.PetGUID.To64(GetSession().GameState));
            packet.WriteInt32(preview.Talents.Count);
            foreach (var talent in preview.Talents)
            {
                packet.WriteUInt32(talent.TalentID);
                packet.WriteUInt32(talent.Rank);
            }
            SendPacketToServer(packet);
        }
        [PacketHandler(Opcode.CMSG_RESURRECT_RESPONSE)]
        void HandleResurrectResponse(ResurrectResponse revive)
        {
            WorldPacket packet = new WorldPacket(Opcode.CMSG_RESURRECT_RESPONSE);
            packet.WriteGuid(revive.CasterGUID.To64(GetSession().GameState));
            packet.WriteUInt8((byte)(revive.Response != 0 ? 0 : 1));
            SendPacketToServer(packet);
        }
        [PacketHandler(Opcode.CMSG_SELF_RES)]
        void HandleSelfRes(SelfRes revive)
        {
            WorldPacket packet = new WorldPacket(Opcode.CMSG_SELF_RES);
            SendPacketToServer(packet);
        }

        [PacketHandler(Opcode.CMSG_TOTEM_DESTROYED)]
        void HandleTotemDestroyed(TotemDestroyed totem)
        {

            WorldPacket packet = new WorldPacket(Opcode.CMSG_TOTEM_DESTROYED);
            packet.WriteUInt8(totem.Slot);
            SendPacketToServer(packet);
        }

        [PacketHandler(Opcode.CMSG_SPELL_CLICK)]
        void HandleSpellClick(SpellClick spellClick)
        {
            WorldPacket packet = new WorldPacket(Opcode.CMSG_SPELL_CLICK);
            packet.WriteGuid(spellClick.SpellClickUnitGuid.To64(GetSession().GameState));
            SendPacketToServer(packet);
        }
    }
}

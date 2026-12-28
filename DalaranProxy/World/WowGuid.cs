using System;
using Framework;
using DalaranProxy.World.Enums;
using Framework.Logging;

namespace DalaranProxy.World
{
    public abstract class WowGuid
    {
        public ulong Low { get; protected set; }
        public HighGuid HighGuid { get; set; }
        public ulong High { get; protected set; }

        public abstract bool HasEntry();

        public abstract ulong GetCounter();
        public ulong GetLowValue() => Low;
        public abstract uint GetEntry();

        public HighGuidType GetHighType()
        {
            return HighGuid.GetHighGuidType();
        }
        public ulong GetHighValue() => High;

        public ObjectType GetObjectType()
        {

            switch (GetHighType())
            {
                case HighGuidType.Player:
                    return ObjectType.Player;
                case HighGuidType.DynamicObject:
                    return ObjectType.DynamicObject;
                case HighGuidType.Corpse:
                    return ObjectType.Corpse;
                case HighGuidType.Item:
                    return ObjectType.Item;
                case HighGuidType.GameObject:
                case HighGuidType.Transport:
                case HighGuidType.MOTransport:
                    return ObjectType.GameObject;
                case HighGuidType.Vehicle:
                case HighGuidType.Creature:
                case HighGuidType.Pet:
                    return ObjectType.Unit;
                case HighGuidType.AreaTrigger:
                    return ObjectType.AreaTrigger;
                default:
                    return ObjectType.Object;
            }
        }

        public bool IsWorldObject()
        {
            switch (GetHighType())
            {
                case HighGuidType.Player:
                case HighGuidType.Transport:
                case HighGuidType.MOTransport:
                case HighGuidType.Creature:
                case HighGuidType.Vehicle:
                case HighGuidType.Pet:
                case HighGuidType.GameObject:
                case HighGuidType.DynamicObject:
                case HighGuidType.Corpse:
                    return true;
            }
            return false;
        }

        public bool IsTransport()
        {
            switch (GetHighType())
            {
                case HighGuidType.Transport:
                case HighGuidType.MOTransport:
                    return true;
            }
            return false;
        }

        public bool IsPlayer()
        {
            switch (GetObjectType())
            {
                case ObjectType.Player:
                case ObjectType.ActivePlayer:
                    return true;
            }
            return false;
        }

        public bool IsCreature()
        {
            return GetObjectType() == ObjectType.Unit;
        }

        public bool IsItem()
        {
            switch (GetObjectType())
            {
                case ObjectType.Item:
                case ObjectType.Container:
                    return true;
            }
            return false;
        }

        public static WowGuid64 ConvertUniqGuid(WowGuid128 guid)
        {
            switch ((UniqGuid)guid.GetLowValue())
            {
                case UniqGuid.SpellTargetTradeItem:
                    return new WowGuid64((ulong)TradeSlots.NonTraded);
            }
            return WowGuid64.Empty;
        }

        public static bool operator ==(WowGuid first, WowGuid other)
        {
            if (ReferenceEquals(first, other))
                return true;

            if (((object)first == null) || ((object)other == null))
                return false;

            return first.Equals(other);
        }

        public static bool operator !=(WowGuid first, WowGuid other)
        {
            return !(first == other);
        }

        public override bool Equals(object obj)
        {
            return obj is WowGuid && Equals((WowGuid)obj);
        }

        public bool Equals(WowGuid other)
        {
            return other.Low == Low && other.High == High;
        }

        public override int GetHashCode()
        {
            return new { Low, High }.GetHashCode();
        }

        public bool IsEmpty()
        {
            return High == 0 && Low == 0;
        }

        public abstract WowGuid64 To64(GameSessionData gameState);
        public abstract WowGuid128 To128(GameSessionData gameState);
    }

    public class WowGuid128 : WowGuid
    {
        private const ulong UNKNOWN_TMP_GUID_START = 10_000_000_000;
        private static ulong _nextUnknownTmpGuid = UNKNOWN_TMP_GUID_START;

        public static WowGuid128 Empty = new WowGuid128();
        public const int SizeAsBytes = 16;
        public const int SizeAsUint32Count = SizeAsBytes / 4;

        // High part bit layout
        private const int HighTypeShift = 58;
        private const int HighTypeMask = 0x3F;
        private const int RealmIdShift = 42;
        private const int RealmIdMask = 0x1FFF;
        private const int MapIdShift = 29;
        private const int MapIdMask = 0x1FFF;
        private const int EntryShift = 6;
        private const int EntryMask = 0x7FFFFF;
        private const int SubTypeMask = 0x3F;
        private const int TransportCounterShift = 38;
        private const int TransportCounterMask = 0xFFFFF;
        private const uint TransportEntryMask = 0xFFFFFFFF;
        // Low part bit layout
        private const int ServerIdShift = 40;
        private const int ServerIdMask = 0xFFFFFF;
        private const long CounterMask = 0xFFFFFFFFFF;

        private const int DefaultRealmId = 1;

        public WowGuid128()
        {
            Low = 0;
            High = 0;
            HighGuid = new HighGuid703((byte)((High >> HighTypeShift) & HighTypeMask));
        }
        public WowGuid128(ulong high, ulong low)
        {
            Low = low;
            High = high;
            HighGuid = new HighGuid703((byte)((High >> HighTypeShift) & HighTypeMask));
        }

        public static WowGuid128 Create(WowGuid64 guid, GameSessionData gamestate)
        {
            switch (guid.GetHighType())
            {
                case HighGuidType.Player:
                    return Create(HighGuidType703.Player, guid.GetCounter());
                case HighGuidType.Item:
                    return Create(HighGuidType703.Item, guid.GetCounter());
                case HighGuidType.Transport:
                case HighGuidType.MOTransport:
                    if (gamestate.TransportGuidMap.TryGetValue(guid, out WowGuid128 existingGuid))
                        return existingGuid;

                    var newCounter = (ulong)gamestate.TransportGuidMap.Count + 1;
                    var newGuid = TransportCreate(newCounter, 0);
                    gamestate.TransportGuidMap[guid] = newGuid;
                    gamestate.TransportGuidMapReverse[newGuid] = guid;
                    return newGuid;
                case HighGuidType.RaidGroup:
                    return Create(HighGuidType703.RaidGroup, guid.GetCounter());
                case HighGuidType.GameObject:
                    return Create(HighGuidType703.GameObject, (uint)gamestate.CurrentMapId, guid.GetEntry(), guid.GetCounter());
                case HighGuidType.Creature:
                    return Create(HighGuidType703.Creature, (uint)gamestate.CurrentMapId, guid.GetEntry(), guid.GetCounter());
                case HighGuidType.Pet:
                    return Create(HighGuidType703.Pet, 0, guid.GetEntry(), guid.GetCounter());
                case HighGuidType.Vehicle:
                    return Create(HighGuidType703.Vehicle, 0, guid.GetEntry(), guid.GetCounter());
                case HighGuidType.DynamicObject:
                    return Create(HighGuidType703.DynamicObject, 0, guid.GetEntry(), guid.GetCounter());
                case HighGuidType.Corpse:
                    return Create(HighGuidType703.Corpse, 0, guid.GetEntry(), guid.GetCounter());
            }
            return WowGuid128.Empty;
        }
        public static WowGuid128 Create(HighGuidType703 type, ulong counter)
        {
            switch (type)
            {
                case HighGuidType703.Uniq:
                case HighGuidType703.Party:
                case HighGuidType703.WowAccount:
                case HighGuidType703.BNetAccount:
                case HighGuidType703.GMTask:
                case HighGuidType703.RaidGroup:
                case HighGuidType703.Spell:
                case HighGuidType703.Mail:
                case HighGuidType703.UserRouter:
                case HighGuidType703.PVPQueueGroup:
                case HighGuidType703.UserClient:
                case HighGuidType703.UniqUserClient:
                case HighGuidType703.BattlePet:
                case HighGuidType703.CommerceObj:
                case HighGuidType703.ClientSession:
                case HighGuidType703.ArenaTeam:
                    return GlobalCreate(type, counter);
                case HighGuidType703.Player:
                case HighGuidType703.Item:   // This is not exactly correct, there are 2 more unknown parts in highguid: (high >> 10 & 0xFF), (high >> 18 & 0xFFFFFF)
                case HighGuidType703.Guild:
                case HighGuidType703.Transport:
                    return RealmSpecificCreate(type, counter);
                default:
                    Log.Print(LogType.Error, $"This guid type cannot be constructed using Create(HighGuid: {type} ulong counter).");
                    break;
            }
            return WowGuid128.Empty;
        }
        public static WowGuid128 Create(HighGuidType703 type, uint mapId, uint entry, ulong counter)
        {
            return MapSpecificCreate(type, 0, (ushort)mapId, 0, entry, counter);
        }
        public static WowGuid128 Create(HighGuidType703 type, World.Enums.SpellCastSource subType, uint mapId, uint entry, ulong counter)
        {
            return MapSpecificCreate(type, (byte)subType, (ushort)mapId, 0, entry, counter);
        }
        public static WowGuid128 CreateLootGuid(HighGuidTypeLegacy type, uint entry, ulong counter)
        {
            return MapSpecificCreate(HighGuidType703.LootObject, 0, 0, (uint)type, entry, counter);
        }

        public static WowGuid128 CreateUnknownPlayerGuid()
        {
            return Create(HighGuidType703.Player, _nextUnknownTmpGuid++);
        }

        public static bool IsUnknownPlayerGuid(WowGuid128 playerGuid)
        {
            return playerGuid.IsPlayer() && playerGuid.GetCounter() >= UNKNOWN_TMP_GUID_START;
        }

        static WowGuid128 GlobalCreate(HighGuidType703 type, ulong counter)
        {
            return new WowGuid128((ulong)type << HighTypeShift, counter);
        }
        static WowGuid128 TransportCreate(ulong counter, uint entry)
        {
            return new WowGuid128((ulong)HighGuidType703.Transport << HighTypeShift | (counter << TransportCounterShift) | entry, 0);
        }
        static WowGuid128 RealmSpecificCreate(HighGuidType703 type, ulong counter)
        {
            if (type == HighGuidType703.Transport)
                return new WowGuid128((ulong)type << HighTypeShift | (counter << TransportCounterShift), 0);
            else
                return new WowGuid128((ulong)type << HighTypeShift | (ulong)DefaultRealmId << RealmIdShift, counter);
        }
        static WowGuid128 MapSpecificCreate(HighGuidType703 type, byte subType, ushort mapId, uint serverId, uint entry, ulong counter)
        {
            return new WowGuid128((((ulong)type << HighTypeShift) | ((ulong)(DefaultRealmId & RealmIdMask) << RealmIdShift) | ((ulong)(mapId & MapIdMask) << MapIdShift) | ((ulong)(entry & EntryMask) << EntryShift) | ((ulong)subType & SubTypeMask)),
                (((ulong)(serverId & ServerIdMask) << ServerIdShift) | (counter & CounterMask)));
        }

        public override bool HasEntry()
        {
            switch (GetHighType())
            {
                case HighGuidType.Creature:
                case HighGuidType.GameObject:
                case HighGuidType.Pet:
                case HighGuidType.Vehicle:
                case HighGuidType.AreaTrigger:
                    return true;
                default:
                    return false;
            }
        }

        public byte GetSubType() // move to base?
        {
            return (byte)(High & SubTypeMask);
        }

        public ushort GetRealmId() // move to base?
        {
            return (ushort)((High >> RealmIdShift) & RealmIdMask);
        }

        public uint GetServerId() // move to base?
        {
            return (uint)((Low >> ServerIdShift) & ServerIdMask);
        }

        public ushort GetMapId() // move to base?
        {
            return (ushort)((High >> MapIdShift) & MapIdMask);
        }

        public override uint GetEntry()
        {
            if (GetHighType() == HighGuidType.Transport)
                return (uint)(High & TransportEntryMask);
            else
                return (uint)((High >> EntryShift) & EntryMask); // Id
        }

        public override ulong GetCounter()
        {
            if (GetHighType() == HighGuidType.Transport)
                return (High >> TransportCounterShift) & TransportCounterMask;
            else
                return Low & CounterMask; // CreationBits
        }

        public override string ToString()
        {
            if (Low == 0 && High == 0)
                return "Full: 0x0";

            if (HasEntry())
            {
                // ReSharper disable once UseStringInterpolation
                return $"Full: 0x{High:X16}{Low:X16} {GetHighType()}/{GetSubType()} R{GetRealmId()}/S{GetServerId()} Map: {GetMapId()} Entry: {GetEntry()} Low: {GetCounter()}";
            }

            // TODO: Implement extra format for battleground, see WowGuid64.ToString()

            // ReSharper disable once UseStringInterpolation
            return $"Full: 0x{High:X16}{Low:X16} {GetHighType()}/{GetSubType()} R{GetRealmId()}/S{GetServerId()} Map: {GetMapId()} Low: {GetCounter()}";
        }

        public override WowGuid64 To64(GameSessionData gameState)
        {
            return WowGuid64.Create(this, gameState);
        }
        public override WowGuid128 To128(GameSessionData gameState)
        {
            return this;
        }
    }

    public class WowGuid64 : WowGuid
    {
        public static WowGuid64 Empty = new WowGuid64(0);

        // Bit layout
        private const int EntryShift = 24;
        private const ulong EntryMask = 0x0000000000FFFFFFul;
        private const ulong CounterMaskWithEntry = 0x0000000000FFFFFFul;
        private const ulong CounterMaskWithoutEntry = 0x00000000FFFFFFFFul;
        private const int HighTypeShift = 48;
        private const int HighTypeMask = 0x0000FFFF;

        public WowGuid64(ulong id)
        {
            Low = id;
            HighGuid = new HighGuidLegacy(GetHighGuidTypeLegacy());
        }

        public WowGuid64(HighGuidTypeLegacy hi, uint counter)
        {
            Low = counter != 0 ? (ulong)counter | ((ulong)hi << HighTypeShift) : 0;
            HighGuid = new HighGuidLegacy(GetHighGuidTypeLegacy());
        }

        public WowGuid64(HighGuidTypeLegacy hi, uint entry, uint counter)
        {
            Low = counter != 0 ? (ulong)counter | ((ulong)entry << EntryShift) | ((ulong)hi << HighTypeShift) : 0;
            HighGuid = new HighGuidLegacy(GetHighGuidTypeLegacy());
        }

        public static WowGuid64 Create(WowGuid128 guid, GameSessionData gameState = null)
        {
            switch (guid.GetHighType())
            {
                case HighGuidType.Uniq:
                    return ConvertUniqGuid(guid);
                case HighGuidType.Player:
                    return new WowGuid64(HighGuidTypeLegacy.Player, (uint)guid.GetCounter());
                case HighGuidType.Item:
                    return new WowGuid64(HighGuidTypeLegacy.Item, (uint)guid.GetCounter());
                case HighGuidType.Transport:
                    if (gameState != null)
                    {
                        if (gameState.TransportGuidMapReverse.TryGetValue(guid, out WowGuid64 legacyGuid))
                            return legacyGuid;
                    }
                    Log.Print(LogType.Debug, $"Failed to find WowGuid {guid}");
                    break;
                case HighGuidType.RaidGroup:
                    return new WowGuid64(HighGuidTypeLegacy.Group, (uint)guid.GetCounter());
                case HighGuidType.GameObject:
                    return new WowGuid64(HighGuidTypeLegacy.GameObject, guid.GetEntry(), (uint)guid.GetCounter());
                case HighGuidType.Creature:
                    return new WowGuid64(HighGuidTypeLegacy.Creature, guid.GetEntry(), (uint)guid.GetCounter());
                case HighGuidType.Pet:
                    return new WowGuid64(HighGuidTypeLegacy.Pet, guid.GetEntry(), (uint)guid.GetCounter());
                case HighGuidType.Vehicle:
                    return new WowGuid64(HighGuidTypeLegacy.Vehicle, guid.GetEntry(), (uint)guid.GetCounter());
                case HighGuidType.DynamicObject:
                    return new WowGuid64(HighGuidTypeLegacy.DynamicObject, guid.GetEntry(), (uint)guid.GetCounter());
                case HighGuidType.Corpse:
                    return new WowGuid64(HighGuidTypeLegacy.Corpse, guid.GetEntry(), (uint)guid.GetCounter());
                case HighGuidType.LootObject:
                    return new WowGuid64((HighGuidTypeLegacy)guid.GetServerId(), guid.GetEntry(), (uint)guid.GetCounter());
            }
            return WowGuid64.Empty;
        }

        public override bool HasEntry()
        {
            switch (GetHighType())
            {
                case HighGuidType.Item:
                case HighGuidType.Player:
                case HighGuidType.DynamicObject:
                case HighGuidType.Corpse:
                case HighGuidType.MOTransport:
                case HighGuidType.RaidGroup:
                    return false;
                case HighGuidType.GameObject:
                case HighGuidType.Transport:
                case HighGuidType.Creature:
                case HighGuidType.Pet:
                default:
                    return true;
            }
        }

        public override ulong GetCounter()
        {
            return HasEntry()
                ? (uint)(Low & CounterMaskWithEntry)
                : (uint)(Low & CounterMaskWithoutEntry);
        }

        public override uint GetEntry()
        {
            if (!HasEntry())
                return 0;

            return (uint)((Low >> EntryShift) & EntryMask);
        }

        public HighGuidTypeLegacy GetHighGuidTypeLegacy()
        {
            if (Low == 0)
                return HighGuidTypeLegacy.None;

            return (HighGuidTypeLegacy)((Low >> HighTypeShift) & HighTypeMask);
        }

        public override string ToString()
        {
            if (Low == 0)
                return "0x0";

            // If our guid has an entry and it is an unit or a GO, print its
            // name next to the entry (from a database, if enabled)
            if (HasEntry())
            {
                return "Full: 0x" + Low.ToString("X8") + " Type: " + GetHighType()
                    + " Entry: " + GetEntry() + " Low: " + GetCounter();
            }

            return "Full: 0x" + Low.ToString("X8") + " Type: " + GetHighType()
                + " Low: " + GetCounter();
        }

        public override WowGuid64 To64(GameSessionData gameState)
        {
            return this;
        }
        public override WowGuid128 To128(GameSessionData gameState)
        {
            return WowGuid128.Create(this, gameState);
        }

        public WowGuid128 To128AsRaidGroup(GameSessionData gameState)
        {
            return WowGuid128.Create(HighGuidType703.RaidGroup, GetCounter());
        }

        public WowGuid128 To128AsParty(GameSessionData gameState)
        {
            return WowGuid128.Create(HighGuidType703.Party, GetCounter());
        }

        public WowGuid128 ToLootGuid()
        {
            return WowGuid128.CreateLootGuid(GetHighGuidTypeLegacy(), GetEntry(), GetCounter());
        }
    }
}

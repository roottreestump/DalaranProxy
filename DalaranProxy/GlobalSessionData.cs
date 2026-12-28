using System;
using Framework.Logging;
using DalaranProxy.Auth;
using DalaranProxy.Enums;
using DalaranProxy.World;
using DalaranProxy.World.Client;
using DalaranProxy.World.Enums;
using DalaranProxy.World.Objects;
using DalaranProxy.World.Server;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text;
using Framework.GameMath;
using Framework.Realm;
using DalaranProxy.World.Server.Packets;
using ArenaTeamInspectData = DalaranProxy.World.Server.Packets.ArenaTeamInspectData;

namespace DalaranProxy
{
    public class PlayerCache
    {
        public string? Name;
        public Race RaceId = Race.None;
        public Class ClassId = Class.None;
        public Gender SexId = Gender.None;
        public byte Level = 0;
    }

    public class OwnCharacterInfo : PlayerCache
    {
        public WowGuid128 AccountId;
        public WowGuid128 CharacterGuid;
        public Realm Realm;
        public ulong LastLoginUnixSec;
    }

    public class TradeSession
    {
        public static uint GlobalTradeIdCounter; // Fallback for pre 2.0.0 servers
        public uint TradeId;

        public WowGuid128 Partner;
        public WowGuid128 PartnerAccount;

        public uint ClientStateIndex = 1; // incremented for every update on our side
        public uint ServerStateIndex = 1; // incremented by any trade action
    }

    public class GameSessionData
    {
        public bool HasWsgHordeFlagCarrier;
        public bool HasWsgAllyFlagCarrier;
        public bool ChannelDisplayList;
        public bool ShowPlayedTime;
        public bool IsInFarSight;
        public bool IsInTaxiFlight;
        public bool IsWaitingForTaxiStart;
        public bool IsWaitingForNewWorld;
        public bool IsWaitingForWorldPortAck;
        public bool IsFirstEnterWorld;
        public bool IsConnectedToInstance;
        public Queue<ServerPacket> PendingUninstancedPackets = new(); // Here packets are queued while IsConnectedToInstance = false;
        public bool IsConnectedToRealm;
        public WorldPacket PendingLoginPacket { get; set; }
        public Queue<ServerPacket> PendingUninstancedRealmPackets = new(); // Here packets are queued while IsConnectedToRealm = false;
        public bool IsInWorld;
        public uint? CurrentMapId;
        public uint CurrentZoneId;
        public uint CurrentTaxiNode;
        public List<ulong> UsableTaxiNodes = new();
        public uint PendingTransferMapId;
        public uint LastEnteredAreaTrigger;
        public uint LastDispellSpellId;
        public string LeftChannelName = "";
        public bool IsPassingOnLoot;
        public int GroupUpdateCounter;
        public uint GroupReadyCheckResponses;
        public World.Server.Packets.PartyUpdate[] CurrentGroups = new World.Server.Packets.PartyUpdate[2];
        public bool WeWantToLeaveGroup; // Only send kick message when we didn't initiate the group-leave
        public bool IsInLfgGroup; // Dungeon Finder group: shown to the modern client as the instance group (party index 1)
        public bool IsStableListRequested; // the client asked for the stable list (its window is already open)
        public WowGuid64 CurrentStableMaster; // stable master of the last stable list
        public bool HasPetStable; // the client holds ActivePlayerData.PetStable (see ObjectUpdateBuilder)
        public List<OwnCharacterInfo> OwnCharacters = new();
        public WowGuid128 CurrentPlayerGuid;
        public WowGuid128 PlayerSummonGuid; // the player's UNIT_FIELD_SUMMON as last sent to the client
        public long CurrentPlayerCreateTime;
        public OwnCharacterInfo CurrentPlayerInfo;
        public CurrentPlayerStorage CurrentPlayerStorage;
        public uint CurrentGuildCreateTime;
        public uint CurrentGuildNumAccounts;
        public WowGuid128 CurrentInteractedWithNPC;
        public Dictionary<int, ClientGossipOption> CurrentGossipOptions = new();
        public int CurrentGossipMenuId;
        public WowGuid128 CurrentInteractedWithGO;
        public uint LastWhoRequestId;
        public WowGuid128 CurrentPetGuid;
        private const int ArenaTeamSlots = 3;
        public uint[] CurrentArenaTeamIds = new uint[ArenaTeamSlots];
        public ClientCastRequest CurrentClientNormalCast;  // regular spell casts
        public ClientCastRequest CurrentClientSpecialCast; // next melee or auto repeat spells
        public ClientCastRequest CurrentClientPetCast;
        public List<ClientCastRequest> PendingClientCasts = new List<ClientCastRequest>();
        public List<ClientCastRequest> PendingClientPetCasts = new List<ClientCastRequest>();
        public WowGuid64 LastLootTargetGuid;
        public List<int> ActionButtons = new();
        public Dictionary<WowGuid128, Dictionary<byte, int>> UnitAuraDurationUpdateTime = new();
        public Dictionary<WowGuid128, Dictionary<byte, int>> UnitAuraDurationLeft = new();
        public Dictionary<WowGuid128, Dictionary<byte, int>> UnitAuraDurationFull = new();
        public Dictionary<WowGuid128, Dictionary<byte, WowGuid128>> UnitAuraCaster = new();
        public Dictionary<WowGuid128, PlayerCache> CachedPlayers = new();
        public HashSet<WowGuid128> IgnoredPlayers = new();
        public Dictionary<WowGuid128, uint> PlayerGuildIds = new();
        public System.Threading.Mutex ObjectCacheMutex = new System.Threading.Mutex();
        public Dictionary<WowGuid128, Dictionary<int, UpdateField>> ObjectCacheLegacy = new();
        public HashSet<WowGuid128> ObjectCacheModern = new(); // objects the client knows (pet lookups)
        public Dictionary<WowGuid128, ObjectType> OriginalObjectTypes = new();
        public Dictionary<WowGuid128, uint[]> ItemGems = new();
        public Dictionary<uint, Class> CreatureClasses = new();
        public Dictionary<string, int> ChannelIds = new();
        public Dictionary<uint, uint> ItemBuyCount = new();
        public Dictionary<uint, uint> RealSpellToLearnSpell = new();
        public Dictionary<uint, ArenaTeamData> ArenaTeams = new();
        public World.Server.Packets.MailListResult PendingMailListPacket;
        public HashSet<uint> RequestedItemTextIds = new HashSet<uint>();
        public Dictionary<uint, string> ItemTexts = new Dictionary<uint, string>();
        public Dictionary<uint, uint> BattleFieldQueueTypes = new Dictionary<uint, uint>();
        public uint LastBattlefieldJoinType;
        public Dictionary<uint, long> BattleFieldQueueTimes = new Dictionary<uint, long>();
        public Dictionary<uint, byte> BattleFieldArenaTypes = new Dictionary<uint, byte>(); // queue slot -> arena type (0 = battleground)
        public Dictionary<uint, uint> DailyQuestsDone = new Dictionary<uint, uint>();
        public HashSet<WowGuid128> FlagCarrierGuids = new HashSet<WowGuid128>();
        public Dictionary<WowGuid64, ushort> ObjectSpawnCount = new Dictionary<WowGuid64, ushort>();
        public HashSet<WowGuid64> DespawnedGameObjects = new();
        public HashSet<WowGuid128> HunterPetGuids = new HashSet<WowGuid128>();
        public Dictionary<WowGuid128, Array<ArenaTeamInspectData>> PlayerArenaTeams = new Dictionary<WowGuid128, Array<ArenaTeamInspectData>>();
        public HashSet<string> AddonPrefixes = new HashSet<string>();
        public Dictionary<byte, Dictionary<byte, int>> FlatSpellMods = new Dictionary<byte, Dictionary<byte, int>>();
        public Dictionary<byte, Dictionary<byte, int>> PctSpellMods = new Dictionary<byte, Dictionary<byte, int>>();
        public Dictionary<WowGuid128, Dictionary<uint, WowGuid128>> LastAuraCasterOnTarget = new Dictionary<WowGuid128, Dictionary<uint, WowGuid128>>();
        public TradeSession? CurrentTrade = null;
        public HashSet<uint> RequestedItemHotfixes = new HashSet<uint>();
        public HashSet<uint> RequestedItemSparseHotfixes = new HashSet<uint>();
        public HashSet<int> DetectedHeirlooms = new HashSet<int>();

        public PendingGossipData PendingGossip;
        public Dictionary<WowGuid64, WowGuid128> TransportGuidMap = new();
        public Dictionary<WowGuid128, WowGuid64> TransportGuidMapReverse = new();
        public int CurrentPlayerLevel { get; set; } = 1;
        private Dictionary<WowGuid128, int> _playerLevelCache = new();
        private Dictionary<WowGuid128, WowGuid128> _itemOwnerCache = new();
        public List<int> LastLfgSlots { get; set; }
        public LfgRoles LastLfgRoles { get; set; }
        public long LfgQueueJoinTime { get; set; } = 0;
        public uint LfgDungeonMapId { get; set; } = 0;     // Map id of the LFG dungeon while in it (0 = not in an LFG dungeon)
        public uint LfgDungeonEntry { get; set; } = 0;     // Properly type-encoded ((type<<24)|id) entry of the current LFG dungeon (0 = unknown)
        public string LastPartyUpdateSignature { get; set; } = null; // Dedup SMSG_PARTY_UPDATE: AC re-sends the full group list on every map change
        public uint ClientTimeSyncValue { get; set; }      // Last received client ticks
        public DateTime ClientTimeSyncMoment { get; set; } // When we received it
        public PendingGameObjectCast PendingGameObjectCast;
        public HashSet<WowGuid128> DestroyedGameObjects = new();
        public Dictionary<WowGuid128, sbyte> GameObjectTypes = new();

        // The client runs all MO_transports on one shared clock. Without OverrideTransportServerTime,
        // every transport create re-calibrates it, so a create processed late shifts all transports.
        // We compute the offset ourselves from the server's path clock and the client's clock.
        // Values are modulo 2^32 ms, relative to Environment.TickCount.
        public uint? TransportClockOffset;        // server path clock - TickCount (largest = least delayed sample)
        public uint? ClientClockOffset;           // client clock - TickCount, from CMSG_TIME_SYNC_RESPONSE
        public bool IsActiveMoverReady;           // CMSG_MOVE_INIT_ACTIVE_MOVER_COMPLETE seen: the active player exists
        public uint? AppliedTransportServerTime;  // value currently set on the client, null = override not active
        public uint LastLocalFlags;               // last LocalFlags of the active player, without the override bit

        // Returns true if the estimate of the server path clock changed.
        public bool SampleTransportClock(uint pathTimer)
        {
            return SampleClockOffset(ref TransportClockOffset, pathTimer);
        }

        // Returns true if the estimate of the client clock changed. The client's Ticks in
        // CMSG_MOVE_INIT_ACTIVE_MOVER_COMPLETE are not used: they lag its clock by up to a second.
        public bool SampleClientClock(uint clientTime)
        {
            return SampleClockOffset(ref ClientClockOffset, clientTime);
        }

        private static bool SampleClockOffset(ref uint? offset, uint remoteTime)
        {
            const int ClockRestartJumpMs = 60000;
            uint sample = unchecked(remoteTime - (uint)Environment.TickCount);
            if (offset != null)
            {
                int diff = unchecked((int)(sample - offset.Value));
                // Delivery delay only ever makes a sample late, so keep the largest one.
                // A big jump back means the remote clock restarted.
                if (diff <= 0 && diff > -ClockRestartJumpMs)
                    return false;
            }
            offset = sample;
            return true;
        }

        public uint GetTransportClockNow()
        {
            return unchecked((uint)Environment.TickCount + TransportClockOffset.GetValueOrDefault());
        }

        private GameSessionData()
        {

        }

        public static GameSessionData CreateNewGameSessionData(GlobalSessionData globalSession)
        {
            var self = new GameSessionData();
            self.CurrentPlayerStorage = new CurrentPlayerStorage(globalSession);
            self.IsConnectedToRealm = globalSession.RealmSocket != null;
            return self;
        }

        public uint GetCurrentGroupSize()
        {
            var group = GetCurrentGroup();
            if (group == null)
                return 0;

            // Don't count self.
            return (uint)(group.PlayerList.Count > 1 ? group.PlayerList.Count - 1 : 0);
        }
        public WowGuid128 GetCurrentGroupLeader()
        {
            var group = GetCurrentGroup();
            if (group == null)
                return WowGuid128.Empty;

            return group.LeaderGUID;
        }
        public LootMethod GetCurrentLootMethod()
        {
            var group = GetCurrentGroup();
            if (group == null)
                return LootMethod.FreeForAll;

            return group.LootSettings.Method;
        }
        public WowGuid128 GetCurrentGroupGuid()
        {
            var group = GetCurrentGroup();
            if (group == null)
                return WowGuid128.Empty;

            return group.PartyGUID;
        }
        public World.Server.Packets.PartyUpdate GetCurrentGroup()
        {
            return CurrentGroups[GetCurrentPartyIndex()];
        }
        public sbyte GetCurrentPartyIndex()
        {
            return (sbyte)(IsInBattleground() || IsInLfgGroup ? 1 : 0);
        }
        public byte GetItemSpellSlot(WowGuid128 guid, uint spellId)
        {
            int OBJECT_FIELD_ENTRY = LegacyVersion.GetUpdateField(ObjectField.OBJECT_FIELD_ENTRY);
            if (OBJECT_FIELD_ENTRY < 0)
                return 0;

            var updates = GetCachedObjectFieldsLegacy(guid);
            if (updates == null)
                return 0;

            uint itemId = updates[OBJECT_FIELD_ENTRY].UInt32Value;
            return GameData.GetItemEffectSlot(itemId, spellId);
        }
        public uint GetItemId(WowGuid128 guid)
        {
            int OBJECT_FIELD_ENTRY = LegacyVersion.GetUpdateField(ObjectField.OBJECT_FIELD_ENTRY);
            if (OBJECT_FIELD_ENTRY < 0)
                return 0;

            var updates = GetCachedObjectFieldsLegacy(guid);
            if (updates == null)
                return 0;

            uint itemId = updates[OBJECT_FIELD_ENTRY].UInt32Value;
            return itemId;
        }
        public void SetFlatSpellMod(byte spellMod, byte spellMask, int amount)
        {
            if (FlatSpellMods.ContainsKey(spellMod))
            {
                if (FlatSpellMods[spellMod].ContainsKey(spellMask))
                {
                    FlatSpellMods[spellMod][spellMask] = amount;

                }
                else
                {
                    FlatSpellMods[spellMod].Add(spellMask, amount);
                }
            }
            else
            {
                Dictionary<byte, int> dict = new Dictionary<byte, int>();
                dict.Add(spellMask, amount);
                FlatSpellMods.Add(spellMod, dict);
            }
        }
        public void SetPctSpellMod(byte spellMod, byte spellMask, int amount)
        {
            if (PctSpellMods.ContainsKey(spellMod))
            {
                if (PctSpellMods[spellMod].ContainsKey(spellMask))
                {
                    PctSpellMods[spellMod][spellMask] = amount;

                }
                else
                {
                    PctSpellMods[spellMod].Add(spellMask, amount);
                }
            }
            else
            {
                Dictionary<byte, int> dict = new Dictionary<byte, int>();
                dict.Add(spellMask, amount);
                PctSpellMods.Add(spellMod, dict);
            }
        }
        public ArenaTeamInspectData GetArenaTeamDataForPlayer(WowGuid128 guid, byte slot)
        {
            if (PlayerArenaTeams.ContainsKey(guid))
                return PlayerArenaTeams[guid][slot];

            return new ArenaTeamInspectData();
        }
        public void StoreArenaTeamDataForPlayer(WowGuid128 guid, byte slot, ArenaTeamInspectData team)
        {
            if (!PlayerArenaTeams.ContainsKey(guid))
                PlayerArenaTeams.Add(guid, new Array<ArenaTeamInspectData>(ArenaTeamSlots, new ArenaTeamInspectData()));

            PlayerArenaTeams[guid][slot] = team;
        }
        public WowGuid64 GetInventorySlotItem(int slot)
        {
            int PLAYER_FIELD_INV_SLOT_HEAD = LegacyVersion.GetUpdateField(PlayerField.PLAYER_FIELD_INV_SLOT_HEAD);
            if (PLAYER_FIELD_INV_SLOT_HEAD >= 0)
            {
                var updates = GetCachedObjectFieldsLegacy(CurrentPlayerGuid);
                if (updates != null)
                    return updates.GetGuidValue(PLAYER_FIELD_INV_SLOT_HEAD + slot * 2).To64(this);
            }
            return WowGuid64.Empty;
        }
        public ushort GetObjectSpawnCounter(WowGuid64 guid)
        {
            if (!ObjectSpawnCount.TryGetValue(guid, out ushort count))
            {
                // Auto-add if not present (handles TransportGUIDs referenced before transport is created)
                ObjectSpawnCount.Add(guid, 0);
                return 0;
            }
            return count;
        }
        public void IncrementObjectSpawnCounter(WowGuid64 guid)
        {
            if (ObjectSpawnCount.ContainsKey(guid))
                ObjectSpawnCount[guid]++;
            else
                ObjectSpawnCount.Add(guid, 0);
        }
        public void SetDailyQuestSlot(uint slot, uint questId)
        {
            if (DailyQuestsDone.ContainsKey(slot))
            {
                if (questId != 0)
                    DailyQuestsDone[slot] = questId;
                else
                    DailyQuestsDone.Remove(slot);
            }
            else if (questId != 0)
                DailyQuestsDone.Add(slot, questId);
        }
        public bool IsAlliancePlayer(WowGuid128 guid)
        {
            PlayerCache cache;
            if (CachedPlayers.TryGetValue(guid, out cache))
                return GameData.IsAllianceRace(cache.RaceId);
            return false;
        }
        public bool IsInBattleground()
        {
            if (CurrentMapId == null)
                return false;

            uint bgId = GameData.GetBattlegroundIdFromMapId((uint)CurrentMapId);
            if (bgId != 0)
            {
                // Only if we are properly queued for the BG.
                foreach (var queue in BattleFieldQueueTypes)
                {
                    if (queue.Value == bgId)
                        return true;
                }
            }

            return false;
        }
        public long GetBattleFieldQueueTime(uint queueSlot)
        {
            if (BattleFieldQueueTimes.ContainsKey(queueSlot))
                return BattleFieldQueueTimes[queueSlot];
            else
            {
                long time = Time.UnixTime;
                BattleFieldQueueTimes.Add(queueSlot, time);
                return time;
            }
        }
        public void StoreBattleFieldQueueType(uint queueSlot, uint mapOrBgId)
        {
            if (BattleFieldQueueTypes.ContainsKey(queueSlot))
                BattleFieldQueueTypes[queueSlot] = mapOrBgId;
            else
                BattleFieldQueueTypes.Add(queueSlot, mapOrBgId);
        }
        public uint GetBattleFieldQueueType(uint queueSlot)
        {
            if (BattleFieldQueueTypes.ContainsKey(queueSlot))
                return BattleFieldQueueTypes[queueSlot];
            return 0;
        }
        public void StoreAuraDurationLeft(WowGuid128 guid, byte slot, int duration, int currentTime)
        {
            if (UnitAuraDurationLeft.ContainsKey(guid))
            {
                if (UnitAuraDurationLeft[guid].ContainsKey(slot))
                    UnitAuraDurationLeft[guid][slot] = duration;
                else
                    UnitAuraDurationLeft[guid].Add(slot, duration);
            }
            else
            {
                Dictionary<byte, int> dict = new Dictionary<byte, int>();
                dict.Add(slot, duration);
                UnitAuraDurationLeft.Add(guid, dict);
            }

            if (UnitAuraDurationUpdateTime.ContainsKey(guid))
            {
                if (UnitAuraDurationUpdateTime[guid].ContainsKey(slot))
                    UnitAuraDurationUpdateTime[guid][slot] = currentTime;
                else
                    UnitAuraDurationUpdateTime[guid].Add(slot, currentTime);
            }
            else
            {
                Dictionary<byte, int> dict = new Dictionary<byte, int>();
                dict.Add(slot, currentTime);
                UnitAuraDurationUpdateTime.Add(guid, dict);
            }
        }
        public void StoreAuraDurationFull(WowGuid128 guid, byte slot, int duration)
        {
            if (UnitAuraDurationFull.ContainsKey(guid))
            {
                if (UnitAuraDurationFull[guid].ContainsKey(slot))
                    UnitAuraDurationFull[guid][slot] = duration;
                else
                    UnitAuraDurationFull[guid].Add(slot, duration);
            }
            else
            {
                Dictionary<byte, int> dict = new Dictionary<byte, int>();
                dict.Add(slot, duration);
                UnitAuraDurationFull.Add(guid, dict);
            }
        }
        public void ClearAuraDuration(WowGuid128 guid, byte slot)
        {
            if (UnitAuraDurationUpdateTime.ContainsKey(guid) &&
                UnitAuraDurationUpdateTime[guid].ContainsKey(slot))
                UnitAuraDurationUpdateTime[guid].Remove(slot);

            if (UnitAuraDurationLeft.ContainsKey(guid) &&
                UnitAuraDurationLeft[guid].ContainsKey(slot))
                UnitAuraDurationLeft[guid].Remove(slot);

            if (UnitAuraDurationFull.ContainsKey(guid) &&
                UnitAuraDurationFull[guid].ContainsKey(slot))
                UnitAuraDurationFull[guid].Remove(slot);
        }
        public void GetAuraDuration(WowGuid128 guid, byte slot, out int left, out int full)
        {
            if (UnitAuraDurationLeft.ContainsKey(guid) &&
                UnitAuraDurationLeft[guid].ContainsKey(slot))
                left = UnitAuraDurationLeft[guid][slot];
            else
                left = -1;

            if (UnitAuraDurationFull.ContainsKey(guid) &&
                UnitAuraDurationFull[guid].ContainsKey(slot))
                full = UnitAuraDurationFull[guid][slot];
            else
                full = left;

            if (left > 0 &&
                UnitAuraDurationUpdateTime.ContainsKey(guid) &&
                UnitAuraDurationUpdateTime[guid].ContainsKey(slot))
                left = left - (System.Environment.TickCount - UnitAuraDurationUpdateTime[guid][slot]);
        }
        public void StoreAuraCaster(WowGuid128 target, byte slot, WowGuid128 caster)
        {
            if (UnitAuraCaster.ContainsKey(target))
            {
                if (UnitAuraCaster[target].ContainsKey(slot))
                    UnitAuraCaster[target][slot] = caster;
                else
                    UnitAuraCaster[target].Add(slot, caster);
            }
            else
            {
                Dictionary<byte, WowGuid128> dict = new Dictionary<byte, WowGuid128>();
                dict.Add(slot, caster);
                UnitAuraCaster.Add(target, dict);
            }
        }
        public void ClearAuraCaster(WowGuid128 guid, byte slot)
        {
            if (UnitAuraCaster.ContainsKey(guid) &&
                UnitAuraCaster[guid].ContainsKey(slot))
                UnitAuraCaster[guid].Remove(slot);
        }
        public WowGuid128 GetAuraCaster(WowGuid128 target, byte slot)
        {
            if (UnitAuraCaster.ContainsKey(target) &&
                UnitAuraCaster[target].ContainsKey(slot))
                return UnitAuraCaster[target][slot];

            return null;
        }
        public WowGuid128 GetAuraCaster(WowGuid128 target, byte slot, uint spellId)
        {
            WowGuid128 caster = GetAuraCaster(target, slot);
            if (caster == null)
            {
                caster = GetLastAuraCasterOnTarget(target, spellId);
                if (caster != null)
                    StoreAuraCaster(target, slot, caster);
            }

            return caster;
        }
        public void StoreLastAuraCasterOnTarget(WowGuid128 target, uint spellId, WowGuid128 caster)
        {
            if (LastAuraCasterOnTarget.ContainsKey(target))
            {
                if (LastAuraCasterOnTarget[target].ContainsKey(spellId))
                    LastAuraCasterOnTarget[target][spellId] = caster;
                else
                    LastAuraCasterOnTarget[target].Add(spellId, caster);
            }
            else
            {
                Dictionary<uint, WowGuid128> casterDict = new Dictionary<uint, WowGuid128>();
                casterDict.Add(spellId, caster);
                LastAuraCasterOnTarget.Add(target, casterDict);
            }
        }
        public WowGuid128 GetLastAuraCasterOnTarget(WowGuid128 target, uint spellId)
        {
            if (LastAuraCasterOnTarget.ContainsKey(target))
            {
                WowGuid128 caster;
                if (LastAuraCasterOnTarget[target].TryGetValue(spellId, out caster))
                {
                    LastAuraCasterOnTarget[target].Remove(spellId);
                    return caster;
                }
            }

            return null;
        }
        public void StorePlayerGuildId(WowGuid128 guid, uint guildId)
        {
            if (PlayerGuildIds.ContainsKey(guid))
                PlayerGuildIds[guid] = guildId;
            else
                PlayerGuildIds.Add(guid, guildId);
        }
        public uint GetPlayerGuildId(WowGuid128 guid)
        {
            if (PlayerGuildIds.ContainsKey(guid))
                return PlayerGuildIds[guid];
            return 0;
        }
        public uint[] GetGemsForItem(WowGuid128 guid)
        {
            if (ItemGems.ContainsKey(guid))
                return ItemGems[guid];
            return null;
        }
        public void SaveGemsForItem(WowGuid128 guid, uint?[] gems)
        {
            uint[] existing;
            if (ItemGems.ContainsKey(guid))
                existing = ItemGems[guid];
            else
            {
                existing = new uint[ItemConst.MaxGemSockets];
                ItemGems.Add(guid, existing);
            }

            for (int i = 0; i < ItemConst.MaxGemSockets; i++)
            {
                if (gems[i] != null)
                    existing[i] = (uint)gems[i];
            }
        }
        public WowGuid128 GetPetGuidByNumber(uint petNumber)
        {
            ObjectCacheMutex.WaitOne();
            foreach (var guid in ObjectCacheModern)
            {
                if (guid.GetHighType() == HighGuidType.Pet &&
                    guid.GetEntry() == petNumber)
                {
                    ObjectCacheMutex.ReleaseMutex();
                    return guid;
                }  
            }
            ObjectCacheMutex.ReleaseMutex();
            return null;
        }
        public void StoreOriginalObjectType(WowGuid128 guid, ObjectType type)
        {
            if (OriginalObjectTypes.ContainsKey(guid))
                OriginalObjectTypes[guid] = type;
            else
                OriginalObjectTypes.Add(guid, type);
        }
        public ObjectType GetOriginalObjectType(WowGuid128 guid)
        {
            var test = ObjectType.Object;
            if (OriginalObjectTypes.ContainsKey(guid))
                test = OriginalObjectTypes[guid];
            else
                test = guid.GetObjectType();

            return test;
        }
        public void StoreRealSpell(uint realSpellId, uint learnSpellId)
        {
            if (RealSpellToLearnSpell.ContainsKey(realSpellId))
                RealSpellToLearnSpell[realSpellId] = learnSpellId;
            else
                RealSpellToLearnSpell.Add(realSpellId, learnSpellId);
        }
        public uint GetLearnSpellFromRealSpell(uint spellId)
        {
            if (RealSpellToLearnSpell.ContainsKey(spellId))
                return RealSpellToLearnSpell[spellId];

            return spellId;
        }
        public void StoreCreatureClass(uint entry, Class classId)
        {
            if (CreatureClasses.ContainsKey(entry))
                CreatureClasses[entry] = classId;
            else
                CreatureClasses.Add(entry, classId);
        }
        public void SetItemBuyCount(uint itemId, uint buyCount)
        {
            if (ItemBuyCount.ContainsKey(itemId))
                ItemBuyCount[itemId] = buyCount;
            else
                ItemBuyCount.Add(itemId, buyCount);
        }
        public uint GetItemBuyCount(uint itemId)
        {
            if (ItemBuyCount.ContainsKey(itemId))
                return ItemBuyCount[itemId];

            return 1;
        }
        public void SetChannelId(string name, int id)
        {
            if (ChannelIds.ContainsKey(name))
                ChannelIds[name] = id;
            else
                ChannelIds.Add(name, id);
        }
        public string GetChannelName(int id)
        {
            foreach (var itr in ChannelIds)
            {
                if (itr.Value == id)
                    return itr.Key;
            }
            return "";
        }

        public string GetPlayerName(WowGuid128 guid)
        {
            if (CachedPlayers.ContainsKey(guid))
            {
                if (CachedPlayers[guid].Name != null)
                    return CachedPlayers[guid].Name;
            }
            return "";
        }

        public WowGuid128? GetPlayerGuidByName(string name)
        {
            name = name.Trim().Replace("\0", "");
            foreach (var player in CachedPlayers)
            {
                if (player.Value.Name == name && !WowGuid128.IsUnknownPlayerGuid(player.Key))
                    return player.Key;
            }
            return null;
        }

        public void CachePlayerLevel(WowGuid128 playerGuid, int level)
        {
            _playerLevelCache[playerGuid] = level;
        }

        public int GetCachedPlayerLevel(WowGuid128 playerGuid)
        {
            if (playerGuid != null && _playerLevelCache.TryGetValue(playerGuid, out int level))
                return level;
            return 0;
        }

        public void CacheItemOwner(WowGuid128 itemGuid, WowGuid128 ownerGuid)
        {
            _itemOwnerCache[itemGuid] = ownerGuid;
        }

        public WowGuid128 GetCachedItemOwner(WowGuid128 itemGuid)
        {
            if (itemGuid != null && _itemOwnerCache.TryGetValue(itemGuid, out var owner))
                return owner;
            return WowGuid128.Empty;
        }

        public uint GetCurrentClientTime()
        {
            var elapsed = (uint)(DateTime.Now - ClientTimeSyncMoment).TotalMilliseconds;
            return ClientTimeSyncValue + elapsed;
        }

        public void UpdatePlayerCache(WowGuid128 guid, PlayerCache data)
        {
            if (data.Name != null)
                data.Name = data.Name.Trim().Replace("\0", "");
            if (CachedPlayers.ContainsKey(guid))
            {
                if (!string.IsNullOrEmpty(data.Name))
                    CachedPlayers[guid].Name = data.Name;
                if (data.RaceId != Race.None)
                    CachedPlayers[guid].RaceId = data.RaceId;
                if (data.ClassId != Class.None)
                    CachedPlayers[guid].ClassId = data.ClassId;
                if (data.SexId != Gender.None)
                    CachedPlayers[guid].SexId = data.SexId;
                if (data.Level != 0)
                    CachedPlayers[guid].Level = data.Level;
            }
            else
                CachedPlayers.Add(guid, data);
        }

        public Class GetUnitClass(WowGuid128 guid)
        {
            if (CachedPlayers.ContainsKey(guid))
                return CachedPlayers[guid].ClassId;

            if (CreatureClasses.ContainsKey(guid.GetEntry()))
                return CreatureClasses[guid.GetEntry()];

            return Class.Warrior;
        }

        public int GetLegacyFieldValueInt32<T>(WowGuid128 guid, T field)
        {
            int fieldIndex = LegacyVersion.GetUpdateField(field);
            if (fieldIndex < 0)
                return 0;

            var updates = GetCachedObjectFieldsLegacy(guid);
            if (updates == null)
                return 0;

            if (!updates.ContainsKey(fieldIndex))
                return 0;

            return updates[fieldIndex].Int32Value;
        }

        public uint GetLegacyFieldValueUInt32<T>(WowGuid128 guid, T field)
        {
            int fieldIndex = LegacyVersion.GetUpdateField(field);
            if (fieldIndex < 0)
                return 0;

            var updates = GetCachedObjectFieldsLegacy(guid);
            if (updates == null)
                return 0;

            if (!updates.ContainsKey(fieldIndex))
                return 0;

            return updates[fieldIndex].UInt32Value;
        }

        public float GetLegacyFieldValueFloat<T>(WowGuid128 guid, T field)
        {
            int fieldIndex = LegacyVersion.GetUpdateField(field);
            if (fieldIndex < 0)
                return 0;

            var updates = GetCachedObjectFieldsLegacy(guid);
            if (updates == null)
                return 0;

            if (!updates.ContainsKey(fieldIndex))
                return 0;

            return updates[fieldIndex].FloatValue;
        }

        public Dictionary<int, UpdateField> GetCachedObjectFieldsLegacy(WowGuid128 guid)
        {
            Dictionary<int, UpdateField> dict;
            ObjectCacheMutex.WaitOne();
            if (ObjectCacheLegacy.TryGetValue(guid, out dict))
            {
                ObjectCacheMutex.ReleaseMutex();
                return dict;
            }
            ObjectCacheMutex.ReleaseMutex();
            return null;
        }
    }

    public class ClientCastRequest
    {
        public bool HasStarted;
        public uint SpellId;
        public uint SpellXSpellVisualId;
        public long Timestamp;
        public WowGuid128 ClientGUID;
        public WowGuid128 ServerGUID;
        public WowGuid128 ItemGUID;
        public float MissilePitch;
        public float MissileSpeed;
        public WowGuid128 PetGUID;
    }
    public class ArenaTeamData
    {
        public string Name;
        public uint TeamSize;
        public uint WeekPlayed;
        public uint WeekWins;
        public uint SeasonPlayed;
        public uint SeasonWins;
        public uint Rating;
        public uint Rank;
        public uint BackgroundColor;
        public uint EmblemStyle;
        public uint EmblemColor;
        public uint BorderStyle;
        public uint BorderColor;
    }
    public class GlobalSessionData
    {
        public BNetServer.Networking.AccountInfo AccountInfo;
        public BNetServer.Networking.GameAccountInfo GameAccountInfo;
        public string Username;
        public string LoginTicket;
        public byte[] SessionKey;
        public string Locale;
        public string OS;
        public uint Build;
        public GameSessionData GameState;

        public RealmId RealmId;
        public RealmManager RealmManager = new();
        public Realm? Realm => RealmManager.GetRealm(RealmId);

        public AccountMetaDataManager AccountMetaDataMgr;
        public AccountDataManager AccountDataMgr;

        public WorldSocket RealmSocket;
        public WorldSocket InstanceSocket;
        public AuthClient AuthClient;
        public WorldClient WorldClient;
        public ISniffFile ModernSniff;
        public ISniffFile LegacySniff;

        public Dictionary<string, WowGuid128> GuildsByName = new();
        public Dictionary<uint, List<string>> GuildRanks = new();

        public GlobalSessionData()
        {
            GameState = GameSessionData.CreateNewGameSessionData(this);
        }

        public void StoreGuildRankNames(uint guildId, List<string> ranks)
        {
            if (GuildRanks.ContainsKey(guildId))
                GuildRanks[guildId] = ranks;
            else
                GuildRanks.Add(guildId, ranks);
        }
        public uint GetGuildRankIdByName(uint guildId, string name)
        {
            if (GuildRanks.ContainsKey(guildId))
            {
                for (int i = 0; i < GuildRanks[guildId].Count; i++)
                {
                    if (GuildRanks[guildId][i] == name)
                        return (uint)i;
                }
            }
            return 0;
        }
        public string GetGuildRankNameById(uint guildId, byte rankId)
        {
            if (GuildRanks.ContainsKey(guildId))
                return GuildRanks[guildId][rankId];

            return $"Rank {rankId}";
        }
        public void StoreGuildGuidAndName(WowGuid128 guid, string name)
        {
            if (GuildsByName.ContainsKey(name))
                GuildsByName[name] = guid;
            else
                GuildsByName.Add(name, guid);
        }
        public WowGuid128 GetGuildGuid(string name)
        {
            if (GuildsByName.ContainsKey(name))
                return GuildsByName[name];

            WowGuid128 guid = WowGuid128.Create(HighGuidType703.Guild, (ulong)(GuildsByName.Count + 1));
            GuildsByName.Add(name, guid);
            return guid;
        }

        public WowGuid128 GetGameAccountGuidForPlayer(WowGuid128 playerGuid)
        {
            if (GameState.OwnCharacters.Any(own => own.CharacterGuid == playerGuid))
                return WowGuid128.Create(HighGuidType703.WowAccount, GameAccountInfo.Id);
            else
                return WowGuid128.Create(HighGuidType703.WowAccount, playerGuid.GetCounter());
        }

        public WowGuid128 GetBnetAccountGuidForPlayer(WowGuid128 playerGuid)
        {
            if (GameState.OwnCharacters.Any(own => own.CharacterGuid == playerGuid))
                return WowGuid128.Create(HighGuidType703.BNetAccount, AccountInfo.Id);
            else
                return WowGuid128.Create(HighGuidType703.BNetAccount, playerGuid.GetCounter());
        }

        public void OnDisconnect()
        {
            if (ModernSniff != null)
            {
                ModernSniff.CloseFile();
                ModernSniff = null;
            }
            if (AuthClient != null)
            {
                AuthClient.Disconnect();
                AuthClient = null;
            }
            if (WorldClient != null)
            {
                WorldClient.Disconnect();
                WorldClient = null;
            }
            if (RealmSocket != null)
            {
                RealmSocket.CloseSocket();
                RealmSocket = null;
            }
            if (InstanceSocket != null)
            {
                InstanceSocket.CloseSocket();
                InstanceSocket = null;
            }

            if (LegacySniff != null)
            {
                LegacySniff.CloseFile();
                LegacySniff = null;
            }

            GameState = GameSessionData.CreateNewGameSessionData(this);
        }

        // Points the client's transport clock at the server path clock (see GameSessionData.TransportClockOffset).
        // Waits for CMSG_MOVE_INIT_ACTIVE_MOVER_COMPLETE so the active player exists on the client.
        // 'force' re-sends after the client reloaded the world.
        public void ApplyTransportServerTime(bool force)
        {

            var state = GameState;
            if (!state.IsActiveMoverReady || state.TransportClockOffset == null || state.ClientClockOffset == null ||
                state.CurrentPlayerGuid == null || WorldClient == null)
                return;

            const int TransportServerTimeResendThresholdMs = 10;
            uint transportServerTime = unchecked(state.TransportClockOffset.Value - state.ClientClockOffset.Value);
            if (!force && state.AppliedTransportServerTime != null &&
                Math.Abs(unchecked((int)(transportServerTime - state.AppliedTransportServerTime.Value))) < TransportServerTimeResendThresholdMs)
                return;

            state.AppliedTransportServerTime = transportServerTime;

            ObjectUpdate updateData = new ObjectUpdate(state.CurrentPlayerGuid, UpdateTypeModern.Values, this);
            updateData.ActivePlayerData.LocalFlags = state.LastLocalFlags | (uint)PlayerLocalFlags.OverrideTransportServerTime;
            updateData.ActivePlayerData.TransportServerTime = transportServerTime;

            UpdateObject updatePacket = new UpdateObject(this);
            updatePacket.ObjectUpdates.Add(updateData);
            WorldClient.SendPacketToClient(updatePacket);
        }

        public void SendProxyTextMessage(string message, bool isError = false)
        {
            var socket = InstanceSocket;
            if (socket != null)
            {
                var wholeMessage = new StringBuilder();
                wholeMessage.Append("|cFF111111[|r|cFF33DD22DalaranProxy|r|cFF111111]|r ");
                if (isError)
                    wholeMessage.Append("|cFFFF0000");
                wholeMessage.Append(message);

                var chatPkt = new ChatPkt(this, ChatMessageTypeModern.System, wholeMessage.ToString());
                socket.SendPacket(chatPkt);
            }
        }
    }

    public class PendingGossipData
    {
        public WowGuid128 GossipGUID;
        public int TextID;
        public List<ClientGossipQuest> QuestOptions;
    }
}

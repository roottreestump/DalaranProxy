using DalaranProxy.World.Server.Packets;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace DalaranProxy.World.Objects
{
    public class QuestLog
    {
        public int? QuestID;
        public uint? StateFlags;
        public short?[] ObjectiveProgress { get; } = new short?[Enums.QuestConst.MaxQuestCounts];
        public uint? EndTime;
        public uint? AcceptTime;
    }
    public class PlayerData
    {
        private const int AvgItemLevelCount = 6;
        private const int MaxCustomizationChoices = 36;

        public WowGuid128 DuelArbiter;
        public WowGuid128 WowAccount;
        public WowGuid128 BnetAccount;
        public WowGuid128 LootTargetGUID;
        public uint? PlayerFlags;
        public uint? PlayerFlagsEx;
        public uint? GuildRankID;
        public uint? GuildDeleteDate;
        public int? GuildLevel;
        public byte? PartyType;
        public byte? NumBankSlots;
        public byte? NativeSex;
        public byte? Inebriation;
        public byte? PvpTitle;
        public byte? ArenaFaction;
        public byte? PvPRank;
        public uint? DuelTeam;
        public int? GuildTimeStamp;
        public QuestLog[] QuestLog = new QuestLog[Enums.QuestConst.MaxQuestLogSize];
        public VisibleItem[] VisibleItems = new VisibleItem[Enums.EquipmentSlot.End];
        public int? ChosenTitle;
        public int? FakeInebriation;
        public uint? VirtualPlayerRealm;
        public uint? CurrentSpecID;
        public int? TaxiMountAnimKitID;
        public float?[] AvgItemLevel { get; } = new float?[AvgItemLevelCount];
        public uint? CurrentBattlePetBreedQuality;
        public int? HonorLevel;
        public ChrCustomizationChoice[] Customizations = new ChrCustomizationChoice[MaxCustomizationChoices];
    }
}

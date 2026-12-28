using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using DalaranProxy.Enums;
using DalaranProxy.World.Enums;

namespace DalaranProxy.World.Objects
{
    public class ItemTemplate
    {
        private const int ItemNameCount = 4;

        public uint Entry;
        public int Class;
        public uint SubClass;
        public int SoundOverrideSubclass;
        public string[] Name = new string[ItemNameCount];
        public uint DisplayID;
        public int Quality;
        public uint Flags;
        public uint FlagsExtra;
        public uint BuyCount;
        public uint BuyPrice;
        public uint SellPrice;
        public int InventoryType;
        public int AllowedClasses;
        public int AllowedRaces;
        public uint ItemLevel;
        public uint RequiredLevel;
        public uint RequiredSkillId;
        public uint RequiredSkillLevel;
        public uint RequiredSpell;
        public uint RequiredHonorRank;
        public uint RequiredCityRank;
        public uint RequiredRepFaction;
        public uint RequiredRepValue;
        public int MaxCount;
        public int MaxStackSize;
        public uint ContainerSlots;
        public uint StatsCount;
        public int[] StatTypes = new int[ItemConst.MaxStats];
        public int[] StatValues = new int[ItemConst.MaxStats];
        public int ScalingStatDistribution;
        public uint ScalingStatValue;
        public float[] DamageMins = new float[5];
        public float[] DamageMaxs = new float[5];
        public int[] DamageTypes = new int[5];
        public uint Armor;
        public uint HolyResistance;
        public uint FireResistance;
        public uint NatureResistance;
        public uint FrostResistance;
        public uint ShadowResistance;
        public uint ArcaneResistance;
        public uint Delay;
        public int AmmoType;
        public float RangedMod;
        public int[] TriggeredSpellIds = new int[ItemConst.MaxSpells];
        public int[] TriggeredSpellTypes = new int[ItemConst.MaxSpells];
        public int[] TriggeredSpellCharges = new int[ItemConst.MaxSpells];
        public int[] TriggeredSpellCooldowns = new int[ItemConst.MaxSpells];
        public uint[] TriggeredSpellCategories = new uint[ItemConst.MaxSpells];
        public int[] TriggeredSpellCategoryCooldowns = new int[ItemConst.MaxSpells];
        public int Bonding;
        public string Description;
        public uint PageText;
        public int Language;
        public int PageMaterial;
        public uint StartQuestId;
        public uint LockId;
        public int Material;
        public int SheathType;
        public int RandomProperty;
        public uint RandomSuffix;
        public uint Block;
        public uint ItemSet;
        public uint MaxDurability;
        public uint AreaID;
        public int MapID;
        public uint BagFamily;
        public int TotemCategory;
        public int[] ItemSocketColors = new int[ItemConst.MaxGemSockets];
        public uint[] SocketContent = new uint[ItemConst.MaxGemSockets];
        public int SocketBonus;
        public int GemProperties;
        public int RequiredDisenchantSkill;
        public float ArmorDamageModifier;
        public uint Duration;
        public int ItemLimitCategory;
        public int HolidayID;

        public void ReadFromLegacyPacket(uint entry, WorldPacket packet)
        {
            Entry = entry;

            // Packet start
            Class = packet.ReadInt32();
            SubClass = packet.ReadUInt32();

            SoundOverrideSubclass = packet.ReadInt32();

            for (int i = 0; i < ItemNameCount; i++)
                Name[i] = packet.ReadCString();

            DisplayID = packet.ReadUInt32();

            Quality = packet.ReadInt32();

            Flags = packet.ReadUInt32();

            FlagsExtra = packet.ReadUInt32();

            BuyPrice = packet.ReadUInt32();

            SellPrice = packet.ReadUInt32();

            InventoryType = packet.ReadInt32();

            AllowedClasses = packet.ReadInt32();

            AllowedRaces = packet.ReadInt32();

            ItemLevel = packet.ReadUInt32();

            RequiredLevel = packet.ReadUInt32();

            RequiredSkillId = packet.ReadUInt32();

            RequiredSkillLevel = packet.ReadUInt32();

            RequiredSpell = packet.ReadUInt32();

            RequiredHonorRank = packet.ReadUInt32();

            RequiredCityRank = packet.ReadUInt32();

            RequiredRepFaction = packet.ReadUInt32();

            RequiredRepValue = packet.ReadUInt32();

            MaxCount = packet.ReadInt32();

            MaxStackSize = packet.ReadInt32();

            ContainerSlots = packet.ReadUInt32();

            StatsCount = packet.ReadUInt32();
            if (StatsCount > ItemConst.MaxStats)
            {
                StatTypes = new int[StatsCount];
                StatValues = new int[StatsCount];
            }
            for (int i = 0; i < StatsCount; i++)
            {
                StatTypes[i] = packet.ReadInt32();
                StatValues[i] = packet.ReadInt32();
            }
            ScalingStatDistribution = packet.ReadInt32();
            ScalingStatValue = packet.ReadUInt32();

            int dmgCount = ItemConst.MaxDamages;
            for (int i = 0; i < dmgCount; i++)
            {
                DamageMins[i] = packet.ReadFloat();
                DamageMaxs[i] = packet.ReadFloat();
                DamageTypes[i] = packet.ReadInt32();
            }

            Armor = packet.ReadUInt32();
            HolyResistance = packet.ReadUInt32();
            FireResistance = packet.ReadUInt32();
            NatureResistance = packet.ReadUInt32();
            FrostResistance = packet.ReadUInt32();
            ShadowResistance = packet.ReadUInt32();
            ArcaneResistance = packet.ReadUInt32();

            Delay = packet.ReadUInt32();

            AmmoType = packet.ReadInt32();

            RangedMod = packet.ReadFloat();

            for (byte i = 0; i < ItemConst.MaxSpells; i++)
            {
                TriggeredSpellIds[i] = packet.ReadInt32();
                TriggeredSpellTypes[i] = packet.ReadInt32();
                TriggeredSpellCharges[i] = packet.ReadInt32();
                TriggeredSpellCooldowns[i] = packet.ReadInt32();
                TriggeredSpellCategories[i] = packet.ReadUInt32();
                TriggeredSpellCategoryCooldowns[i] = packet.ReadInt32();

                if (TriggeredSpellIds[i] != 0)
                    GameData.SaveItemEffectSlot(Entry, (uint)TriggeredSpellIds[i], i);
            }

            Bonding = packet.ReadInt32();

            Description = packet.ReadCString();

            PageText = packet.ReadUInt32();

            Language = packet.ReadInt32();

            PageMaterial = packet.ReadInt32();

            StartQuestId = packet.ReadUInt32();

            LockId = packet.ReadUInt32();

            Material = packet.ReadInt32();

            // in modern client files, there are no items with material -1 instead of 0
            // change it so we dont need to send hotfix for this
            if (Material < 0)
                Material = 0;

            SheathType = packet.ReadInt32();

            RandomProperty = packet.ReadInt32();

            RandomSuffix = packet.ReadUInt32();

            Block = packet.ReadUInt32();

            ItemSet = packet.ReadUInt32();

            MaxDurability = packet.ReadUInt32();

            AreaID = packet.ReadUInt32();

            // In this single (?) case, map 0 means no map
            MapID = packet.ReadInt32();

            BagFamily = packet.ReadUInt32();
            TotemCategory = packet.ReadInt32();

            for (int i = 0; i < ItemConst.MaxGemSockets; i++)
            {
                ItemSocketColors[i] = packet.ReadInt32();
                SocketContent[i] = packet.ReadUInt32();
            }

            SocketBonus = packet.ReadInt32();

            GemProperties = packet.ReadInt32();

            RequiredDisenchantSkill = packet.ReadInt32();

            ArmorDamageModifier = packet.ReadFloat();

            Duration = packet.ReadUInt32();

            ItemLimitCategory = packet.ReadInt32();

            HolidayID = packet.ReadInt32();
        }
    }
}

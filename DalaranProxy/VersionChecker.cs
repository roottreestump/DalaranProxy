using Framework;
using DalaranProxy.World.Enums;
using DalaranProxy.Enums;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading.Tasks;
using Framework.Logging;
using DalaranProxy.World.Objects;

namespace DalaranProxy
{
    // This is class is a plain copy of ModernVersion/LegacyVersion/Opcodes but without static constructor
    public static class VersionChecker
    {
        public static bool IsSupportedLegacyVersion(ClientVersionBuild legacyVersion)
        {
            return legacyVersion == ClientVersionBuild.V3_3_5_12340;
        }

        public static bool IsSupportedModernVersion(ClientVersionBuild modernVersion)
        {
            return modernVersion == ClientVersionBuild.V3_4_3_54261;
        }

        public static ClientVersionBuild GetBestLegacyVersion(ClientVersionBuild modernVersion)
        {
            return ClientVersionBuild.V3_3_5_12340;
        }
    }
    public class UpdateFieldInfo
    {
        public int Value;
        public string Name;
        public int Size;
        public UpdateFieldType Format;
    }
    public static class LegacyVersion
    {
        static LegacyVersion()
        {
            Build = Settings.ServerBuild;

            ExpansionVersion = GetExpansionVersion();
            MajorVersion = GetMajorPatchVersion();
            MinorVersion = GetMinorPatchVersion();

            UpdateFieldDictionary = new Dictionary<Type, SortedList<int, UpdateFieldInfo>>();
            UpdateFieldNameDictionary = new Dictionary<Type, Dictionary<string, int>>();
            if (!LoadUFDictionariesInto(UpdateFieldDictionary, UpdateFieldNameDictionary))
                Log.Print(LogType.Error, "Could not load update fields for current legacy version.");
            if (!LoadOpcodeDictionaries())
                Log.Print(LogType.Error, "Could not load opcodes for current legacy version.");
        }

        private static readonly Dictionary<uint, Opcode> CurrentToUniversalOpcodeDictionary = new();
        private static readonly Dictionary<Opcode, uint> UniversalToCurrentOpcodeDictionary = new();

        private static bool LoadOpcodeDictionaries()
        {
            Type enumType = Opcodes.GetOpcodesEnumForVersion(Build);
            if (enumType == null)
                return false;

            foreach (var item in Enum.GetValues(enumType))
            {
                string oldOpcodeName = Enum.GetName(enumType, item);
                Opcode universalOpcode = Opcodes.GetUniversalOpcode(oldOpcodeName);
                if (universalOpcode == Opcode.MSG_NULL_ACTION &&
                    oldOpcodeName != "MSG_NULL_ACTION")
                {
                    Log.Print(LogType.Error, $"Opcode {oldOpcodeName} is missing from the universal opcode enum!");
                    continue;
                }

                CurrentToUniversalOpcodeDictionary.Add((uint)item, universalOpcode);
                UniversalToCurrentOpcodeDictionary.Add(universalOpcode, (uint)item);
            }

            if (CurrentToUniversalOpcodeDictionary.Count < 1)
                return false;

            Log.Print(LogType.Server, $"Loaded {CurrentToUniversalOpcodeDictionary.Count} legacy opcodes.");
            return true;
        }

        public static Opcode GetUniversalOpcode(uint opcode)
        {
            Opcode universalOpcode;
            if (CurrentToUniversalOpcodeDictionary.TryGetValue(opcode, out universalOpcode))
                return universalOpcode;
            return Opcode.MSG_NULL_ACTION;
        }

        public static uint GetCurrentOpcode(Opcode universalOpcode)
        {
            uint opcode;
            if (UniversalToCurrentOpcodeDictionary.TryGetValue(universalOpcode, out opcode))
                return opcode;
            return 0;
        }

        private static readonly Dictionary<Type, SortedList<int, UpdateFieldInfo>> UpdateFieldDictionary;
        private static readonly Dictionary<Type, Dictionary<string, int>> UpdateFieldNameDictionary;

        public static ClientVersionBuild GetUpdateFieldsDefiningBuild()
        {
            return GetUpdateFieldsDefiningBuild(Build);
        }

        public static ClientVersionBuild GetUpdateFieldsDefiningBuild(ClientVersionBuild version)
        {
            return version == ClientVersionBuild.V3_3_5_12340 ? version : ClientVersionBuild.Zero;
        }

        private static bool LoadUFDictionariesInto(Dictionary<Type, SortedList<int, UpdateFieldInfo>> dicts,
            Dictionary<Type, Dictionary<string, int>> nameToValueDict)
        {
            Type[] enumTypes =
            {
                typeof(ObjectField), typeof(ItemField), typeof(ContainerField), typeof(AzeriteEmpoweredItemField), typeof(AzeriteItemField), typeof(UnitField),
                typeof(PlayerField), typeof(ActivePlayerField), typeof(GameObjectField), typeof(DynamicObjectField),
                typeof(CorpseField), typeof(AreaTriggerField), typeof(SceneObjectField), typeof(ConversationField),
                typeof(ObjectDynamicField), typeof(ItemDynamicField), typeof(ContainerDynamicField), typeof(AzeriteEmpoweredItemDynamicField), typeof(AzeriteItemDynamicField), typeof(UnitDynamicField),
                typeof(PlayerDynamicField), typeof(ActivePlayerDynamicField), typeof(GameObjectDynamicField), typeof(DynamicObjectDynamicField),
                typeof(CorpseDynamicField), typeof(AreaTriggerDynamicField), typeof(SceneObjectDynamicField), typeof(ConversationDynamicField)
            };

            ClientVersionBuild ufDefiningBuild = GetUpdateFieldsDefiningBuild(Build);
            System.Diagnostics.Trace.Assert(ufDefiningBuild != ClientVersionBuild.Zero);

            bool loaded = false;
            foreach (Type enumType in enumTypes)
            {
                string vTypeString =
                    $"DalaranProxy.World.Enums.{ufDefiningBuild.ToString()}.{enumType.Name}";
                Type vEnumType = Assembly.GetExecutingAssembly().GetType(vTypeString);
                if (vEnumType == null)
                {
                    vTypeString =
                        $"DalaranProxy.World.Enums.{ufDefiningBuild.ToString()}.{enumType.Name}";
                    vEnumType = Assembly.GetExecutingAssembly().GetType(vTypeString);
                    if (vEnumType == null)
                        continue;   // versions prior to 4.3.0 do not have AreaTriggerField
                }

                Array vValues = Enum.GetValues(vEnumType);
                var vNames = Enum.GetNames(vEnumType);

                var result = new SortedList<int, UpdateFieldInfo>(vValues.Length);
                var namesResult = new Dictionary<string, int>(vNames.Length);

                for (int i = 0; i < vValues.Length; ++i)
                {
                    var format = enumType.GetMember(vNames[i])
                        .SelectMany(member => member.GetCustomAttributes(typeof(UpdateFieldAttribute), false))
                        .Where(attribute => ((UpdateFieldAttribute)attribute).Version <= Build)
                        .OrderByDescending(attribute => ((UpdateFieldAttribute)attribute).Version)
                        .Select(attribute => ((UpdateFieldAttribute)attribute).UFAttribute)
                        .DefaultIfEmpty(UpdateFieldType.Default).First();

                    result.Add((int)vValues.GetValue(i), new UpdateFieldInfo() { Value = (int)vValues.GetValue(i), Name = vNames[i], Size = 0, Format = format });
                    namesResult.Add(vNames[i], (int)vValues.GetValue(i));
                }

                for (var i = 0; i < result.Count - 1; ++i)
                    result.Values[i].Size = result.Keys[i + 1] - result.Keys[i];

                dicts.Add(enumType, result);
                nameToValueDict.Add(enumType, namesResult);
                loaded = true;
            }

            return loaded;
        }

        public static int GetUpdateField<T>(T field) // where T: System.Enum // C# 7.3
        {
            Dictionary<string, int> byNamesDict;
            if (UpdateFieldNameDictionary.TryGetValue(typeof(T), out byNamesDict))
            {
                int fieldValue;
                if (byNamesDict.TryGetValue(field.ToString(), out fieldValue))
                    return fieldValue;
            }

            return -1;
        }

        public static string GetUpdateFieldName<T>(int field) // where T: System.Enum // C# 7.3
        {
            SortedList<int, UpdateFieldInfo> infoDict;
            if (UpdateFieldDictionary.TryGetValue(typeof(T), out infoDict))
            {
                if (infoDict.Count != 0)
                {
                    var index = infoDict.BinarySearch(field);
                    if (index >= 0)
                        return infoDict.Values[index].Name;

                    index = ~index - 1;
                    var start = infoDict.Keys[index];
                    return infoDict.Values[index].Name + " + " + (field - start);
                }
            }

            return field.ToString(CultureInfo.InvariantCulture);
        }

        public static UpdateFieldInfo GetUpdateFieldInfo<T>(int field) // where T: System.Enum // C# 7.3
        {
            SortedList<int, UpdateFieldInfo> infoDict;
            if (UpdateFieldDictionary.TryGetValue(typeof(T), out infoDict))
            {
                if (infoDict.Count != 0)
                {
                    var index = infoDict.BinarySearch(field);
                    if (index >= 0)
                        return infoDict.Values[index];

                    return infoDict.Values[~index - 1];
                }
            }

            return null;
        }

        public static Type GetResponseCodesEnum()
        {
            return typeof(World.Enums.V3_3_5_12340.ResponseCodes);
        }

        public static byte ExpansionVersion { get; private set; }
        public static byte MajorVersion { get; private set; }
        public static byte MinorVersion { get; private set; }

        public static ClientVersionBuild Build { get; private set; }

        public static int BuildInt => (int)Build;

        public static string VersionString => Build.ToString();

        private static byte GetExpansionVersion()
        {
            string str = VersionString;
            str = str.Replace("V", "");
            str = str.Substring(0, str.IndexOf("_"));
            return (byte)UInt32.Parse(str);
        }
        private static byte GetMajorPatchVersion()
        {
            string str = VersionString;
            str = str.Substring(str.IndexOf('_') + 1);
            str = str.Substring(0, str.IndexOf("_"));
            return (byte)UInt32.Parse(str);
        }
        private static byte GetMinorPatchVersion()
        {
            string str = VersionString;
            str = str.Substring(str.IndexOf('_') + 1);
            str = str.Substring(str.IndexOf('_') + 1);
            str = str.Substring(0, str.IndexOf("_"));
            return (byte)UInt32.Parse(str);
        }

        public static bool InVersion(ClientVersionBuild build1, ClientVersionBuild build2)
        {
            return AddedInVersion(build1) && RemovedInVersion(build2);
        }

        public static bool AddedInVersion(ClientVersionBuild build)
        {
            return Build >= build;
        }

        public static bool RemovedInVersion(ClientVersionBuild build)
        {
            return Build < build;
        }

        public static int GetPowersCount()
        {
            return 7;
        }

        public static byte GetMaxLevel()
        {
            return 80;
        }

        public static HitInfo ConvertHitInfoFlags(uint hitInfo)
        {
            return (HitInfo)hitInfo;
        }

        public static uint ConvertSpellCastResult(uint result)
        {
            return (uint)Enum.Parse<SpellCastResultClassic>(((SpellCastResultWotLK)result).ToString());
        }

        public static QuestGiverStatusModern ConvertQuestGiverStatus(byte status)
        {
            return (QuestGiverStatusModern)Enum.Parse(typeof(QuestGiverStatusModern), ((QuestGiverStatusWotLK)status).ToString());
        }

        public static InventoryResult ConvertInventoryResult(uint result)
        {
            return Enum.Parse<InventoryResult>(((InventoryResultWotlk)result).ToString());
        }

        public static int GetQuestLogSize()
        {
            return 25;
        }

        public static int GetAuraSlotsCount()
        {
            return 64;
        }
    }

    public static class ModernVersion
    {
        static ModernVersion()
        {
            Build = Settings.ClientBuild;

            ExpansionVersion = GetExpansionVersion();
            MajorVersion = GetMajorPatchVersion();
            MinorVersion = GetMinorPatchVersion();

            UpdateFieldDictionary = new Dictionary<Type, SortedList<int, UpdateFieldInfo>>();
            UpdateFieldNameDictionary = new Dictionary<Type, Dictionary<string, int>>();

            if (!LoadUFDictionariesInto(UpdateFieldDictionary, UpdateFieldNameDictionary))
                Log.Print(LogType.Error, "Could not load update fields for current modern version.");
            if (!LoadOpcodeDictionaries())
                Log.Print(LogType.Error, "Could not load opcodes for current modern version.");
        }

        private static readonly Dictionary<uint, Opcode> CurrentToUniversalOpcodeDictionary = new();
        private static readonly Dictionary<Opcode, uint> UniversalToCurrentOpcodeDictionary = new();

        private static bool LoadOpcodeDictionaries()
        {
            Type enumType = Opcodes.GetOpcodesEnumForVersion(Build);
            if (enumType == null)
                return false;

            foreach (var item in Enum.GetValues(enumType))
            {
                string oldOpcodeName = Enum.GetName(enumType, item);
                Opcode universalOpcode = Opcodes.GetUniversalOpcode(oldOpcodeName);
                if (universalOpcode == Opcode.MSG_NULL_ACTION &&
                    oldOpcodeName != "MSG_NULL_ACTION")
                {
                    Log.Print(LogType.Error, $"Opcode {oldOpcodeName} is missing from the universal opcode enum!");
                    continue;
                }

                CurrentToUniversalOpcodeDictionary.Add((uint)item, universalOpcode);
                UniversalToCurrentOpcodeDictionary.Add(universalOpcode, (uint)item);
            }

            if (CurrentToUniversalOpcodeDictionary.Count < 1)
                return false;

            Log.Print(LogType.Server, $"Loaded {CurrentToUniversalOpcodeDictionary.Count} modern opcodes.");
            return true;
        }

        public static Opcode GetUniversalOpcode(uint opcode)
        {
            Opcode universalOpcode;
            if (CurrentToUniversalOpcodeDictionary.TryGetValue(opcode, out universalOpcode))
                return universalOpcode;
            return Opcode.MSG_NULL_ACTION;
        }

        public static uint GetCurrentOpcode(Opcode universalOpcode)
        {
            uint opcode;
            if (UniversalToCurrentOpcodeDictionary.TryGetValue(universalOpcode, out opcode))
                return opcode;
            return 0;
        }

        private static readonly Dictionary<Type, SortedList<int, UpdateFieldInfo>> UpdateFieldDictionary;
        private static readonly Dictionary<Type, Dictionary<string, int>> UpdateFieldNameDictionary;

        public static ClientVersionBuild GetUpdateFieldsDefiningBuild()
        {
            return GetUpdateFieldsDefiningBuild(Build);
        }

        public static ClientVersionBuild GetUpdateFieldsDefiningBuild(ClientVersionBuild version)
        {
            return version == ClientVersionBuild.V3_4_3_54261 ? version : ClientVersionBuild.Zero;
        }

        private static bool LoadUFDictionariesInto(Dictionary<Type, SortedList<int, UpdateFieldInfo>> dicts,
            Dictionary<Type, Dictionary<string, int>> nameToValueDict)
        {
            Type[] enumTypes =
            {
                typeof(ObjectField), typeof(ItemField), typeof(ContainerField), typeof(AzeriteEmpoweredItemField), typeof(AzeriteItemField), typeof(UnitField),
                typeof(PlayerField), typeof(ActivePlayerField), typeof(GameObjectField), typeof(DynamicObjectField),
                typeof(CorpseField), typeof(AreaTriggerField), typeof(SceneObjectField), typeof(ConversationField),
                typeof(ObjectDynamicField), typeof(ItemDynamicField), typeof(ContainerDynamicField), typeof(AzeriteEmpoweredItemDynamicField), typeof(AzeriteItemDynamicField), typeof(UnitDynamicField),
                typeof(PlayerDynamicField), typeof(ActivePlayerDynamicField), typeof(GameObjectDynamicField), typeof(DynamicObjectDynamicField),
                typeof(CorpseDynamicField), typeof(AreaTriggerDynamicField), typeof(SceneObjectDynamicField), typeof(ConversationDynamicField)
            };

            ClientVersionBuild ufDefiningBuild = GetUpdateFieldsDefiningBuild(Build);
            System.Diagnostics.Trace.Assert(ufDefiningBuild != ClientVersionBuild.Zero);

            bool loaded = false;
            foreach (Type enumType in enumTypes)
            {
                string vTypeString =
                    $"DalaranProxy.World.Enums.{ufDefiningBuild.ToString()}.{enumType.Name}";
                Type vEnumType = Assembly.GetExecutingAssembly().GetType(vTypeString);
                if (vEnumType == null)
                {
                    vTypeString =
                        $"DalaranProxy.World.Enums.{ufDefiningBuild.ToString()}.{enumType.Name}";
                    vEnumType = Assembly.GetExecutingAssembly().GetType(vTypeString);
                    if (vEnumType == null)
                        continue;   // versions prior to 4.3.0 do not have AreaTriggerField
                }

                Array vValues = Enum.GetValues(vEnumType);
                var vNames = Enum.GetNames(vEnumType);

                var result = new SortedList<int, UpdateFieldInfo>(vValues.Length);
                var namesResult = new Dictionary<string, int>(vNames.Length);

                for (int i = 0; i < vValues.Length; ++i)
                {
                    var format = enumType.GetMember(vNames[i])
                        .SelectMany(member => member.GetCustomAttributes(typeof(UpdateFieldAttribute), false))
                        .Where(attribute => ((UpdateFieldAttribute)attribute).Version <= Build)
                        .OrderByDescending(attribute => ((UpdateFieldAttribute)attribute).Version)
                        .Select(attribute => ((UpdateFieldAttribute)attribute).UFAttribute)
                        .DefaultIfEmpty(UpdateFieldType.Default).First();

                    result.Add((int)vValues.GetValue(i), new UpdateFieldInfo() { Value = (int)vValues.GetValue(i), Name = vNames[i], Size = 0, Format = format });
                    namesResult.Add(vNames[i], (int)vValues.GetValue(i));
                }

                for (var i = 0; i < result.Count - 1; ++i)
                    result.Values[i].Size = result.Keys[i + 1] - result.Keys[i];

                dicts.Add(enumType, result);
                nameToValueDict.Add(enumType, namesResult);
                loaded = true;
            }

            return loaded;
        }

        public static int GetUpdateField<T>(T field) // where T: System.Enum // C# 7.3
        {
            Dictionary<string, int> byNamesDict;
            if (UpdateFieldNameDictionary.TryGetValue(typeof(T), out byNamesDict))
            {
                int fieldValue;
                if (byNamesDict.TryGetValue(field.ToString(), out fieldValue))
                    return fieldValue;
            }

            return -1;
        }

        public static string GetUpdateFieldName<T>(int field) // where T: System.Enum // C# 7.3
        {
            SortedList<int, UpdateFieldInfo> infoDict;
            if (UpdateFieldDictionary.TryGetValue(typeof(T), out infoDict))
            {
                if (infoDict.Count != 0)
                {
                    var index = infoDict.BinarySearch(field);
                    if (index >= 0)
                        return infoDict.Values[index].Name;

                    index = ~index - 1;
                    var start = infoDict.Keys[index];
                    return infoDict.Values[index].Name + " + " + (field - start);
                }
            }

            return field.ToString(CultureInfo.InvariantCulture);
        }

        public static UpdateFieldInfo GetUpdateFieldInfo<T>(int field) // where T: System.Enum // C# 7.3
        {
            SortedList<int, UpdateFieldInfo> infoDict;
            if (UpdateFieldDictionary.TryGetValue(typeof(T), out infoDict))
            {
                if (infoDict.Count != 0)
                {
                    var index = infoDict.BinarySearch(field);
                    if (index >= 0)
                        return infoDict.Values[index];

                    return infoDict.Values[~index - 1];
                }
            }

            return null;
        }

        public static Type GetResponseCodesEnum()
        {
            return typeof(World.Enums.V3_4_3_54261.ResponseCodes);
        }

        public static byte ExpansionVersion { get; private set; }
        public static byte MajorVersion { get; private set; }
        public static byte MinorVersion { get; private set; }

        public static ClientVersionBuild Build { get; private set; }

        public static int BuildInt => (int)Build;

        public static string VersionString => Build.ToString();

        private static byte GetExpansionVersion()
        {
            string str = VersionString;
            str = str.Replace("V", "");
            str = str.Substring(0, str.IndexOf("_"));
            return (byte)UInt32.Parse(str);
        }
        private static byte GetMajorPatchVersion()
        {
            string str = VersionString;
            str = str.Substring(str.IndexOf('_') + 1);
            str = str.Substring(0, str.IndexOf("_"));
            return (byte)UInt32.Parse(str);
        }
        private static byte GetMinorPatchVersion()
        {
            string str = VersionString;
            str = str.Substring(str.IndexOf('_') + 1);
            str = str.Substring(str.IndexOf('_') + 1);
            str = str.Substring(0, str.IndexOf("_"));
            return (byte)UInt32.Parse(str);
        }

        public static bool AddedInVersion(byte expansion, byte major, byte minor)
        {
            if (ExpansionVersion < expansion)
                return false;

            if (ExpansionVersion > expansion)
                return true;

            if (MajorVersion < major)
                return false;

            if (MajorVersion > major)
                return true;

            return MinorVersion >= minor;
        }

        public static bool AddedInVersion(byte retailExpansion, byte retailMajor, byte retailMinor, byte classicEraExpansion, byte classicEraMajor, byte classicEraMinor, byte classicExpansion, byte classicMajor, byte classicMinor)
        {
            if (ExpansionVersion == 1)
                return AddedInVersion(classicEraExpansion, classicEraMajor, classicEraMinor);
            else if (ExpansionVersion == 2 || ExpansionVersion == 3)
                return AddedInVersion(classicExpansion, classicMajor, classicMinor);

            return AddedInVersion(retailExpansion, retailMajor, retailMinor);
        }

        public static bool RemovedInVersion(byte retailExpansion, byte retailMajor, byte retailMinor, byte classicEraExpansion, byte classicEraMajor, byte classicEraMinor, byte classicExpansion, byte classicMajor, byte classicMinor)
        {
            return !AddedInVersion(retailExpansion, retailMajor, retailMinor, classicEraExpansion, classicEraMajor, classicEraMinor, classicExpansion, classicMajor, classicMinor);
        }

        public static bool AddedInClassicVersion(byte classicEraExpansion, byte classicEraMajor, byte classicEraMinor, byte classicExpansion, byte classicMajor, byte classicMinor)
        {
            if (ExpansionVersion == 1)
                return AddedInVersion(classicEraExpansion, classicEraMajor, classicEraMinor);
            else if (ExpansionVersion == 2 || ExpansionVersion == 3)
                return AddedInVersion(classicExpansion, classicMajor, classicMinor);

            return false;
        }

        public static bool RemovedInClassicVersion(byte classicEraExpansion, byte classicEraMajor, byte classicEraMinor, byte classicExpansion, byte classicMajor, byte classicMinor)
        {
            return !AddedInClassicVersion(classicEraExpansion, classicEraMajor, classicEraMinor, classicExpansion, classicMajor, classicMinor);
        }

        public static bool IsVersion(byte expansion, byte major, byte minor)
        {
            return ExpansionVersion == expansion && MajorVersion == major && MinorVersion == minor;
        }

        public static bool InVersion(ClientVersionBuild build1, ClientVersionBuild build2)
        {
            return AddedInVersion(build1) && RemovedInVersion(build2);
        }

        public static bool AddedInVersion(ClientVersionBuild build)
        {
            return Build >= build;
        }

        public static bool RemovedInVersion(ClientVersionBuild build)
        {
            return Build < build;
        }

        public static bool IsClassicVersionBuild()
        {
            return ExpansionVersion == 1 && MajorVersion >= 13 ||
                   ExpansionVersion == 2 && MajorVersion >= 5 ||
                   ExpansionVersion == 3 && MajorVersion >= 4;
        }

        public static int GetAccountDataCount()
        {
            return 13;
        }

        public static int GetPowerCountForClientVersion()
        {
            return 10;
        }

        public static uint GetGameObjectStateAnimId()
        {
            return 0;
        }

 public static byte AdjustInventorySlot(byte slot)
{
    // Equipped bag containers: Modern 30-33 → WotLK 19-22
    if (slot >= World.Enums.Modern.InventorySlots.BagStart && slot < World.Enums.Modern.InventorySlots.BagEnd)
    {
        return (byte)(slot - World.Enums.Modern.InventorySlots.BagStart + World.Enums.WotLK.InventorySlots.BagStart);
    }

    // Backpack slots: Modern 35-50 → WotLK 23-38
    if (slot >= World.Enums.Modern.InventorySlots.ItemStart && slot < World.Enums.Modern.InventorySlots.ItemEnd)
    {
        return (byte)(slot - World.Enums.Modern.InventorySlots.ItemStart + World.Enums.WotLK.InventorySlots.ItemStart);
    }

    // Bank item slots: Modern 59-86 → WotLK 39-66
    if (slot >= World.Enums.Modern.InventorySlots.BankItemStart && slot < World.Enums.Modern.InventorySlots.BankItemEnd)
    {
        return (byte)(slot - World.Enums.Modern.InventorySlots.BankItemStart + World.Enums.WotLK.InventorySlots.BankItemStart);
    }

    // Bank bag containers: Modern 87-93 → WotLK 67-73
    if (slot >= World.Enums.Modern.InventorySlots.BankBagStart && slot < World.Enums.Modern.InventorySlots.BankBagEnd)
    {
        return (byte)(slot - World.Enums.Modern.InventorySlots.BankBagStart + World.Enums.WotLK.InventorySlots.BankBagStart);
    }

    // Buyback slots: Modern 94-105 → WotLK 74-85
    if (slot >= World.Enums.Modern.InventorySlots.BuybackStart && slot < World.Enums.Modern.InventorySlots.BuybackEnd)
    {
        return (byte)(slot - World.Enums.Modern.InventorySlots.BuybackStart + World.Enums.WotLK.InventorySlots.BuybackStart);
    }

    // Keyring slots: Modern 106-137 → WotLK 86-117
    if (slot >= World.Enums.Modern.InventorySlots.KeyringStart && slot < World.Enums.Modern.InventorySlots.KeyringEnd)
    {
        return (byte)(slot - World.Enums.Modern.InventorySlots.KeyringStart + World.Enums.WotLK.InventorySlots.KeyringStart);
    }

    // Equipment slots [0-18] - no change needed
    return slot;
}
        public static void ConvertAuraFlags(ushort oldFlags, byte slot, out AuraFlagsModern newFlags, out uint activeFlags)
        {
            activeFlags = 0;
            newFlags = AuraFlagsModern.None;

            if (oldFlags.HasAnyFlag(AuraFlagsWotLK.Negative))
                newFlags |= AuraFlagsModern.Negative;
            else if (oldFlags.HasAnyFlag(AuraFlagsWotLK.Positive))
                newFlags |= (AuraFlagsModern.Positive | AuraFlagsModern.Cancelable);

            if (oldFlags.HasAnyFlag(AuraFlagsWotLK.NoCaster))
                newFlags |= AuraFlagsModern.NoCaster;
            if (oldFlags.HasAnyFlag(AuraFlagsWotLK.Duration))
                newFlags |= AuraFlagsModern.Duration;

            if (oldFlags.HasAnyFlag(AuraFlagsWotLK.EffectIndex0))
                activeFlags |= 1;
            if (oldFlags.HasAnyFlag(AuraFlagsWotLK.EffectIndex1))
                activeFlags |= 2;
            if (oldFlags.HasAnyFlag(AuraFlagsWotLK.EffectIndex2))
                activeFlags |= 4;
        }

        public static uint GetArenaTeamSizeFromIndex(uint index)
        {
            switch (index)
            {
                case 0:
                    return 2;
                case 1:
                    return 3;
                case 2:
                    return 5;
            }
            return 0;
        }

        public static uint GetArenaTeamIndexFromSize(uint size)
        {
            switch (size)
            {
                case 2:
                    return 0;
                case 3:
                    return 1;
                case 5:
                    return 2;
            }
            return 0;
        }

        public static byte ConvertResponseCodesValue(byte legacyValue)
        {
            string legacyName = Enum.ToObject(LegacyVersion.GetResponseCodesEnum(), legacyValue).ToString();
            byte modernValue = (byte)Enum.Parse(GetResponseCodesEnum(), legacyName);
            return modernValue;
        }

        public static byte ConvertSocketColor(byte legacyValue)
        {
            return (byte)Enum.Parse(typeof(SocketColorModern), ((SocketColorLegacy)legacyValue).ToString());
        }
    }
}

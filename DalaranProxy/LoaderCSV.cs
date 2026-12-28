using System;
using System.Collections.Generic;
using System.IO;
using DalaranProxy.World;
using Microsoft.VisualBasic.FileIO;

namespace DalaranProxy;

public class LoaderCSV
{
    public static List<ItemRecord> LoadItemRecords(string csvPath)
    {
        var items = new List<ItemRecord>();
        using (TextFieldParser csvParser = new TextFieldParser(csvPath))
        {
            csvParser.CommentTokens = new string[] { "#" };
            csvParser.SetDelimiters(new string[] { "," });
            csvParser.HasFieldsEnclosedInQuotes = false;

            // Skip the row with the column names
            csvParser.ReadLine();

            uint counter = 0;
            while (!csvParser.EndOfData)
            {
                counter++;

                string[] fields = csvParser.ReadFields();

                ItemRecord row = new();
                row.Id = Int32.Parse(fields[0]);
                row.ClassId = Byte.Parse(fields[1]);
                row.SubclassId = Byte.Parse(fields[2]);
                row.Material = Byte.Parse(fields[3]);
                row.InventoryType = SByte.Parse(fields[4]);
                row.RequiredLevel = Int32.Parse(fields[5]);
                row.SheatheType = Byte.Parse(fields[6]);
                row.RandomProperty = UInt16.Parse(fields[7]);
                row.ItemRandomSuffixGroupId = UInt16.Parse(fields[8]);
                row.SoundOverrideSubclassId = SByte.Parse(fields[9]);
                row.ScalingStatDistributionId = UInt16.Parse(fields[10]);
                row.IconFileDataId = Int32.Parse(fields[11]);
                row.ItemGroupSoundsId = Byte.Parse(fields[12]);
                row.ContentTuningId = Int32.Parse(fields[13]);
                row.MaxDurability = UInt32.Parse(fields[14]);
                row.AmmoType = Byte.Parse(fields[15]);
                // fields[16] is ScalingStatValue
                row.DamageType[0] = Byte.Parse(fields[17]);
                row.DamageType[1] = Byte.Parse(fields[18]);
                row.DamageType[2] = Byte.Parse(fields[19]);
                row.DamageType[3] = Byte.Parse(fields[20]);
                row.DamageType[4] = Byte.Parse(fields[21]);
                row.Resistances[0] = Int16.Parse(fields[22]);
                row.Resistances[1] = Int16.Parse(fields[23]);
                row.Resistances[2] = Int16.Parse(fields[24]);
                row.Resistances[3] = Int16.Parse(fields[25]);
                row.Resistances[4] = Int16.Parse(fields[26]);
                row.Resistances[5] = Int16.Parse(fields[27]);
                row.Resistances[6] = Int16.Parse(fields[28]);
                row.MinDamage[0] = UInt16.Parse(fields[29]);
                row.MinDamage[1] = UInt16.Parse(fields[30]);
                row.MinDamage[2] = UInt16.Parse(fields[31]);
                row.MinDamage[3] = UInt16.Parse(fields[32]);
                row.MinDamage[4] = UInt16.Parse(fields[33]);
                row.MaxDamage[0] = UInt16.Parse(fields[34]);
                row.MaxDamage[1] = UInt16.Parse(fields[35]);
                row.MaxDamage[2] = UInt16.Parse(fields[36]);
                row.MaxDamage[3] = UInt16.Parse(fields[37]);
                row.MaxDamage[4] = UInt16.Parse(fields[38]);
                items.Add(row);
            }
        }
        return items;
    }
}
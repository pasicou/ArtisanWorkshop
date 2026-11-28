using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEngine;

namespace ArtisanWorkshop
{
    internal static class GridPackingTemplates
    {
        internal const string FileName = "grid-packing-templates.tsv";
        private static Table[] tables = Array.Empty<Table>();

        internal static void Load()
        {
            try
            {
                string text = ModHelper.ReadModFileText(ModEntry.Id, FileName);
                if (text == null) throw new FormatException("Missing template table.");
                var loaded = new List<Table>();
                using (var reader = new StringReader(text))
                {
                    if (reader.ReadLine() != "# grid-packing-templates v1")
                        throw new FormatException("Unknown template table format.");
                    for (string line = reader.ReadLine(); line != null; line = reader.ReadLine())
                        if (line.Length != 0) loaded.Add(new Table(line.Split('\t')));
                }
                tables = loaded.ToArray();
            }
            catch (Exception error)
            {
                Reset();
                Debug.LogWarning("[ArtisanWorkshop] " + FileName + ": " + error.Message);
            }
        }

        internal static void Reset() => tables = Array.Empty<Table>();

        internal static Selection Bind(int width, int height, string[] keys)
        {
            foreach (Table table in tables)
            {
                if (table.Width != width || table.Height != height || keys.Length > table.Keys.Length) continue;
                var stockIndices = new int[table.Keys.Length];
                int matched = 0;
                for (int kind = 0; kind < table.Keys.Length; kind++)
                {
                    stockIndices[kind] = Array.IndexOf(keys, table.Keys[kind]);
                    if (stockIndices[kind] >= 0) matched++;
                }
                if (matched == keys.Length) return new Selection(table, stockIndices);
            }
            return null;
        }

        internal sealed class Selection
        {
            private readonly Table table;
            private readonly int[] stockIndices;

            internal Selection(Table table, int[] stockIndices)
            {
                this.table = table;
                this.stockIndices = stockIndices;
            }

            internal GridPacking.Placement[] FindBest(int[] available)
            {
                byte[] records = table.Records;
                int kinds = stockIndices.Length;
                int availableArea = 0;
                for (int kind = 0; kind < kinds; kind++)
                    if (stockIndices[kind] >= 0) availableArea += available[stockIndices[kind]] * table.Areas[kind];
                if (availableArea < table.Minimum) return null;
                // Rows are ordered by fill, then by descending counts of larger shapes.
                for (int row = 0; row < records.Length;)
                {
                    int data = row + kinds + 1;
                    bool feasible = records[row + kinds] == 1;
                    bool fits = feasible;
                    int count = 0;
                    for (int kind = 0; kind < kinds; kind++)
                    {
                        int needed = records[row + kind];
                        count += needed;
                        int index = stockIndices[kind];
                        if (needed > (index < 0 ? 0 : available[index])) fits = false;
                    }
                    if (fits)
                    {
                        var layout = new GridPacking.Placement[count];
                        int item = 0;
                        for (int kind = 0; kind < kinds; kind++)
                        {
                            for (int i = 0; i < records[row + kind]; i++)
                            {
                                int position = records[data++];
                                int transform = records[data++];
                                layout[item++] = new GridPacking.Placement(stockIndices[kind],
                                    position % table.Width, position / table.Width, transform & 3, (transform & 4) != 0);
                            }
                        }
                        return layout;
                    }
                    row = data + (feasible ? count * 2 : 0);
                }
                return null;
            }
        }

        internal sealed class Table
        {
            internal readonly int Width, Height, Minimum;
            internal readonly string[] Keys;
            internal readonly int[] Areas;
            internal readonly byte[] Records;

            internal Table(string[] fields)
            {
                if (fields.Length != 4) throw new FormatException("Invalid template table columns.");
                Width = int.Parse(fields[0], CultureInfo.InvariantCulture);
                Height = int.Parse(fields[1], CultureInfo.InvariantCulture);
                if (Width < 1 || Height < 1 || (long)Width * Height > 36)
                    throw new FormatException("Invalid template box dimensions.");
                int capacity = Width * Height;
                Minimum = (capacity * 9 + 9) / 10;

                string[] descriptors = fields[2].Split(',');
                Keys = new string[descriptors.Length];
                Areas = new int[Keys.Length];
                var distinct = new HashSet<string>(StringComparer.Ordinal);
                for (int kind = 0; kind < descriptors.Length; kind++)
                {
                    string[] descriptor = descriptors[kind].Split(':');
                    if (descriptor.Length != 2) throw new FormatException("Invalid template shape descriptor.");
                    int width = int.Parse(descriptor[0], CultureInfo.InvariantCulture);
                    string cells = descriptor[1];
                    if (width < 1 || cells.Length == 0 || cells.Length > capacity || cells.Length % width != 0)
                        throw new FormatException("Invalid template shape dimensions.");
                    foreach (char cell in cells)
                    {
                        if (cell != '0' && cell != '1') throw new FormatException("Invalid template shape cell.");
                        if (cell == '1') Areas[kind]++;
                    }
                    Keys[kind] = GridPacking.ShapeKey(new GridShapeBuilder().SetData(cells, width));
                    if (Areas[kind] == 0 || !distinct.Add(Keys[kind]))
                        throw new FormatException("Empty or repeated template shape.");
                }

                Records = Convert.FromBase64String(fields[3]);
                if (Records.Length == 0) throw new FormatException("Empty template records.");
                int kinds = Keys.Length;
                for (int offset = 0; offset < Records.Length;)
                {
                    if (Records.Length - offset <= kinds) throw new FormatException("Truncated template counts.");
                    int fill = 0;
                    int count = 0;
                    for (int kind = 0; kind < kinds; kind++)
                    {
                        int needed = Records[offset++];
                        count += needed;
                        fill += needed * Areas[kind];
                    }
                    if (fill < Minimum || fill > capacity) throw new FormatException("Invalid template fill.");
                    int status = Records[offset++];
                    if (status == 0) continue;
                    if (status != 1 || Records.Length - offset < count * 2)
                        throw new FormatException("Invalid template placements.");
                    for (int item = 0; item < count; item++)
                        if (Records[offset++] >= capacity || Records[offset++] > 7)
                            throw new FormatException("Invalid template position or transform.");
                }
            }
        }
    }
}

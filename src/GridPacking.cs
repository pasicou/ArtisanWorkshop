using System;
using System.Collections.Generic;

namespace ArtisanWorkshop
{
    internal sealed class GridPacking
    {
        internal readonly struct Placement
        {
            internal readonly int Kind, X, Y, Orientation;
            internal readonly bool Flipped;

            internal Placement(int kind, int x, int y, int orientation, bool flipped)
            {
                Kind = kind;
                X = x;
                Y = y;
                Orientation = orientation;
                Flipped = flipped;
            }
        }

        private readonly struct Option
        {
            internal readonly Placement Placement;
            internal readonly ulong Cells;

            internal Option(Placement placement, ulong cells)
            {
                Placement = placement;
                Cells = cells;
            }
        }

        internal static string ShapeKey(GridShape shape)
        {
            var cells = new char[shape.width * shape.height];
            for (int y = 0; y < shape.height; y++)
                for (int x = 0; x < shape.width; x++)
                    cells[y * shape.width + x] = (char)shape.GetLocal(x, y);
            return shape.width + ":" + shape.GetOutsideBounds() + ":" + new string(cells);
        }

        // A grid pack is ready to ship once its items cover nine tenths of the cells, rounded up.
        internal static int ReadyCells(int capacity) => (capacity * 9 + 9) / 10;

        internal static int GetArea(GridShape shape)
        {
            int area = 0;
            for (int y = 0; y < shape.height; y++)
                for (int x = 0; x < shape.width; x++)
                    if (shape.GetLocal(x, y) == 1) area++;
            return area;
        }

        internal static bool SameFootprint(GridShape shape, GridShape other)
        {
            if (shape == null || shape.width != other.width || shape.height != other.height ||
                shape.GetOutsideBounds() != other.GetOutsideBounds()) return false;
            for (int y = 0; y < shape.height; y++)
                for (int x = 0; x < shape.width; x++)
                    if (shape.GetLocal(x, y) != other.GetLocal(x, y)) return false;
            return true;
        }

        private readonly int capacity;
        private readonly int[] areas;
        private readonly List<Option>[] byCell;
        private readonly Dictionary<string, Placement[]> layouts = new Dictionary<string, Placement[]>();
        private const int MaxCachedLayouts = 4096;

        internal GridPacking(int width, int height, GridShape[] shapes, int[] areas)
        {
            capacity = width * height;
            this.areas = areas;
            byCell = new List<Option>[capacity];
            for (int i = 0; i < capacity; i++) byCell[i] = new List<Option>();
            for (int kind = 0; kind < shapes.Length; kind++)
            {
                var shape = new GridShapeBuilder(shapes[kind]);
                var seen = new HashSet<ulong>();
                for (int flip = 0; flip < 2; flip++)
                {
                    for (int rotation = 0; rotation < 4; rotation++)
                    {
                        shape.SetTransform(0, 0, flip != 0, rotation);
                        for (int y = 0; y + shape.globalHeight <= height; y++)
                        {
                            for (int x = 0; x + shape.globalWidth <= width; x++)
                            {
                                ulong cells = 0;
                                for (int sy = 0; sy < shape.globalHeight; sy++)
                                    for (int sx = 0; sx < shape.globalWidth; sx++)
                                        if (shape.shape.Get(sx, sy) == 1) cells |= 1UL << ((y + sy) * width + x + sx);
                                if (!seen.Add(cells)) continue;
                                var option = new Option(new Placement(kind, x, y, rotation, flip != 0), cells);
                                for (int cell = 0; cell < capacity; cell++)
                                    if ((cells & (1UL << cell)) != 0) byCell[cell].Add(option);
                            }
                        }
                    }
                }
            }
        }

        // A null step means the caller can yield. A non-null step is the best feasible layout.
        internal IEnumerable<Placement[]> FindBest(int[] available, bool requireFull = false)
        {
            var reachable = new ulong[areas.Length + 1];
            reachable[areas.Length] = 1;
            for (int i = areas.Length - 1; i >= 0; i--)
                for (int n = 0; n <= Math.Min(available[i], capacity / areas[i]); n++)
                    reachable[i] |= reachable[i + 1] << (n * areas[i]);

            int minimum = requireFull ? capacity : ReadyCells(capacity);
            var counts = new int[areas.Length];
            for (int fill = capacity; fill >= minimum; fill--)
            {
                if ((reachable[0] & (1UL << fill)) == 0) continue;
                foreach (int[] combination in Combinations(available, reachable, counts, 0, fill))
                {
                    string key = string.Join(",", combination);
                    if (!layouts.TryGetValue(key, out Placement[] layout))
                    {
                        var search = new Search(this, combination, capacity - fill);
                        while (!search.Step(256)) yield return null;
                        layout = search.Layout;
                        // Two machines can finish searching the same combination on different frames.
                        if (layouts.Count < MaxCachedLayouts) layouts[key] = layout;
                    }
                    if (layout != null)
                    {
                        yield return layout;
                        yield break;
                    }
                    yield return null;
                }
            }
        }

        private IEnumerable<int[]> Combinations(int[] available, ulong[] reachable, int[] counts, int kind, int remaining)
        {
            if (kind == counts.Length)
            {
                yield return counts;
                yield break;
            }

            int area = areas[kind];
            for (int n = Math.Min(available[kind], remaining / area); n >= 0; n--)
            {
                int rest = remaining - n * area;
                if ((reachable[kind + 1] & (1UL << rest)) == 0) continue;
                counts[kind] = n;
                foreach (int[] combination in Combinations(available, reachable, counts, kind + 1, rest))
                    yield return combination;
            }
        }

        private sealed class Search
        {
            private const int MaxFailedStates = 32768;
            private readonly GridPacking packing;
            private readonly ulong full;
            private readonly int[] remaining;
            private readonly ulong[] weights;
            private readonly State[] stack;
            private readonly List<Placement> placed = new List<Placement>();
            private readonly HashSet<(ulong Occupied, ulong Counts)> failed = new HashSet<(ulong, ulong)>();
            private int depth;

            internal Placement[] Layout { get; private set; }

            private struct State
            {
                internal ulong Occupied, Counts;
                internal int Holes, Next, Cell, AddedKind;
            }

            internal Search(GridPacking packing, int[] counts, int holes)
            {
                this.packing = packing;
                full = (1UL << packing.capacity) - 1;
                remaining = (int[])counts.Clone();
                weights = new ulong[counts.Length];
                ulong product = 1;
                for (int i = 0; i < counts.Length; i++)
                {
                    weights[i] = product;
                    product *= (ulong)counts[i] + 1;
                }
                stack = new State[packing.capacity + 1];
                stack[0] = new State { Counts = product - 1, Holes = holes, AddedKind = -1 };
            }

            internal bool Step(int budget)
            {
                while (budget-- > 0)
                {
                    ref State state = ref stack[depth];
                    if (state.Counts == 0)
                    {
                        Layout = placed.ToArray();
                        return true;
                    }

                    if (state.Next == 0)
                    {
                        if (failed.Contains((state.Occupied, state.Counts)))
                        {
                            Pop();
                            continue;
                        }
                        ulong free = full & ~state.Occupied;
                        int cell = 0;
                        while ((free & 1UL) == 0)
                        {
                            cell++;
                            free >>= 1;
                        }
                        state.Cell = cell;
                    }

                    var options = packing.byCell[state.Cell];
                    if (state.Next < options.Count)
                    {
                        Option option = options[state.Next++];
                        int kind = option.Placement.Kind;
                        if (remaining[kind] == 0 || (option.Cells & state.Occupied) != 0) continue;
                        remaining[kind]--;
                        placed.Add(option.Placement);
                        stack[++depth] = new State
                        {
                            Occupied = state.Occupied | option.Cells,
                            Counts = state.Counts - weights[kind],
                            Holes = state.Holes,
                            AddedKind = kind
                        };
                        continue;
                    }

                    if (state.Next == options.Count && state.Holes > 0)
                    {
                        state.Next++;
                        stack[++depth] = new State
                        {
                            Occupied = state.Occupied | (1UL << state.Cell),
                            Counts = state.Counts,
                            Holes = state.Holes - 1,
                            AddedKind = -1
                        };
                        continue;
                    }

                    if (failed.Count < MaxFailedStates) failed.Add((state.Occupied, state.Counts));
                    if (depth == 0) return true;
                    Pop();
                }
                return false;
            }

            private void Pop()
            {
                int kind = stack[depth--].AddedKind;
                if (kind < 0) return;
                remaining[kind]++;
                placed.RemoveAt(placed.Count - 1);
            }
        }
    }
}

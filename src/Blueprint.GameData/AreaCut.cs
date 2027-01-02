namespace Blueprint.GameData;

/// <summary>What is left of many boxes together once others are cut out of them (a roboport's green round its orange).</summary>
public static class AreaCut
{
    /// <summary>Boxes that don't overlap, covering all of <paramref name="boxes"/> that none of <paramref name="cut"/> covers.</summary>
    public static List<Box> Without(IReadOnlyList<Box> boxes, IReadOnlyList<Box> cut)
    {
        var all = boxes.Concat(cut).ToList();
        double[] xs = all.SelectMany(b => new[] { b.Left, b.Right }).Distinct().Order().ToArray();
        double[] ys = all.SelectMany(b => new[] { b.Top, b.Bottom }).Distinct().Order().ToArray();
        // How many boxes begin less end at each corner of the grid their edges make; summed along both ways, how many cover each cell.
        int[,] Count(IReadOnlyList<Box> of)
        {
            var n = new int[ys.Length + 1, xs.Length + 1];
            foreach (var b in of)
            {
                int l = Array.BinarySearch(xs, b.Left), r = Array.BinarySearch(xs, b.Right), t = Array.BinarySearch(ys, b.Top), d = Array.BinarySearch(ys, b.Bottom);
                n[t, l]++;
                n[t, r]--;
                n[d, l]--;
                n[d, r]++;
            }
            for (int y = 0; y < ys.Length; y++)
                for (int x = 0; x < xs.Length; x++)
                    n[y, x] += (y > 0 ? n[y - 1, x] : 0) + (x > 0 ? n[y, x - 1] : 0) - (y > 0 && x > 0 ? n[y - 1, x - 1] : 0);
            return n;
        }
        int[,] covered = Count(boxes), taken = Count(cut);
        var result = new List<Box>();
        var open = new Dictionary<(int From, int To), int>(); // runs of the row above, by their box's place in the result
        for (int y = 0; y + 1 < ys.Length; y++)
        {
            var row = new Dictionary<(int From, int To), int>();
            for (int x = 0; x + 1 < xs.Length; x++)
            {
                if (covered[y, x] <= 0 || taken[y, x] > 0) continue;
                int from = x;
                while (x + 1 < xs.Length && covered[y, x] > 0 && taken[y, x] <= 0) x++;
                // A run as wide as one just above it makes its box longer instead of a new one.
                if (open.TryGetValue((from, x), out int at)) result[at] = result[at] with { Bottom = ys[y + 1] };
                else
                {
                    at = result.Count;
                    result.Add(new Box(xs[from], ys[y], xs[x], ys[y + 1]));
                }
                row[(from, x)] = at;
            }
            open = row;
        }
        return result;
    }
}

using Blueprint.Format;
using Blueprint.GameData;
using Blueprint.Render;

namespace Blueprint.App.Dev;

/// <summary>
/// Dev only: a big blueprint of random placeable entities packed densely in rows, so the speed test
/// doesn't depend on having a big real blueprint.
/// </summary>
public static class TestBlueprint
{
    public static BlueprintFile Generate(Prototypes prototypes, int count, int seed = 1)
    {
        var random = new Random(seed);
        var choices = prototypes.Placeable;
        var file = Format.Blueprint.CreateFile($"Test: {count} random entities");
        var blueprint = file.Blueprints[0].Blueprint;

        // Weight each kind by 1 / its area, so small entities (belts, inserters, pipes) are common,
        // as in real builds, and every kind covers about the same ground.
        double[] cumulative = new double[choices.Count];
        double total = 0;
        for (int i = 0; i < choices.Count; i++)
        {
            var b = choices[i].CollisionBox;
            total += 1 / (Scene.Footprint(b.Width) * Scene.Footprint(b.Height));
            cumulative[i] = total;
        }
        var picks = new List<(EntityInfo Info, int Direction, int W, int H)>(count);
        long area = 0;
        for (int n = 0; n < count; n++)
        {
            int pick = Array.BinarySearch(cumulative, random.NextDouble() * total);
            var info = choices[pick < 0 ? Math.Min(~pick, choices.Count - 1) : pick];
            int direction = random.Next(4) * 4;
            bool turned = direction is 4 or 12;
            int w = (int)Scene.Footprint(turned ? info.CollisionBox.Height : info.CollisionBox.Width);
            int h = (int)Scene.Footprint(turned ? info.CollisionBox.Width : info.CollisionBox.Height);
            picks.Add((info, direction, w, h));
            area += w * h;
        }

        // Rows of entities of the same height pack densely; the row width makes the whole roughly square.
        // (Kinds stay mixed within a height, since the sort keeps the random order of equals.)
        var ordered = picks.OrderByDescending(p => p.H).ToList();
        int rowWidth = Math.Max((int)Math.Sqrt(area * 1.05), ordered.Max(p => p.W));
        int x = 0, y = 0, rowHeight = 0;
        foreach (var (info, direction, w, h) in ordered)
        {
            if (x + w > rowWidth)
            {
                x = 0;
                y += rowHeight;
                rowHeight = 0;
            }
            // The entity's centre is the centre of its tiles (whole for even sizes, .5 for odd).
            blueprint.AddEntity(info.Name, x + w / 2.0, y + h / 2.0, direction);
            x += w;
            rowHeight = Math.Max(rowHeight, h);
        }
        return file;
    }
}

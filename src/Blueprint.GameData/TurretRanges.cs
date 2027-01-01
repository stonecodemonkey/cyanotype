using System.Globalization;
using System.Text.Json;

namespace Blueprint.GameData;

/// <summary>How far a turret fires (docs/turret-range.md §2), in tiles from its position.</summary>
/// <param name="Max">Its <c>range</c>.</param>
/// <param name="Min">What it can't fire nearer than (<c>min_range</c>); quality and research leave it as it is.</param>
/// <param name="Arc">The part of a circle it fires in, round the way it faces: 1 for all of it, else at most a half.</param>
/// <param name="Artillery">An artillery turret or wagon: its range grows with research, and it is drawn fainter.</param>
public sealed record TurretRange(double Max, double Min, double Arc, bool Artillery);

/// <summary>Turrets' ranges from the game data, and the shape the game draws for them, as its own pictures show (tools/turret-range-look).</summary>
public static class TurretRanges
{
    /// <summary>A turret's or artillery wagon's range; null for anything else, and for one without a range. Artillery's is its gun's.</summary>
    internal static TurretRange? Read(string type, JsonElement p, JsonElement raw)
    {
        bool artillery = type is "artillery-turret" or "artillery-wagon";
        if (!artillery && type is not ("ammo-turret" or "electric-turret" or "fluid-turret" or "turret")) return null;
        if (artillery)
        {
            if (!p.TryGetProperty("gun", out var name) || name.ValueKind != JsonValueKind.String
                || !raw.TryGetProperty("gun", out var guns) || guns.ValueKind != JsonValueKind.Object
                || !guns.TryGetProperty(name.GetString()!, out p) || p.ValueKind != JsonValueKind.Object) return null;
        }
        if (!p.TryGetProperty("attack_parameters", out var attack) || attack.ValueKind != JsonValueKind.Object) return null;
        double Number(string key, double missing) =>
            attack.TryGetProperty(key, out var v) && v.ValueKind == JsonValueKind.Number ? v.GetDouble() : missing;
        double max = Number("range", 0), turn = Number("turn_range", 1);
        if (max <= 0) return null;
        // The API: none or less is the whole circle, and an arc of more than half is cut to half.
        double arc = turn is <= 0 or >= 1 ? 1 : Math.Min(turn, 0.5);
        return new TurretRange(max, Math.Max(0, Number("min_range", 0)), arc, artillery);
    }

    /// <summary>The range at a quality's multiplier and, for artillery, the research's modifier (0.3 a level).</summary>
    public static TurretRange At(TurretRange range, double quality, double research = 0) =>
        range with { Max = range.Max * quality * (range.Artillery ? 1 + research : 1) };

    /// <summary>What the status bar says while artillery's range shows; <paramref name="save"/>: the save whose research it is at, if any.</summary>
    public static string Status(TurretRange range, string? save) =>
        $"Artillery range {Math.Round(range.Max, 1).ToString(CultureInfo.InvariantCulture)} tiles, " + (save is null ? "without research" : $"as researched in {save}");

    /// <summary>
    /// The edges of a range, in world tiles, to be filled by the nonzero rule, many turrets' together. A full circle's
    /// inner edge runs the other way round from its outer, so what is too near stays clear unless another turret covers it.
    /// </summary>
    /// <param name="direction">The way the turret faces, in sixteenths of a turn from north.</param>
    public static IEnumerable<IReadOnlyList<(double X, double Y)>> Edges(TurretRange range, double x, double y, int direction)
    {
        if (range.Min >= range.Max) yield break;
        if (range.Arc >= 1)
        {
            yield return Curve(x, y, range.Max, 0, 2 * Math.PI);
            if (range.Min > 0) yield return Curve(x, y, range.Min, 2 * Math.PI, 0);
            yield break;
        }
        double facing = direction * Math.PI / 8, half = range.Arc * Math.PI;
        var edge = Curve(x, y, range.Max, facing - half, facing + half);
        if (range.Min > 0) edge.AddRange(Curve(x, y, range.Min, facing + half, facing - half));
        else edge.Add((x, y));
        yield return edge;
    }

    /// <summary>Points along a circle, clockwise from north by angle, close enough that no chord is a hundredth of a tile off it.</summary>
    private static List<(double X, double Y)> Curve(double x, double y, double radius, double from, double to)
    {
        double step = 2 * Math.Acos(1 - Math.Min(0.01 / radius, 0.5));
        int n = Math.Max(2, (int)Math.Ceiling(Math.Abs(to - from) / step));
        var points = new List<(double, double)>(n + 1);
        for (int i = 0; i <= n; i++)
        {
            double a = from + (to - from) * i / n;
            points.Add((x + radius * Math.Sin(a), y - radius * Math.Cos(a)));
        }
        return points;
    }
}

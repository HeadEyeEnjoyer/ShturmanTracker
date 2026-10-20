using Clipper2Lib;

namespace TarkovLiveMap.Services;

static class HazardAreas
{
    public sealed record Raw(string Type, double[] Pos, double[][]? Outline, double? Top, double? Bottom);

    const int Precision = 2;

    public static List<object> Merge(IEnumerable<Raw> hazards)
    {
        var result = new List<object>();
        foreach (var group in hazards.GroupBy(h => h.Type))
        {
            var shaped = group.Where(h => h.Outline is { Length: >= 3 }).ToList();
            foreach (var h in group.Where(h => h.Outline is not { Length: >= 3 }))
                result.Add(new { type = group.Key, rings = Array.Empty<double[][]>(), label = h.Pos, top = h.Top, bottom = h.Bottom });
            if (shaped.Count == 0) continue;

            var subject = new PathsD();
            foreach (var h in shaped) subject.Add(ToPath(h.Outline!));
            var tree = new PolyTreeD();
            Clipper.BooleanOp(ClipType.Union, subject, null, tree, FillRule.NonZero, Precision);

            foreach (var (outer, holes) in Polygons(tree))
            {
                var members = shaped.Where(h => Inside(Center(h.Outline!), outer, holes)).ToList();
                var largest = members.OrderByDescending(h => Math.Abs(Clipper.Area(ToPath(h.Outline!)))).FirstOrDefault();
                var label = largest != null ? Center(largest.Outline!) : outer[0];
                result.Add(new
                {
                    type = group.Key,
                    rings = new[] { outer }.Concat(holes).Select(r => r.Select(p => new[] { R(p.x), R(p.y) }).ToArray()).ToArray(),
                    label = new[] { R(label.x), R(largest?.Pos[1] ?? 0), R(label.y) },
                    top = members.Select(h => h.Top).Max(),
                    bottom = members.Select(h => h.Bottom).Min(),
                });
            }
        }
        return result;
    }

    static IEnumerable<(PathD Outer, List<PathD> Holes)> Polygons(PolyPathD node)
    {
        for (var i = 0; i < node.Count; i++)
        {
            var outer = node[i];
            var holes = new List<PathD>();
            for (var j = 0; j < outer.Count; j++)
            {
                var hole = outer[j];
                holes.Add(hole.Polygon!);
                foreach (var island in Polygons(hole)) yield return island;
            }
            yield return (outer.Polygon!, holes);
        }
    }

    static PathD ToPath(double[][] outline)
    {
        var path = new PathD(outline.Length);
        foreach (var p in outline) path.Add(new PointD(p[0], p[1]));
        return path;
    }

    static PointD Center(double[][] outline) => new(outline.Average(p => p[0]), outline.Average(p => p[1]));

    static bool Inside(PointD p, PathD outer, List<PathD> holes) =>
        Clipper.PointInPolygon(p, outer, Precision) != PointInPolygonResult.IsOutside
        && holes.All(h => Clipper.PointInPolygon(p, h, Precision) != PointInPolygonResult.IsInside);

    static double R(double v) => Math.Round(v, 2);
}

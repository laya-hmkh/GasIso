using GasISO.App.Rendering;
using GasISO.Domain.Model;
using SkiaSharp;

namespace GasISO.App.Tools;

/// <summary>نتیجه‌ی آزمون برخورد نشانگر با اجزای نقشه.</summary>
public readonly record struct HitResult(Node? Node, Pipe? Pipe)
{
    public bool IsEmpty => Node is null && Pipe is null;
    public static HitResult None => default;
}

/// <summary>یافتن گره یا لوله‌ی زیر نشانگر، در فضای پیکسلی بوم.</summary>
public sealed class HitTester(IsoCanvasRenderer renderer)
{
    /// <summary>شعاع گرفتن گره بر حسب پیکسل.</summary>
    public float NodeRadiusPx { get; set; } = 10f;

    /// <summary>فاصله‌ی بیشینه تا محور لوله بر حسب پیکسل.</summary>
    public float PipeTolerancePx { get; set; } = 6f;

    /// <summary>گره‌ها بر لوله‌ها اولویت دارند.</summary>
    public HitResult Test(SKPoint cursor, SKSize viewport, GasNetwork network)
    {
        var node = NearestNode(cursor, viewport, network, NodeRadiusPx);
        if (node is not null) return new HitResult(node, null);

        foreach (var pipe in network.Pipes)
        {
            var a = renderer.ToScreen(pipe.From.Position, viewport);
            var b = renderer.ToScreen(pipe.To.Position, viewport);
            if (DistanceToSegment(cursor, a, b) <= PipeTolerancePx)
                return new HitResult(null, pipe);
        }
        return HitResult.None;
    }

    /// <summary>نزدیک‌ترین گره در شعاع داده‌شده — پایه‌ی چسبیدن به گره‌های موجود.</summary>
    public Node? NearestNode(SKPoint cursor, SKSize viewport, GasNetwork network, float radiusPx)
    {
        Node? best = null;
        float bestDist = radiusPx;

        foreach (var node in network.Nodes)
        {
            var p = renderer.ToScreen(node.Position, viewport);
            float d = SKPoint.Distance(cursor, p);
            if (d <= bestDist) { bestDist = d; best = node; }
        }
        return best;
    }

    private static float DistanceToSegment(SKPoint p, SKPoint a, SKPoint b)
    {
        float dx = b.X - a.X, dy = b.Y - a.Y;
        float lenSq = dx * dx + dy * dy;
        if (lenSq < 1e-6f) return SKPoint.Distance(p, a);

        float t = ((p.X - a.X) * dx + (p.Y - a.Y) * dy) / lenSq;
        t = Math.Clamp(t, 0f, 1f);
        return SKPoint.Distance(p, new SKPoint(a.X + t * dx, a.Y + t * dy));
    }
}

using SkiaSharp;

namespace GitcgSkia.ImageCreators.CardStats.Charts;

internal static class ScatterCollisionResolver
{
    private static readonly float[] RingRadiusMultipliers = [1f, 1.8f, 2.6f];

    private readonly record struct CollisionSearchContext(
        SKRect Bounds,
        float Margin,
        float MinSeparation,
        IReadOnlyList<SKPoint> Placed
    );

    public static SKPoint ResolveCollision(
        SKPoint origin,
        SKRect bounds,
        float margin,
        float minSeparation,
        IReadOnlyList<SKPoint> placed
    )
    {
        var context = new CollisionSearchContext(bounds, margin, minSeparation, placed);
        var clampedOrigin = ClampToBounds(origin, context);
        if (!Collides(clampedOrigin, context))
        {
            return clampedOrigin;
        }

        for (var ringIndex = 0; ringIndex < RingRadiusMultipliers.Length; ringIndex++)
        {
            var radius = minSeparation * RingRadiusMultipliers[ringIndex];
            var steps = 8 * (ringIndex + 1);
            if (TryFindRingCandidate(origin, radius, steps, context, out var candidate))
            {
                return candidate;
            }
        }

        return clampedOrigin;
    }

    private static bool TryFindRingCandidate(
        SKPoint origin,
        float radius,
        int steps,
        CollisionSearchContext context,
        out SKPoint result
    )
    {
        for (var step = 0; step < steps; step++)
        {
            var angle = step * (2f * MathF.PI / steps);
            var candidate = ClampToBounds(
                new SKPoint(origin.X + (radius * MathF.Cos(angle)), origin.Y + (radius * MathF.Sin(angle))),
                context
            );

            if (!Collides(candidate, context))
            {
                result = candidate;
                return true;
            }
        }

        result = default;
        return false;
    }

    private static SKPoint ClampToBounds(SKPoint point, CollisionSearchContext context) => new(
        Math.Clamp(point.X, context.Bounds.Left + context.Margin, context.Bounds.Right - context.Margin),
        Math.Clamp(point.Y, context.Bounds.Top + context.Margin, context.Bounds.Bottom - context.Margin)
    );

    private static bool Collides(SKPoint candidate, CollisionSearchContext context)
    {
        var sqSep = context.MinSeparation * context.MinSeparation;
        foreach (var existing in context.Placed)
        {
            var dx = candidate.X - existing.X;
            var dy = candidate.Y - existing.Y;
            if ((dx * dx) + (dy * dy) < sqSep)
            {
                return true;
            }
        }

        return false;
    }
}

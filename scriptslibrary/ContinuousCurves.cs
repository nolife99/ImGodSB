namespace StorybrewScripts;

using System;
using System.Collections.Generic;
using StorybrewCommon.Animations;

// uses KeyframedValue as a piecewise function with respect to time
static class ContinuousCurves
{
    internal static KeyframedValue<float> New(double startTime, float startValue) =>
        new KeyframedValue<float>(InterpolatingFunctions.Float).Add(startTime, startValue);

    // smooths out each "jump" in the section table to prevent too sudden changes using exponential decay
    // for each span, P(t)=goal+(value-goal)*exp(-t/tauMs), and value tracks init value of each
    internal static KeyframedValue<float> Smooth(IReadOnlyList<(double Start, double End)> spans, Func<int, float> target, float initial, double tauMs)
    {
        var curve = New(spans[0].Start, initial);
        var value = initial;
        for (var i = 0; i < spans.Count; i++)
        {
            var decay = (float)((spans[i].End - spans[i].Start) / tauMs);
            var goal = target(i);
            value = goal + (value - goal) * MathF.Exp(-decay);
            var full = 1 - MathF.Exp(-decay);
            curve.Add(spans[i].End, value, x => (1 - MathF.Exp(-(float)x * decay)) / full);
        }

        return curve;
    }

    // integrals are needed to calculate some physical elements like speed and orbit which are based on *VARYING* song "power"
    // with each span's P(t) as noted above, P(0) = smoothed.ValueAt(start) ("value tracks init value of each" above)
    // F(t)=int((a+b*P(t)),t) and A(t)=F(t)-F(0)
    // by interval additivity full integral is sum of all prev integrals and A(t) of current span
    internal static KeyframedValue<float> Integrate(IReadOnlyList<(double Start, double End)> spans,
        Func<int, (float A, float B)> rate,
        KeyframedValue<float> smoothed,
        Func<int, float> target,
        double tauMs)
    {
        var curve = New(spans[0].Start, 0);
        float total = 0;
        for (var i = 0; i < spans.Count; i++)
        {
            var (a, b) = rate(i);
            var (start, end) = spans[i];
            float goal = target(i), gap = smoothed.ValueAt(start) - goal;

            float Area(double u) => (float)((a + b * goal) * u + b * gap * tauMs * (1 - Math.Exp(-u / tauMs)));

            var length = end - start;
            var area = Area(length);
            total += area;
            curve.Add(end, total, x => Area(x * length) / area);
        }

        return curve;
    }
}

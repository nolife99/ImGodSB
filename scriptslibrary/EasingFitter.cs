namespace StorybrewScripts;

using System;
using System.Collections.Generic;
using OpenTK;
using StorybrewCommon.Animations;
using StorybrewCommon.Storyboarding;

static class EasingFitter
{
    const int MaxSpan = 256, MaxMisses = 3;

    static readonly OsbEasing[] Candidates =
    [
        OsbEasing.None,
        OsbEasing.Out, OsbEasing.In,
        OsbEasing.OutQuad, OsbEasing.InQuad, OsbEasing.InOutQuad,
        OsbEasing.OutCubic, OsbEasing.InCubic, OsbEasing.InOutCubic,
        OsbEasing.OutQuart, OsbEasing.InQuart,
        OsbEasing.OutQuint, OsbEasing.InQuint,
        OsbEasing.OutSine, OsbEasing.InSine, OsbEasing.InOutSine,
        OsbEasing.OutExpo, OsbEasing.InExpo,
        OsbEasing.OutCirc, OsbEasing.InCirc,
        OsbEasing.OutBack, OsbEasing.InBack
    ];

    internal static void Fit<T>(IReadOnlyList<Keyframe<T>> keyframes, Func<T, Vector2> measure, float tolerance, Action<OsbEasing, Keyframe<T>, Keyframe<T>> emit)
    {
        if (keyframes.Count == 1) emit(OsbEasing.None, keyframes[0], keyframes[0]);
        if (keyframes.Count < 2) return;

        var points = new Vector2[keyframes.Count];
        for (var i = 0; i < points.Length; i++) points[i] = measure(keyframes[i].Value);

        var tail = points.Length - 1;
        for (var start = 0; start < tail;)
        {
            if (tail - start > 1 && tail - start <= MaxSpan && bestEasing(keyframes, points, start, tail, tolerance) is { } tailEasing)
            {
                emit(tailEasing, keyframes[start], keyframes[tail]);
                return;
            }

            var (bestEnd, chosen, misses) = (start + 1, OsbEasing.None, 0);
            for (var end = start + 2; end < points.Length && end - start <= MaxSpan && misses < MaxMisses; end++)
            {
                if (bestEasing(keyframes, points, start, end, tolerance) is { } easing) (bestEnd, chosen, misses) = (end, easing, 0);
                else misses++;
            }

            emit(chosen, keyframes[start], keyframes[bestEnd]);
            start = bestEnd;
        }
    }

    static OsbEasing? bestEasing<T>(IReadOnlyList<Keyframe<T>> keyframes, Vector2[] points, int start, int end, float tolerance)
    {
        var startTime = keyframes[start].Time;
        var span = keyframes[end].Time - startTime;
        if (span <= 0) return null;

        var delta = points[end] - points[start];
        OsbEasing? best = null;
        var bestError = tolerance;
        foreach (var easing in Candidates)
        {
            float error = 0;
            for (var k = start + 1; k < end && error <= bestError; k++)
                error = MathF.Max(error, (points[start] + delta * (float)easing.Ease((keyframes[k].Time - startTime) / span) - points[k]).Length);

            if (best is null ? error > bestError : error >= bestError - tolerance * .01f) continue;

            (best, bestError) = (easing, error);
            if (error == 0) break;
        }

        return best;
    }
}
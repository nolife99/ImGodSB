namespace StorybrewScripts;

using System;
using System.Collections.Generic;
using System.Linq;
using StorybrewCommon.Animations;

// Slots for the 3d shapes that rotate on ellipsis. Only angles here cuz the ellipsis transformation is already handled by Storyboarding3d
sealed class RingSlots
{
    internal const int MaxSlots = 3;
    const double DriftLeadMs = 9000, SnapMs = 380;
    const float DriftShare = .72f;
    internal readonly KeyframedValue<float>[] Angles = new KeyframedValue<float>[MaxSlots];

    readonly List<Move> moves = [];

    internal RingSlots(double startTime, IEnumerable<(double Time, int Count)> changes)
    {
        var current = new float[MaxSlots];
        for (var slot = 0; slot < MaxSlots; slot++) Angles[slot] = ContinuousCurves.New(startTime, 0);

        var fromCount = 1;
        var available = startTime;
        foreach (var (time, count) in changes)
        {
            var start = Math.Max(time - DriftLeadMs, available);
            var targets = space(current, fromCount, count);
            for (var slot = 0; slot < MaxSlots; slot++)
            {
                var from = current[slot];
                var to = targets[slot];
                if (slot >= fromCount && slot < count)
                    Angles[slot].Add(start, to, EasingFunctions.Step);
                else if (to != from)
                {
                    Angles[slot].Add(start, from);
                    Angles[slot].Add(time, from + (to - from) * DriftShare, x => Storyboard.SmoothStep((float)x));
                    Angles[slot].Add(time + SnapMs, to, EasingFunctions.QuartOut);
                }
            }

            moves.Add(new(start, time, fromCount, count));
            current = targets;
            fromCount = count;
            available = time + SnapMs;
        }
    }

    internal float SpawnLevelAt(int slot, double t)
    {
        foreach (var m in moves)
            if (t >= m.Start && t <= m.End && m.FromCount > 1 && slot >= m.FromCount && slot < m.ToCount)
                return Storyboard.SmoothStep((float)((t - m.Start) / (m.End - m.Start)));

        return 0;
    }

    static float[] space(float[] angles, int fromCount, int toCount)
    {
        var targets = (float[])angles.Clone();
        var anchor = angles[0];
        var spacing = MathF.Tau / toCount;
        var free = Enumerable.Range(1, toCount - 1).Select(j => anchor + j * spacing).ToList();

        var kept = Math.Min(fromCount, toCount);
        for (var slot = 1; slot < kept; slot++)
        {
            var current = angles[slot];
            var nearest = free.MinBy(target => (MathF.Round(MathF.Abs(wrapAngle(target - current)), 4), -wrapAngle(target - current)));
            free.Remove(nearest);
            targets[slot] = current + wrapAngle(nearest - current);
        }

        for (var slot = kept; slot < toCount; slot++)
        {
            targets[slot] = free[0];
            free.RemoveAt(0);
        }

        return targets;
    }

    static float wrapAngle(float angle) => MathF.IEEERemainder(angle, MathF.Tau);

    readonly record struct Move(double Start, double End, int FromCount, int ToCount);
}
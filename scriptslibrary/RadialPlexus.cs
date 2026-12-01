namespace StorybrewScripts;

using System;
using System.Collections.Generic;
using System.Threading;
using OpenTK;
using StorybrewCommon.Mapset;
using StorybrewCommon.Storyboarding;
using StorybrewCommon.Storyboarding.Util;

// adapted from Endaris's plexus
// https://discord.com/channels/203050773645492224/533604116379992064/865988228134076446
class RadialPlexus
{
    const float SpeckFadeTolerance = .01f;

    const float ThreadFadeTolerance = .012f;
    internal float LinkDistance = 105;
    internal int SpeckCount = 40;
    internal int PollMs = 150;
    internal float RampInPx = 40, RampOutPx = 60;
    internal float Span = 430;
    internal float Speed = .012f;
    internal float SpeedMin = .6f;
    internal float StartRadius = 90;
    internal float ThreadAlpha = .18f, ThreadThickness = 1;
    float circleSize;
    StoryboardLayer layer;
    Vector2[] speckDirection;
    float[] speckDepth, speckPeak;
    List<Pass>[] passes;

    Storyboard scene;
    double FadedOutAt => Math.Min(scene.End, scene.AscensionStart + 24000);

    float ascFade(double t) => (t < scene.AscensionStart ? 1 : MathF.Max(0, 1 - (float)((t - scene.AscensionStart) / 24000))) * scene.SceneEnvelopeAt(t);
    float ramp(float radius) => Math.Clamp(MathF.Min((radius - StartRadius) / RampInPx, (StartRadius + Span - radius) / RampOutPx), 0, 1);
    Vector2 speckAt(int i, float radius) => scene.Center + speckDirection[i] * radius;
    static bool onScreen(Vector2 position) => OsuHitObject.WidescreenStoryboardBounds.Contains(position);

    float speedFactor(double t) => SpeedMin + (1.4f - SpeedMin) * scene.Power.ValueAt(t);

    internal void Make(Storyboard storyboard, StoryboardLayer targetLayer)
    {
        scene = storyboard;
        layer = targetLayer;
        circleSize = scene.ImageWidth(scene.CirclePath);
        speckDirection = new Vector2[SpeckCount];
        speckDepth = new float[SpeckCount];
        speckPeak = new float[SpeckCount];
        var startOffset = new float[SpeckCount];
        for (var i = 0; i < SpeckCount; i++)
        {
            var angle = scene.Random(0, MathF.Tau);
            speckDirection[i] = new(MathF.Cos(angle), MathF.Sin(angle));
            speckDepth[i] = scene.Random(.3f, 1);
            startOffset[i] = scene.Random(0, Span);
            speckPeak[i] = .07f + .16f * speckDepth[i];
        }

        passes = new List<Pass>[SpeckCount];
        for (var i = 0; i < SpeckCount; i++)
        {
            var chain = new List<Pass>();
            var depthSpeed = .4f + .6f * speckDepth[i];

            var firstRate = Speed * depthSpeed * speedFactor(scene.Start);
            chain.Add(new()
            {
                StartTime = scene.Start,
                BaseRadius = StartRadius + startOffset[i],
                Rate = firstRate,
                EndTime = scene.Start + (Span - startOffset[i]) / (double)firstRate
            });

            while (chain[chain.Count - 1].EndTime < scene.End)
            {
                var passStart = chain[chain.Count - 1].EndTime;
                var rate = Speed * depthSpeed * speedFactor(passStart);
                chain.Add(new()
                {
                    StartTime = passStart,
                    BaseRadius = StartRadius,
                    Rate = rate,
                    EndTime = passStart + Span / (double)rate
                });
            }

            passes[i] = chain;
            foreach (var p in chain) passOne(i, p);
        }

        for (var i = 0; i < SpeckCount; i++)
        {
            for (var j = i + 1; j < SpeckCount; j++)
            {
                if ((speckDirection[i] - speckDirection[j]).Length * StartRadius > LinkDistance) continue;

                threads(i, j);
            }
        }
    }

    void passOne(int i, Pass pass)
    {
        var end = Math.Min(pass.EndTime, FadedOutAt);
        if (end - pass.StartTime < 200) return;

        var generator = new CommandGenerator
        {
            PositionTolerance = scene.PositionTolerance,
            OpacityTolerance = SpeckFadeTolerance
        };

        float peak = 0;
        foreach (var t in scene.Steps(pass.StartTime, end, PollMs))
        {
            var radius = pass.BaseRadius + (float)((t - pass.StartTime) * pass.Rate);
            var alpha = speckPeak[i] * ramp(radius) * ascFade(t);
            peak = MathF.Max(peak, alpha);
            generator.Add(new()
            {
                Time = t,
                Position = speckAt(i, radius),
                Scale = new((2.4f + 3 * speckDepth[i]) / circleSize), // 2.4-5.4px based on depth
                Opacity = alpha,
                Additive = true
            });
        }

        if (peak <= SpeckFadeTolerance) return;

        var sprite = layer.CreateSprite(scene.CirclePath);
        generator.GenerateCommands(sprite);
    }

    float radiusAt(int i, double t)
    {
        var pass = passes[i].FindLast(p => p.StartTime <= t);
        return pass.BaseRadius + (float)((t - pass.StartTime) * pass.Rate);
    }

    float threadAlphaAt(int i, int j, double t)
    {
        float radiusI = radiusAt(i, t), radiusJ = radiusAt(j, t);
        Vector2 speckI = speckAt(i, radiusI), speckJ = speckAt(j, radiusJ);
        if (!onScreen(speckI) || !onScreen(speckJ)) return 0;

        float gainI = ramp(radiusI) * ascFade(t), gainJ = ramp(radiusJ) * ascFade(t);
        if (gainI <= .1f || gainJ <= .1f) return 0;

        var distance = (speckI - speckJ).Length;
        return distance < LinkDistance ? ThreadAlpha * MathF.Sqrt(1 - distance / LinkDistance) * MathF.Min(gainI, gainJ) : 0;
    }

    void threads(int i, int j)
    {
        bool Wrapped(double previous, double t) => radiusAt(i, t) < radiusAt(i, previous) || radiusAt(j, t) < radiusAt(j, previous);
        foreach (var (start, end) in Storyboard.Runs(scene.Steps(scene.Start, FadedOutAt, PollMs), t => threadAlphaAt(i, j, t) > ThreadFadeTolerance, Wrapped))
            threadRun(i, j, start, end);
    }

    void threadRun(int i, int j, double start, double end)
    {
        var generator = new CommandGenerator
        {
            PositionTolerance = scene.PositionTolerance,
            ScaleTolerance = scene.LengthTolerance,
            RotationTolerance = scene.RotationTolerance,
            OpacityTolerance = ThreadFadeTolerance,
            ScaleDecimals = 1
        };

        float angle = 0, peak = 0;
        foreach (var t in scene.Steps(start, end, PollMs))
        {
            Vector2 from = speckAt(i, radiusAt(i, t)), to = speckAt(j, radiusAt(j, t));
            var delta = to - from;
            angle = Storyboard.Unwrap(angle, MathF.Atan2(delta.Y, delta.X), MathF.PI);
            var alpha = threadAlphaAt(i, j, t) * (float)Math.Min(1, Math.Min((t - start) / 350, (end - t) / 350));
            peak = MathF.Max(peak, alpha);
            generator.Add(new()
            {
                Time = t,
                Position = (from + to) / 2,
                Scale = new(delta.Length, ThreadThickness),
                Rotation = angle,
                Opacity = alpha,
                Additive = true
            });
        }

        if (peak <= ThreadFadeTolerance) return;

        var sprite = layer.CreateSprite(scene.PixelPath);
        generator.GenerateCommands(sprite);
        CommandSplitter.Split(sprite, layer, scene.Split, CancellationToken.None);
    }

    class Pass
    {
        internal double StartTime, EndTime;
        internal float BaseRadius, Rate;
    }
}

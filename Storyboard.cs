namespace StorybrewScripts;

using System;
using System.Collections.Generic;
using System.Linq;
using OpenTK;
using StorybrewCommon.Animations;
using StorybrewCommon.Scripting;

public class Storyboard : StoryboardObjectGenerator
{
    public override void Generate()
    {
        End = (int)AudioDuration;
        buildCurves();

        var background = new Background();
        background.Init(this);
        background.MakeBg(GetLayer("bg"));

        new RadialPlexus
        {
            SpeckCount = 40,
            StartRadius = 90,
            Span = 430,
            LinkDistance = 105,
            ThreadAlpha = .09f,
        }.Make(this, GetLayer("plexus"));

        background.MakeVeils(GetLayer("veil"));
        background.MakeGlow(GetLayer("glow"));
        background.MakeEllipseEchoes(GetLayer("ring"));
        background.BeatRings(GetLayer("beat"));

        new Shapes3d
        {
            EdgeThickness = 2,
            DotSize = 3,
            EdgeDotSize = 2.4f,
            FacePeak = .30f,
            ChromaDouble = true,
            HaloRadiusMul = 1.7f,
        }.Make(this, GetLayer("shape"));
    }

    #region Song

    // I partition the song into sections of varying properties based on intensity as follows:
    // { start, end, power, beat, hats, vocal, ascension, lead, shapeCount }
    // "power" denotes intensity
    // "beat" boolean whether the kick drum in the song is playing
    // "hats" boolean whether the hats in the song are playing (only for the face flash)
    // "vocal" boolean for Imogen Heap's lovely voice, makes the atmospheric glows (veil, bg glow) brighter and more
    // "ascension" boolean, only on for the final section
    // "lead" boolean whether the lead synth is playing for fast shape pulsing
    // "shapeCount" number of shapes in the section, 2+ for the ring
    internal readonly double[,] Sections =
    {
        {
            240, 13762, .12, 0, 0, 1, 0, 0, 1
        },
        {
            13762, 24325, .20, 0, 0, 1, 0, 0, 1
        },
        {
            24325, 27283, .15, 0, 0, 1, 0, 0, 1
        },
        {
            27283, 54325, .55, 1, 0, 0, 0, 0, 2
        },
        {
            54325, 79677, .35, 1, 0, 0, 0, 0, 1
        },
        {
            79677, 81367, .50, 1, 0, 0, 0, 1, 1
        },
        {
            81367, 108410, 1.00, 1, 1, 0, 0, 0, 3
        },
        {
            108410, 111790, .15, 0, 0, 1, 0, 0, 1
        },
        {
            111790, 133762, .35, 1, 0, 0, 0, 0, 1
        },
        {
            133762, 135452, .55, 1, 0, 0, 0, 1, 1
        },
        {
            135452, 162071, .75, 1, .5, 0, 0, 0, 2
        },
        {
            162071, 162494, .70, 1, 0, 0, 0, 1, 2
        },
        {
            162494, 189536, .75, 1, .5, 0, 0, 0, 3
        },
        {
            189536, 203057, .35, 1, 0, 0, 0, 0, 1
        },
        {
            203057, 206438, .15, 0, 0, 1, 0, 0, 1
        },
        {
            206438, 215733, .35, 1, 0, 0, 0, 0, 1
        },
        {
            215733, 216579, .06, 0, 0, 1, 0, 0, 1
        },
        {
            216579, 230100, .55, 1, 0, 0, 0, 0, 2
        },
        {
            230100, 243621, .75, 1, .5, 0, 0, 0, 3
        },
        {
            243621, 270663, .30, 0, 0, 1, 1, 0, 3
        }
    };

    internal int Start = 240, End = 271931;
    internal double BeatMs = 60000.0 / 142;
    internal int ShapesStart = 13762;
    internal double AscensionStart = 243621;
    internal int ShapesFadeOutStart = 243621;
    internal int FadeOutStart = 270663;
    internal double SceneFadeInMs = 6000;

    double column(double t, int column)
    {
        var rows = Sections.GetLength(0);
        for (var i = 0; i < rows; i++)
            if (t >= Sections[i, 0] && t < Sections[i, 1])
                return Sections[i, column];

        return Sections[rows - 1, column];
    }
    internal float RawPowerAt(double t) => (float)column(t, 2);
    internal bool IsBeatAt(double t) => column(t, 3) > 0;
    internal float HatLevelAt(double t) => (float)column(t, 4);
    internal bool IsVocalAt(double t) => column(t, 5) > 0;
    internal bool IsAscensionAt(double t) => column(t, 6) > 0;
    internal bool IsLeadAt(double t) => column(t, 7) > 0;
    internal int ShapeCountAt(double t) => t < ShapesStart || t >= FadeOutStart ? 0 : (int)column(t, 8);
    internal bool Shatters(double runEnd) => runEnd + SampleStep < FadeOutStart;
    internal double AscensionSecondsAt(double t) => IsAscensionAt(t) ? Math.Max(0, (t - AscensionStart) / 1000) : 0;

    internal float SceneEnvelopeAt(double t) => SmoothStep((float)Math.Min((t - Start) / SceneFadeInMs,
        t <= FadeOutStart ? 1 : 1 - (t - FadeOutStart) / (End - FadeOutStart)));

    internal float ShapeEnvelopeAt(double t) => SmoothStep((float)Math.Min((t - Start) / SceneFadeInMs,
        (FadeOutStart - t) / (FadeOutStart - ShapesFadeOutStart)));

    internal (long Index, double Elapsed) BeatPhase(double t, double period)
    {
        var x = (t - Start) / period;
        var index = Math.Floor(x + 1e-9);
        return ((long)index, Math.Max(0, x - index) * period);
    }

    internal float KickPulseAt(double t) => IsBeatAt(t) ? MathF.Exp((float)(-BeatPhase(t, 2 * BeatMs).Elapsed / 160)) : 0;
    internal float LeadPulseAt(double t) => IsLeadAt(t) ? MathF.Exp((float)(-BeatPhase(t, BeatMs / 2).Elapsed / 55)) : 0;

    // slow swell that the glows follow
    internal float VocalWaveAt(double t) => .5f + .5f * MathF.Sin((float)(t / 3800));

    #endregion

    #region Look

    internal string CirclePath = "sb/cf.png";
    internal string FacePath = "sb/e.png";
    internal string GlowPath = "sb/hl.png";
    internal string PixelPath = "sb/p.png";
    internal string RingPath = "sb/c.png";
    internal float RingImageRadius = 438;

    internal float CenterX = 320, CenterY = 240;
    internal Vector2 Center => new(CenterX, CenterY);

    internal float OrbitRadiusBase = 105, OrbitRadiusPower = 40;
    internal float AscensionExpand = .3f;
    internal float LoneScale = 46, LoneScalePower = 26;
    internal float RingScale = 40, RingScalePower = 10;
    internal double GlideMs = 1400;
    internal double EdgeDrawOnMs = 900, EdgeStaggerMs = 160;
    internal double DeathMs = 2200;
    internal float ShatterDistance = 150;
    internal float MinVisibleAlpha = .02f;

    #endregion

    #region Output

    internal int SamplesPerBeat = 8;
    internal float PositionTolerance = .5f, RotationTolerance = .03f, LengthTolerance = 1.5f, FadeTolerance = .05f;

    // Keeps commands under 15k over all frames
    internal int Split = 90;

    internal double SampleStep => BeatMs / SamplesPerBeat;

    internal IEnumerable<double> Steps(double from, double to, double? step = null)
    {
        var size = step ?? SampleStep;
        var count = (int)Math.Floor((to - from) / size + 1e-9);

        return Enumerable.Range(0, Math.Max(0, count + 1)).Select(n => from + n * size);
    }

    internal IEnumerable<(double Start, double End)> Runs(Func<double, bool> on, Func<double, double, bool> split = null) =>
        Runs(Steps(Start, End), on, split);

    internal static IEnumerable<(double Start, double End)> Runs(IEnumerable<double> times, Func<double, bool> on, Func<double, double, bool> split = null)
    {
        double? start = null;
        var previous = 0.0;
        foreach (var t in times)
        {
            if (!on(t))
            {
                if (start is { } s) yield return (s, previous);

                start = null;
            }
            else if (start is null) start = t;
            else if (split?.Invoke(previous, t) == true)
            {
                yield return (start.Value, previous);

                start = t;
            }

            previous = t;
        }

        if (start is { } last) yield return (last, previous);
    }

    readonly Dictionary<string, float> imageWidths = [];
    internal float ImageWidth(string path) => imageWidths.TryGetValue(path, out var width) ? width : imageWidths[path] = GetMapsetBitmap(path).Width;

    // https://en.wikipedia.org/wiki/Smoothstep
    internal static float SmoothStep(float x)
    {
        x = Math.Clamp(x, 0, 1);
        return x * x * (3 - 2 * x);
    }

    internal static float Unwrap(float previous, float angle, float period) => angle + period * MathF.Round((previous - angle) / period);

    #endregion

    #region Motion

    const double PowerSmoothMs = 250;
    double GlideSmoothMs => GlideMs / 1.7;

    internal KeyframedValue<float> Power, RingBlend, SpinY, OrbitAngle, EdgeDotPhase, SnapSpinY, SnapTiltX, SnapOrbit;
    internal RingSlots Slots;

    internal (double Start, double End)? SpawnBefore(int slot, double arrival)
    {
        foreach (var run in Runs(t => Slots.SpawnLevelAt(slot, t) > .001f))
            if (run.End <= arrival && arrival - run.End < 2 * SampleStep)
                return run;

        return null;
    }

    void buildCurves()
    {
        var rows = Sections.GetLength(0);
        var spans = new (double Start, double End)[rows];
        for (var i = 0; i < rows; i++) spans[i] = (Sections[i, 0], i == rows - 1 ? End : Sections[i, 1]);

        float RawPower(int i) => (float)Sections[i, 2];
        int Count(int i) => spans[i].Start < ShapesStart ? 0 : (int)Sections[i, 8];
        bool Ascension(int i) => Sections[i, 6] > 0;

        Power = ContinuousCurves.Smooth(spans, RawPower, .12f, PowerSmoothMs);
        SpinY = ContinuousCurves.Integrate(spans, _ => (.00028f * .4f, .00028f), Power, RawPower, PowerSmoothMs);
        OrbitAngle = ContinuousCurves.Integrate(spans, i => Ascension(i) ? (.00011f * .5f, .00011f) : (.00022f * .5f, .00022f), Power, RawPower, PowerSmoothMs);
        EdgeDotPhase = ContinuousCurves.Integrate(spans, _ => (.00015f, .00035f), Power, RawPower, PowerSmoothMs);

        RingBlend = ContinuousCurves.Smooth(spans, i => Count(i) > 1 || Ascension(i) ? 1 : 0, 0, GlideSmoothMs);

        SnapSpinY = ContinuousCurves.New(Start, 0);
        SnapTiltX = ContinuousCurves.New(Start, 0);
        SnapOrbit = ContinuousCurves.New(Start, 0);
        var window = 2 * BeatMs;
        for (var n = 0; Start + n * window < End; n++)
        {
            var windowStart = Start + n * window;
            var snapEnd = windowStart + window / 2.2;
            if (!IsBeatAt(snapEnd + 1)) continue;

            var lone = ShapeCountAt(snapEnd + 1) == 1;
            var curve = lone ? n % 2 == 0 ? SnapSpinY : SnapTiltX : SnapOrbit;
            var turn = lone ? .85f : .85f * .42f;
            curve.Add(windowStart, curve.EndValue);
            curve.Add(snapEnd, curve.EndValue + turn, EasingFunctions.CubicOut);
        }

        // ^^
        // Lone shapes alternate between spinY and tiltX on every 2nd kick
        // With >1 shape on screen they all orbit instead

        var changes = new List<(double, int)>();
        var lastCount = 1;
        for (var i = 0; i < rows; i++)
        {
            var count = Math.Max(1, Count(i));
            if (count == lastCount) continue;

            changes.Add((spans[i].Start, count));
            lastCount = count;
        }

        Slots = new(Start, changes);
    }

    internal float RingTiltXAt(double t) =>
        MathHelper.PiOver2 + .85f * MathF.Sin((float)(t * .00014)) + .14f * MathF.Sin((float)(t / 4200)) * (IsVocalAt(t) ? 1 : .2f) + (float)AscensionSecondsAt(t) * .008f;

    internal float RingTiltZAt(double t) => .8f * MathF.Sin((float)(t * .00011)) + .3f * MathF.Sin((float)(t * .000047 + 2));
    internal float TiltXAt(double t) => .42f + .5f * MathF.Sin((float)(t * .00013)) + .25f * MathF.Sin((float)(t * .000071 + 1.3)) + SnapTiltX.ValueAt(t) * .8f;

    internal float OrbitRadiusAt(double t)
    {
        var ascension = (float)AscensionSecondsAt(t);
        return OrbitRadiusBase + OrbitRadiusPower * Power.ValueAt(t) + ascension * ascension * AscensionExpand;
    }

    internal Matrix4 RingFrameAt(double t, float radiusMul = 1) => Matrix4.CreateScale(OrbitRadiusAt(t) * radiusMul)
        * Matrix4.CreateRotationZ(RingTiltZAt(t))
        * Matrix4.CreateRotationX(RingTiltXAt(t));

    // https://demonstrations.wolfram.com/TheSumOfTwoCounterRotatingCircularVectorsIsAnEllipse/
    // https://scicomp.stackexchange.com/questions/8899/robust-algorithm-for-2-times-2-svd
    // https://ieeexplore.ieee.org/document/486688
    internal (float Major, float Minor, float Angle) RingEllipse(double t, float radiusMul = 1)
    {
        var frame = RingFrameAt(t, radiusMul);
        
        // transform X and Z unit vecs using the same matrix as orbit, drop the Z coord to get circle's screen projection
        Vector2 u = Vector3.TransformVector(Vector3.UnitX, frame).Xy, v = Vector3.TransformVector(Vector3.UnitZ, frame).Xy;
        
        // below, each 2d vec is actually a complex num x+iy
        // with Euler's formula, projected circle can be expressed as sum of two circles rotating in opposite directions
        var rotating = new Vector2(u.X + v.Y, u.Y - v.X) / 2;
        var reflecting = new Vector2(u.X - v.Y, u.Y + v.X) / 2;

        return (rotating.Length + reflecting.Length, MathF.Abs(rotating.Length - reflecting.Length),
            (MathF.Atan2(rotating.Y, rotating.X) + MathF.Atan2(reflecting.Y, reflecting.X)) / 2);
    }

    float slotRingAngle(int slot, double t) => OrbitAngle.ValueAt(t) + SnapOrbit.ValueAt(t) + Slots.Angles[slot].ValueAt(t);

    internal Vector3 RingWorld(double t, float angle) => Vector3.TransformPosition(new(MathF.Cos(angle), 0, MathF.Sin(angle)), RingFrameAt(t));

    float ringScaleAt(double t) => RingScale + RingScalePower * Power.ValueAt(t);

    internal (Vector3 Position, float Scale) BodyWorld(int slot, double t)
    {
        var lone = new Vector3(12 * MathF.Sin((float)(t / 5200)), 8 * MathF.Sin((float)(t / 6900)), 0);
        var blend = RingBlend.ValueAt(t);
        return (Vector3.Lerp(lone, RingWorld(t, slotRingAngle(slot, t)), blend), float.Lerp(LoneScale + LoneScalePower * Power.ValueAt(t), ringScaleAt(t), blend));
    }

    internal (Vector3 Position, float Scale) SpawnWorld(int slot, double t) => (RingWorld(t, slotRingAngle(slot, t)), ringScaleAt(t));

    #endregion
}

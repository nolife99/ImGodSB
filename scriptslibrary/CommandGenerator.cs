namespace StorybrewCommon.Storyboarding.Util;

using System;
using System.Collections.Generic;
using System.Linq;
using Animations;
using CommandValues;
using Mapset;
using OpenTK;
using Scripting;
using StorybrewCommon.Util;
using StorybrewScripts;

public class CommandGenerator
{
    private readonly List<State> states = [];

    private readonly KeyframedValue<Vector2> positions = new(InterpolatingFunctions.Vector2);
    private readonly KeyframedValue<Vector2> scales = new(InterpolatingFunctions.Vector2);
    private readonly KeyframedValue<float> rotations = new(InterpolatingFunctions.FloatAngle);
    private readonly KeyframedValue<CommandColor> colors = new(InterpolatingFunctions.CommandColor);
    private readonly KeyframedValue<float> opacities = new(InterpolatingFunctions.Float);

    private readonly KeyframedValue<bool> flipH = new(InterpolatingFunctions.BoolFrom);
    private readonly KeyframedValue<bool> flipV = new(InterpolatingFunctions.BoolFrom);
    private readonly KeyframedValue<bool> additive = new(InterpolatingFunctions.BoolFrom);

    private readonly List<Segment> segments = [];

    private class Segment
    {
        public Vector2 ImageSize;
        public readonly KeyframedValue<Vector2> Positions = new(InterpolatingFunctions.Vector2);
        public readonly KeyframedValue<Vector2> Scales = new(InterpolatingFunctions.Vector2);
        public readonly KeyframedValue<float> Rotations = new(InterpolatingFunctions.FloatAngle);
        public readonly KeyframedValue<CommandColor> Colors = new(InterpolatingFunctions.CommandColor);
        public readonly KeyframedValue<float> Opacities = new(InterpolatingFunctions.Float);
    }

    public State StartState => states.Count == 0 ? null : states[0];
    public State EndState => states.Count == 0 ? null : states[states.Count - 1];

    public double PositionTolerance = 1;
    public double ScaleTolerance = .1;
    public double RotationTolerance = .001;
    public double ColorTolerance = 2;
    public double OpacityTolerance = .01;

    public int PositionDecimals = 1;
    public int ScaleDecimals = 4;
    public int RotationDecimals = 6;
    public int OpacityDecimals = 3;

    public Action<State> PostProcess;

    public void Add(State state, bool before = false)
    {
        if (states.Count == 0 || states[states.Count - 1].Time < state.Time)
            states.Add(state);
        else
        {
            var index = states.BinarySearch(state);
            if (index >= 0)
            {
                if (before)
                    while (index > 0 && states[index].Time >= state.Time) index--;
                else while (index < states.Count && states[index].Time <= state.Time) index++;
            }
            else index = ~index;
            states.Insert(index, state);
        }
    }

    public void ClearStates()
        => states.Clear();

    public bool GenerateCommands(OsbSprite sprite, Action<Action, OsbSprite> action = null, double? startTime = null, double? endTime = null, double timeOffset = 0, bool loopable = false)
        => GenerateCommands(sprite, OsuHitObject.WidescreenStoryboardBounds, action, startTime, endTime, timeOffset, loopable);

    public bool GenerateCommands(OsbSprite sprite, Box2 bounds, Action<Action, OsbSprite> action = null, double? startTime = null, double? endTime = null, double timeOffset = 0, bool loopable = false)
    {
        var previousState = (State)null;
        var wasVisible = false;
        var everVisible = false;
        Vector2 ImageSizeAt(double time)
        {
            var bitmap = StoryboardObjectGenerator.Current.GetMapsetBitmap(sprite.GetTexturePathAt(time));
            return new(bitmap.Width, bitmap.Height);
        }

        var spriteSize = sprite is OsbAnimation ? (Vector2?)null : ImageSizeAt(0);
        var imageSize = Vector2.One;

        foreach (var state in states)
        {
            var time = state.Time + timeOffset;
            imageSize = spriteSize ?? ImageSizeAt(time);

            PostProcess?.Invoke(state);
            var isVisible = state.IsVisible((int)imageSize.X, (int)imageSize.Y, sprite.Origin, bounds);

            if (isVisible)
            {
                if (!wasVisible && previousState != null) addKeyframes(previousState, previousState.Time + timeOffset);
                everVisible = true;
            }

            if (isVisible || wasVisible) addKeyframes(state, time);
            if (wasVisible && !isVisible) commitKeyframes(imageSize);

            previousState = state;
            wasVisible = isVisible;
        }

        if (wasVisible)
            commitKeyframes(imageSize);

        for (var i = 0; i < segments.Count - 1; i++)
            if (segments[i].Opacities.EndValue > 0) segments[i].Opacities.Add(segments[i].Opacities.EndTime, 0);

        if (everVisible)
        {
            void convert()
            {
                if (loopable) convertToLinearCommands(sprite, startTime, endTime, timeOffset);
                else convertToFittedCommands(sprite);
            }

            if (action != null) action(convert, sprite);
            else convert();
        }

        segments.Clear();
        flipH.Clear();
        flipV.Clear();
        additive.Clear();
        return everVisible;
    }

    private void commitKeyframes(Vector2 imageSize)
    {
        var segment = new Segment { ImageSize = imageSize };
        positions.TransferKeyframes(segment.Positions);
        scales.TransferKeyframes(segment.Scales);
        rotations.TransferKeyframes(segment.Rotations);
        colors.TransferKeyframes(segment.Colors);
        opacities.TransferKeyframes(segment.Opacities);
        segments.Add(segment);
    }

    private void convertToFittedCommands(OsbSprite sprite)
    {
        Vector2 RoundPosition(Vector2 p) => new(MathF.Round(p.X, PositionDecimals), MathF.Round(p.Y, PositionDecimals));
        Vector2 RoundScale(Vector2 v) => new(MathF.Round(v.X, ScaleDecimals), MathF.Round(v.Y, ScaleDecimals));
        float RoundRotation(float r) => MathF.Round(r, RotationDecimals);
        float RoundOpacity(float o) => MathF.Round(o, OpacityDecimals);

        if (segments.Any(s => s.Positions.Any(k => k.Value != new Vector2(320, 240))))
            foreach (var s in segments)
                fit(s.Positions, RoundPosition, p => p, PositionTolerance, (e, a, b) => sprite.Move(e, a.Time, b.Time, RoundPosition(a.Value), RoundPosition(b.Value)));

        if (segments.Any(s => s.Scales.Any(k => k.Value != Vector2.One)))
        {
            var useVectorScaling = segments.Any(s => s.Scales.Any(k => MathF.Abs(k.Value.X - k.Value.Y) * MathF.Max(s.ImageSize.X, s.ImageSize.Y) > ScaleTolerance));
            foreach (var s in segments)
            {
                var size = s.ImageSize;
                if (useVectorScaling)
                    fit(s.Scales, RoundScale, v => new(v.X * size.X, v.Y * size.Y), ScaleTolerance,
                        (e, a, b) => sprite.ScaleVec(e, a.Time, b.Time, RoundScale(a.Value), RoundScale(b.Value)));
                else fit(s.Scales, RoundScale, v => new(v.X * size.X, 0), ScaleTolerance, (e, a, b) => sprite.Scale(e, a.Time, b.Time, RoundScale(a.Value).X, RoundScale(b.Value).X));
            }
        }

        if (segments.Any(s => s.Rotations.Any(k => k.Value != 0)))
            foreach (var s in segments)
                fit(s.Rotations, RoundRotation, r => new(r, 0), RotationTolerance, (e, a, b) => sprite.Rotate(e, a.Time, b.Time, RoundRotation(a.Value), RoundRotation(b.Value)));

        if (segments.Any(s => s.Colors.Any(k => k.Value != CommandColor.White)))
            foreach (var s in segments)
            {
                s.Colors.Simplify3dKeyframes(ColorTolerance, c => new(c.R, c.G, c.B));
                s.Colors.ForEachPair((start, end) => sprite.Color(start.Time, end.Time, start.Value, end.Value), CommandColor.White,
                    c => CommandColor.FromRgb(c.R, c.G, c.B));
            }

        foreach (var s in segments)
            fit(s.Opacities, RoundOpacity, o => new(o, 0), OpacityTolerance, (e, a, b) => sprite.Fade(e, a.Time, b.Time, RoundOpacity(a.Value), RoundOpacity(b.Value)));

        double first = segments[0].Opacities.StartTime, last = segments[^1].Opacities.EndTime;
        writeFlags(flipH, first, last, sprite.FlipH, sprite.FlipH);
        writeFlags(flipV, first, last, sprite.FlipV, sprite.FlipV);
        writeFlags(additive, first, last, sprite.Additive, sprite.Additive);
    }

    private static void writeFlags(KeyframedValue<bool> flag, double first, double last, Action<double> whole, Action<double, double> part)
    {
        var runs = new List<(double From, double To)>();
        flag.ForEachFlag((from, to) => runs.Add((from, to)));
        if (runs.Count == 1 && runs[0].From <= first && runs[0].To >= last) whole(runs[0].From);
        else foreach (var (from, to) in runs) part(from, to);
    }

    private static void fit<T>(KeyframedValue<T> keyframes, Func<T, T> round, Func<T, Vector2> measure, double tolerance, Action<OsbEasing, Keyframe<T>, Keyframe<T>> emit)
    {
        var all = keyframes.ToList();
        bool Same(int i, int j) => Equals(all[i].Value, all[j].Value);
        var first = true;
        EasingFitter.Fit(all.Where((_, i) => i == 0 || !Same(i, i - 1) || i < all.Count - 1 && !Same(i, i + 1)).ToList(), measure, (float)tolerance, (easing, a, b) =>
        {
            if (!Equals(round(a.Value), round(b.Value))) emit(easing, a, b);
            else if (first) emit(OsbEasing.None, a, a);
            first = false;
        });
    }

    private void convertToLinearCommands(OsbSprite sprite, double? startTime, double? endTime, double timeOffset)
    {
        var finalPositions = new KeyframedValue<Vector2>(InterpolatingFunctions.Vector2);
        var finalScales = new KeyframedValue<Vector2>(InterpolatingFunctions.Vector2);
        var finalRotations = new KeyframedValue<float>(InterpolatingFunctions.FloatAngle);
        var finalColors = new KeyframedValue<CommandColor>(InterpolatingFunctions.CommandColor);
        var finalOpacities = new KeyframedValue<float>(InterpolatingFunctions.Float);
        foreach (var s in segments)
        {
            var size = s.ImageSize;
            s.Positions.Simplify2dKeyframes(PositionTolerance, p => p);
            s.Positions.TransferKeyframes(finalPositions);
            s.Scales.Simplify2dKeyframes(ScaleTolerance, v => new(v.X * size.X, v.Y * size.Y));
            s.Scales.TransferKeyframes(finalScales);
            s.Rotations.Simplify1dKeyframes(RotationTolerance, a => a);
            s.Rotations.TransferKeyframes(finalRotations);
            s.Colors.Simplify3dKeyframes(ColorTolerance, c => new(c.R, c.G, c.B));
            s.Colors.TransferKeyframes(finalColors);
            s.Opacities.Simplify1dKeyframes(OpacityTolerance, o => o);
            s.Opacities.TransferKeyframes(finalOpacities);
        }

        var startStateTime = (startTime ?? StartState.Time) + timeOffset;
        var endStateTime = (endTime ?? EndState.Time) + timeOffset;

        finalPositions.ForEachPair((start, end) => sprite.Move(start.Time, end.Time, start.Value, end.Value), new(320, 240),
            p => new(MathF.Round(p.X, PositionDecimals), MathF.Round(p.Y, PositionDecimals)), startStateTime, loopable: true);
        var useVectorScaling = finalScales.Any(k => k.Value.X != k.Value.Y);
        finalScales.ForEachPair((start, end) =>
        {
            if (useVectorScaling)
                sprite.ScaleVec(start.Time, end.Time, start.Value, end.Value);
            else sprite.Scale(start.Time, end.Time, start.Value.X, end.Value.X);
        }, Vector2.One, s => new(MathF.Round(s.X, ScaleDecimals), MathF.Round(s.Y, ScaleDecimals)), startStateTime, loopable: true);
        finalRotations.ForEachPair((start, end) => sprite.Rotate(start.Time, end.Time, start.Value, end.Value), 0,
            r => MathF.Round(r, RotationDecimals), startStateTime, loopable: true);
        finalColors.ForEachPair((start, end) => sprite.Color(start.Time, end.Time, start.Value, end.Value), CommandColor.White,
            c => CommandColor.FromRgb(c.R, c.G, c.B), startStateTime, loopable: true);
        finalOpacities.ForEachPair((start, end) => sprite.Fade(start.Time, end.Time, start.Value, end.Value), -1,
            o => MathF.Round(o, OpacityDecimals), startStateTime, endStateTime, loopable: true);

        flipH.ForEachFlag((fromTime, toTime) => sprite.FlipH(fromTime, toTime));
        flipV.ForEachFlag((fromTime, toTime) => sprite.FlipV(fromTime, toTime));
        additive.ForEachFlag((fromTime, toTime) => sprite.Additive(fromTime, toTime));
    }

    private void addKeyframes(State state, double time)
    {
        positions.Add(time, state.Position);
        scales.Add(time, state.Scale);
        rotations.Add(time, (float)state.Rotation);
        colors.Add(time, state.Color);
        opacities.Add(time, (float)state.Opacity);
        flipH.Add(time, state.FlipH);
        flipV.Add(time, state.FlipV);
        additive.Add(time, state.Additive);
    }

    public class State : IComparable<State>
    {
        public double Time;
        public Vector2 Position = new(320, 240);
        public Vector2 Scale = new(1, 1);
        public double Rotation = 0;
        public CommandColor Color = CommandColor.White;
        public double Opacity = 1;
        public bool FlipH;
        public bool FlipV;
        public bool Additive;

        public bool IsVisible(int width, int height, OsbOrigin origin, Box2 bounds)
        {
            if (Opacity <= 0)
                return false;

            if (Scale.X == 0 || Scale.Y == 0)
                return false;

            if (Additive && Color.R == 0 && Color.G == 0 && Color.B == 0)
                return false;

            if (!bounds.Contains(Position))
            {
                var w = width * Scale.X;
                var h = height * Scale.Y;
                Vector2 originVector;
                switch (origin)
                {
                    default:
                    case OsbOrigin.TopLeft: originVector = Vector2.Zero; break;
                    case OsbOrigin.TopCentre: originVector = new(w * .5f, 0); break;
                    case OsbOrigin.TopRight: originVector = new(w, 0); break;
                    case OsbOrigin.CentreLeft: originVector = new(0, h * .5f); break;
                    case OsbOrigin.Centre: originVector = new(w * .5f, h * .5f); break;
                    case OsbOrigin.CentreRight: originVector = new(w, h * .5f); break;
                    case OsbOrigin.BottomLeft: originVector = new(0, h); break;
                    case OsbOrigin.BottomCentre: originVector = new(w * .5f, h); break;
                    case OsbOrigin.BottomRight: originVector = new(w, h); break;
                }
                var obb = new OrientedBoundingBox(Position, originVector, w, h, Rotation);
                if (!obb.Intersects(bounds))
                    return false;
            }

            return true;
        }

        public int CompareTo(State other)
            => Math.Sign(Time - other.Time);
    }
}

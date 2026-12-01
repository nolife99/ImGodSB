namespace StorybrewScripts;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using OpenTK;
using StorybrewCommon.Animations;
using StorybrewCommon.Storyboarding;
using StorybrewCommon.Storyboarding.Util;
using StorybrewCommon.Storyboarding3d;

// Shapes, ellipses, and halos all in a single scene tree
class Shapes3d
{
    const float DotAlpha = .375f, EdgeDotAlpha = .475f;

    const float SpawnDotShared = .75f;

    const float SpawnHaloRadiusMul = 1.3f, SpawnHaloAlpha = .05f;

    const float FlashTolerancePx = .5f;
    internal bool ChromaDouble = true;

    internal double CubeStartTime = 216579;
    internal float DotSize = 3, EdgeDotSize = 2.4f;
    internal float EdgeThickness = 2;
    internal float FacePeak = .30f;
    internal float FocalPx = 900;
    internal float HaloRadiusMul = 1.7f;
    internal float NearClipPx = 120;
    internal float WorldPerPixel = 1.6f;
    CameraState cameraState;
    StoryboardLayer layer;

    Storyboard scene;

    // slot 0 is a tetrahedron and slot 2 is a cube until CubeStartTime when they swap
    // slot 1 is always an octahedron
    Solid3d solidFor(int slot, double t) => slot switch
    {
        0 => t >= CubeStartTime ? Solid3d.Cube : Solid3d.Tetrahedron,
        1 => Solid3d.Octahedron,
        _ => t >= CubeStartTime ? Solid3d.Tetrahedron : Solid3d.Cube,
    };

    internal void Make(Storyboard storyboard, StoryboardLayer targetLayer)
    {
        scene = storyboard;
        layer = targetLayer;

        var camera = new PerspectiveCamera();
        camera.PositionX.Add(scene.Start, 0f);
        camera.PositionY.Add(scene.Start, 0f);
        camera.PositionZ.Add(scene.Start, -FocalPx * WorldPerPixel);
        camera.TargetPosition.Add(scene.Start, Vector3.Zero);
        camera.NearClip.Add(scene.Start, NearClipPx * WorldPerPixel);
        camera.NearFade.Add(scene.Start, NearClipPx * WorldPerPixel);
        camera.FarFade.Add(scene.Start, FocalPx * WorldPerPixel * 3);
        camera.FarClip.Add(scene.Start, FocalPx * WorldPerPixel * 3);
        cameraState = camera.StateAt(scene.Start);

        for (var slot = 0; slot < 3; slot++)
            foreach (var (start, end) in scene.Runs(t => scene.ShapeCountAt(t) > slot,
                (previous, t) => slot == 0 && previous < CubeStartTime && t >= CubeStartTime))
                makeBody(slot, solidFor(slot, start), start, end, 1, 1, 1, true, spawn: scene.SpawnBefore(slot, start));

        foreach (var (start, end) in scene.Runs(t => scene.RingBlend.ValueAt(t) > .02f && scene.SceneEnvelopeAt(t) > .01f))
            RingSprite.Emit(scene,
                layer,
                start,
                end,
                1,
                t => (.16f + .08f * scene.Power.ValueAt(t) + scene.KickPulseAt(t) * .14f)
                    * MathF.Max(0, 1 - (float)scene.AscensionSecondsAt(t) / 24) * scene.RingBlend.ValueAt(t) * scene.SceneEnvelopeAt(t),
                .25f,
                .004f,
                .01f);

        if (ChromaDouble)
            for (var slot = 0; slot < 3; slot++)
                foreach (var (start, end) in scene.Runs(t => scene.ShapeCountAt(t) > slot && scene.RawPowerAt(t) >= .7f))
                    makeBody(slot, solidFor(slot, start), start, end, 1, 1, .5f * (scene.RawPowerAt(start) >= .95f ? 1 : .7f), false, 2.2f, -1.4f, true);

        foreach (var (start, end) in scene.Runs(t => scene.ShapeCountAt(t) == 1 && scene.IsBeatAt(t) && scene.RawPowerAt(t) < .45f && !scene.IsAscensionAt(t)))
            makeBody(0, Solid3d.Tetrahedron, start, end, -1, .5f, .5f, false);
    }


    // turned about z, then y, then tilted about x
    Quaternion orientation(int slot, double t, float spinMul)
    {
        var spinY = (scene.SpinY.ValueAt(t) + scene.SnapSpinY.ValueAt(t)) * spinMul * (1 + slot * .35f) + slot * 1.1f;
        var spinZ = (float)(t * .00009) * (1 + slot * .2f) + slot * .8f;
        return Quaternion.FromAxisAngle(Vector3.UnitX, scene.TiltXAt(t))
            * Quaternion.FromAxisAngle(Vector3.UnitY, spinY)
            * Quaternion.FromAxisAngle(Vector3.UnitZ, spinZ);
    }

    void makeBody(int slot,
        Solid3d solid,
        double start,
        double end,
        float spinMul,
        float scaleMul,
        float alphaMul,
        bool withExtras,
        float offsetX = 0,
        float offsetY = 0,
        bool tinted = false,
        (double Start, double End)? spawn = null)
    {
        var shatters = scene.Shatters(end);
        var body = new Body
        {
            Slot = slot,
            Solid = solid,
            SpawnTimes = spawn is { } s ? scene.Steps(s.Start, s.End).Where(t => t < start).ToArray() : [],
            Times = scene.Steps(start, end).ToArray(),
            Shatters = shatters,
            EndTime = shatters ? end + scene.DeathMs * .5 : end
        };

        var root = body.Root;
        root.Add(body.Spin);
        if (tinted) root.Coloring.Add(start, new(.56f, .69f, 1f));
        root.ScaleZ.Add(scene.Start, 0);
        foreach (var t in body.AllTimes)
        {
            var (position, scale) = t < start ? scene.SpawnWorld(slot, t) : scene.BodyWorld(slot, t);
            if (t >= start) (position, scale) = (position + new Vector3(offsetX, offsetY, 0), scale * scaleMul);

            var size = scale * solid.Scale * WorldPerPixel;
            move(root, t, (position + new Vector3(scene.CenterX - 320, scene.CenterY - 240, 0)) * new Vector3(-WorldPerPixel, WorldPerPixel, -WorldPerPixel));
            root.ScaleX.Add(t, -size);
            root.ScaleY.Add(t, size);
            body.Spin.Rotation.Add(t, orientation(slot, t, spinMul));
        }

        addEdges(body, alphaMul);
        if (withExtras)
        {
            addVertexDots(body);
            addEdgeDots(body);
            addHalo(body);
        }

        root.GenerateTreeSprite(layer);
        foreach (var t in scene.Steps(spawn?.Start ?? start, body.EndTime).Append(body.EndTime).Distinct()) root.GenerateTreeStates(t, cameraState);
        root.GenerateTreeCommands();
        root.DoTreeSprite(sprite => CommandSplitter.Split(sprite, layer, scene.Split, CancellationToken.None));

        if (withExtras) makeFaces(body);
    }

    CommandGenerator configure(CommandGenerator generator, int scaleDecimals)
    {
        generator.PositionTolerance = scene.PositionTolerance;
        generator.ScaleTolerance = scene.PositionTolerance;
        generator.RotationTolerance = scene.RotationTolerance;
        generator.OpacityTolerance = scene.FadeTolerance;
        generator.ScaleDecimals = scaleDecimals;
        return generator;
    }

    void addEdges(Body body, float alphaMul)
    {
        var start = body.Start;
        for (var edge = 0; edge < body.Solid.Edges.Length; edge++)
        {
            Vector3 from = body.Solid.Vertices[body.Solid.Edges[edge].From], to = body.Solid.Vertices[body.Solid.Edges[edge].To];
            var line = new Line3d
            {
                SpritePath = scene.PixelPath,
                SpriteOrigin = OsbOrigin.Centre,
                Additive = true,
                UseDistanceFade = false
            };

            configure(line.Generator, 1);
            line.Thickness.Add(start, EdgeThickness);
            line.StartPosition.Add(start, from);
            foreach (var t in body.Times)
            {
                var age = t - start;
                var drawProgress = Storyboard.SmoothStep((float)((age - edge * scene.EdgeStaggerMs) / scene.EdgeDrawOnMs));
                var spin = body.Spin.WorldTransformAt(t);
                var depth = ((Vector3.TransformVector(from, spin).Z + Vector3.TransformVector(to, spin).Z) / 2 + 1.9f) / 3.8f;
                var alpha = drawProgress <= 0 ? 0
                    : ((.18f + .5f * depth) * (.45f + .55f * scene.Power.ValueAt(t)) + scene.KickPulseAt(t) * .4f + scene.LeadPulseAt(t) * .25f)
                    * scene.ShapeEnvelopeAt(t) * alphaMul * (.15f + .85f * drawProgress) * (float)Math.Min(1, age / 600);

                line.EndPosition.Add(t, Vector3.Lerp(from, to, drawProgress));
                line.Opacity.Add(t, MathF.Min(1, alpha));
            }

            if (body.Shatters)
            {
                move(line, body.End, Vector3.Zero);
                move(line, body.EndTime, shatterOffset(body), EasingFunctions.QuadOut);
                line.Opacity.Add(body.EndTime, 0, EasingFunctions.QuadOut);
            }

            body.Spin.Add(line);
        }
    }

    Vector3 shatterOffset(Body body)
    {
        var angle = scene.Random(0, MathF.Tau);
        var distance = scene.ShatterDistance * WorldPerPixel;
        return Vector3.Transform(new Vector3(MathF.Cos(angle) * distance / body.Root.ScaleX.EndValue, MathF.Sin(angle) * distance / body.Root.ScaleY.EndValue, 0),
            Quaternion.Invert(body.Spin.Rotation.EndValue));
    }

    Dot newDot()
    {
        var dot = new Dot
        {
            SpritePath = scene.CirclePath,
            Additive = true,
            UseDistanceFade = false,
            RotationMode = RotationMode.Fixed
        };

        configure(dot.Generator, 4);
        return dot;
    }

    Vector2 dotScale(Body body, double t, float size)
    {
        var shapeScale = body.ShapeTransformAt(t).ExtractScale();
        var pixels = size / scene.ImageWidth(scene.CirclePath) / (float)cameraState.ResolutionScale;
        return new(pixels / shapeScale.X, pixels / shapeScale.Y);
    }

    static void move(Node3d node, double t, Vector3 position, Func<double, double> easing = null)
    {
        node.PositionX.Add(t, position.X, easing);
        node.PositionY.Add(t, position.Y, easing);
        node.PositionZ.Add(t, position.Z, easing);
    }

    static void place(Node3d node, double t, Vector3 position, float alpha, Func<double, double> easing = null)
    {
        move(node, t, position, easing);
        node.Opacity.Add(t, alpha, easing);
    }

    void addVertexDots(Body body)
    {
        var dots = body.Solid.Vertices.Select(vertex =>
        {
            var dot = newDot();
            move(dot, scene.Start, vertex);
            return dot;
        }).ToArray();

        var fadeInFrom = body.SpawnTimes.Length > 0 ? SpawnDotShared : 0;
        foreach (var t in body.AllTimes)
        {
            var alpha = DotAlpha * scene.ShapeEnvelopeAt(t) * (t < body.Start
                ? SpawnDotShared * scene.Slots.SpawnLevelAt(body.Slot, t)
                : fadeInFrom + (1 - fadeInFrom) * (float)Math.Min(1, (t - body.Start) / 600));

            var scale = dotScale(body, t, DotSize);
            foreach (var dot in dots)
            {
                dot.Opacity.Add(t, alpha);
                dot.SpriteScale.Add(t, scale);
            }
        }

        for (var i = 0; i < dots.Length; i++)
        {
            if (body.Shatters)
            {
                move(dots[i], body.End, body.Solid.Vertices[i]);
                place(dots[i], body.EndTime, body.Solid.Vertices[i] + shatterOffset(body), 0, EasingFunctions.CubicOut);
            }

            body.Spin.Add(dots[i]);
        }
    }

    void addEdgeDots(Body body)
    {
        var times = body.Times;
        var scales = times.Select(t => dotScale(body, t, EdgeDotSize)).ToArray();
        for (var edge = 0; edge < body.Solid.Edges.Length; edge++)
        {
            Vector3 from = body.Solid.Vertices[body.Solid.Edges[edge].From], to = body.Solid.Vertices[body.Solid.Edges[edge].To];
            var phases = times.Select(t => scene.EdgeDotPhase.ValueAt(t) + edge * .37f + body.Slot * .5f).ToArray();
            for (var first = 1; first < times.Length; first++)
            {
                var lap = MathF.Floor(phases[first]);
                if (lap == MathF.Floor(phases[first - 1])) continue;

                var last = first;
                while (last + 1 < times.Length && MathF.Floor(phases[last + 1]) == lap) last++;
                if (times[first] - body.Start > edge * scene.EdgeStaggerMs + scene.EdgeDrawOnMs)
                {
                    var dot = newDot();
                    var endsAtVertex = last + 1 < times.Length;
                    double Crossing(int q, float phase) => times[q] + (phase - phases[q]) / (phases[q + 1] - phases[q]) * (times[q + 1] - times[q]);
                    void Key(double t, float along, Vector2 scale)
                    {
                        place(dot, t, Vector3.Lerp(from, to, along), EdgeDotAlpha * scene.ShapeEnvelopeAt(t));
                        dot.SpriteScale.Add(t, scale);
                    }

                    dot.Start = Crossing(first - 1, lap);
                    dot.End = endsAtVertex ? Crossing(last, lap + 1) : times[last];
                    Key(dot.Start, 0, dotScale(body, dot.Start, EdgeDotSize));
                    for (var q = first; q <= last; q++) Key(times[q], phases[q] - lap, scales[q]);
                    if (endsAtVertex) Key(dot.End, 1, dotScale(body, dot.End, EdgeDotSize));

                    dot.GenerateTreeStates(dot.Start, cameraState, body.SpinStateAt(dot.Start));
                    if (endsAtVertex) dot.GenerateTreeStates(dot.End, cameraState, body.SpinStateAt(dot.End));
                    body.Spin.Add(dot);
                }

                first = last;
            }
        }
    }

    void addHalo(Body body)
    {
        var glowSize = scene.ImageWidth(scene.GlowPath);
        var halo = new Sprite3d
        {
            SpritePath = scene.GlowPath,
            Additive = true,
            UseDistanceFade = false,
            RotationMode = RotationMode.Fixed
        };

        var generator = configure(halo.Generator, 4);
        generator.ScaleTolerance = .002 * glowSize;
        generator.OpacityTolerance = .008;

        void Add(double t, float radiusMul, float alpha)
        {
            halo.Opacity.Add(t, alpha);
            halo.SpriteScale.Add(t, new(2 * radiusMul / body.Solid.Scale / WorldPerPixel / glowSize / (float)cameraState.ResolutionScale));
        }

        float Glow(double t) => .045f + .045f * scene.VocalWaveAt(t) * (scene.IsVocalAt(t) ? 1 : .4f);

        float fromRadius = HaloRadiusMul, fromAlpha = 0;
        foreach (var t in body.SpawnTimes)
        {
            fromAlpha = SpawnHaloAlpha * scene.Slots.SpawnLevelAt(body.Slot, t) * scene.ShapeEnvelopeAt(t);
            fromRadius = SpawnHaloRadiusMul;
            Add(t, fromRadius, fromAlpha);
        }

        foreach (var t in body.Times)
        {
            var alpha = (Glow(t) + .03f * scene.KickPulseAt(t)) * scene.ShapeEnvelopeAt(t);
            var ramp = (float)Math.Min(1, (t - body.Start) / 900);
            Add(t, fromRadius + (HaloRadiusMul - fromRadius) * ramp, fromAlpha + (alpha - fromAlpha) * ramp);
        }

        if (body.Shatters)
            foreach (var t in scene.Steps(body.End, body.EndTime).Skip(1).Append(body.EndTime).Distinct())
                halo.Opacity.Add(t, Glow(t) * scene.ShapeEnvelopeAt(t) * (1 - Storyboard.SmoothStep((float)((t - body.End) / (body.EndTime - body.End)))));

        body.Root.Add(halo);
    }

    void makeFaces(Body body)
    {
        var (slot, solid, times) = (body.Slot, body.Solid, body.Times);
        var duration = scene.BeatMs * .85;
        var lastHatBeat = long.MinValue;
        for (var q = 0; q < times.Length; q++)
        {
            var t = times[q];
            if (scene.HatLevelAt(t) <= 0 || t - times[0] < 900) continue;

            var hatBeat = scene.BeatPhase(t, scene.BeatMs).Index;
            if (hatBeat == lastHatBeat) continue;

            lastHatBeat = hatBeat;

            var peak = FacePeak * scene.ShapeEnvelopeAt(t);
            var hitTime = scene.Start + hatBeat * scene.BeatMs;
            if (peak < scene.MinVisibleAlpha || hitTime + duration > times[^1]) continue;

            var screen = new Vector2[solid.Vertices.Length];
            var transform = body.ShapeTransformAt(t) * cameraState.ViewProjection;
            for (var i = 0; i < screen.Length; i++) screen[i] = cameraState.ToScreen(transform, solid.Vertices[i]).Xy;

            // alternate between the largest and second-largest faces each time
            var face = solid.Faces.OrderByDescending(f => screenArea(f, screen)).ElementAt((int)((hatBeat + slot) % 2));
            var corners = face.Select(v => screen[v]).ToArray();
            if (corners.Length == 4 && flashParallelogram(corners, hitTime, duration, peak)) continue;

            flashTriangle(corners[0], corners[1], corners[2], hitTime, duration, peak);
            if (corners.Length == 4) flashTriangle(corners[0], corners[2], corners[3], hitTime, duration, peak);
        }
    }

    // https://en.wikipedia.org/wiki/Shoelace_formula
    static float screenArea(int[] face, Vector2[] screen)
    {
        float area = 0;
        for (var v = 0; v < face.Length; v++) area += Vector2.PerpDot(screen[face[v]], screen[face[(v + 1) % face.Length]]);

        return MathF.Abs(area);
    }

    // For the cube face. Any parallelogram can be formed by 2 congruent right triangles and a rectangle
    bool flashParallelogram(Vector2[] corners, double hit, double duration, float peak)
    {
        var u = (corners[1] - corners[0] + corners[2] - corners[3]) / 2;
        var v = (corners[3] - corners[0] + corners[2] - corners[1]) / 2;
        var a = (corners[0] + corners[1] + corners[2] + corners[3]) / 4 - (u + v) / 2;
        Vector2[] fitted = [a, a + u, a + u + v, a + v];
        for (var i = 0; i < 4; i++)
            if ((fitted[i] - corners[i]).Length > FlashTolerancePx)
                return false;

        if (v.LengthSquared > u.LengthSquared) (u, v) = (v, u);
        var along = u.Normalized();
        if (Vector2.Dot(v, along) < 0) (a, u, along) = (a + u, -u, -along);
        var slant = along * Vector2.Dot(v, along);
        var rise = v - slant;

        var rectangleWidth = u.Length - slant.Length;
        if (rectangleWidth > FlashTolerancePx)
        {
            var center = a + slant + rise / 2 + along * (rectangleWidth / 2);
            if (!onScreen(center, new(rectangleWidth, rise.Length), MathF.Atan2(along.Y, along.X))) return true;

            var sprite = layer.CreateSprite(scene.PixelPath, OsbOrigin.Centre, center);
            sprite.Rotate(hit, MathF.Atan2(along.Y, along.X));
            sprite.ScaleVec(hit, rectangleWidth, rise.Length);
            sprite.Additive(hit);
            sprite.Fade(OsbEasing.Out, hit, hit + duration, MathF.Round(peak, 3), 0);
        }

        flashRightTriangle(a + slant, -slant, rise, hit, duration, peak);
        flashRightTriangle(a + u + rise, -rise, slant, hit, duration, peak);
        return true;
    }

    // For the triangular faces. Any triangle can be formed by 2 right triangles
    // For the rare chance that a triangular face has a right angle we can avoid an extra sprite
    // https://en.wikipedia.org/wiki/Vector_projection
    void flashTriangle(Vector2 p0, Vector2 p1, Vector2 p2, double hit, double duration, float peak)
    {
        float d01 = (p1 - p0).LengthSquared, d12 = (p2 - p1).LengthSquared, d02 = (p2 - p0).LengthSquared;
        var (a, b, apex) = d01 >= d12 && d01 >= d02 ? (p0, p1, p2) :
            d12 >= d02 ? (p1, p2, p0) : (p0, p2, p1);

        var edge = b - a;
        var foot = a + edge * (Vector2.Dot(apex - a, edge) / edge.LengthSquared);
        flashRightTriangle(foot, a - foot, apex - foot, hit, duration, peak);
        flashRightTriangle(foot, b - foot, apex - foot, hit, duration, peak);
    }

    // Skips triangles with close to zero area
    void flashRightTriangle(Vector2 corner, Vector2 legA, Vector2 legB, double hit, double duration, float peak)
    {
        if (legA.Length <= FlashTolerancePx || legB.Length <= FlashTolerancePx) return;

        var (side, other) = Vector2.PerpDot(legA, legB) < 0 ? (legA, legB) : (legB, legA);

        var center = corner + (legA + legB) / 2;
        if (!onScreen(center, new(side.Length, other.Length), MathF.Atan2(side.Y, side.X))) return;

        var sprite = layer.CreateSprite(scene.FacePath, OsbOrigin.Centre, center);
        sprite.Rotate(hit, MathF.Atan2(side.Y, side.X));
        sprite.ScaleVec(hit, side.Length / scene.ImageWidth(scene.FacePath), other.Length / scene.ImageWidth(scene.FacePath));
        sprite.Additive(hit);
        sprite.Fade(OsbEasing.Out, hit, hit + duration, MathF.Round(peak, 3), 0);
    }

    static bool onScreen(Vector2 center, Vector2 size, float rotation) => OsbSprite.InScreenBounds(center, size, rotation, size / 2);

    sealed class Body
    {
        internal readonly Node3d Root = new(), Spin = new();
        internal double EndTime;
        internal bool Shatters;
        internal int Slot;
        internal Solid3d Solid;
        internal double[] SpawnTimes, Times;
        internal double Start => Times[0];
        internal double End => Times[^1];
        internal IEnumerable<double> AllTimes => SpawnTimes.Concat(Times);
        internal Matrix4 ShapeTransformAt(double t) => Spin.WorldTransformAt(t) * Root.WorldTransformAt(t);
        internal Object3dState SpinStateAt(double t) => new(ShapeTransformAt(t), Root.Coloring.ValueAt(t), Root.Opacity.ValueAt(t));
    }

    sealed class Dot : Sprite3d
    {
        internal double Start = double.NegativeInfinity, End = double.PositiveInfinity;

        public override void GenerateStates(double time, CameraState cameraState, Object3dState object3dState)
        {
            if (time >= Start && time <= End) base.GenerateStates(time, cameraState, object3dState);
        }
    }
}

namespace StorybrewScripts;

using System;
using System.Threading;
using OpenTK.Graphics;
using StorybrewCommon.Storyboarding;
using StorybrewCommon.Storyboarding.Util;

class Background
{
    Storyboard scene;

    internal void Init(Storyboard storyboard) => scene = storyboard;

    internal void MakeBg(StoryboardLayer layer)
    {
        var sprite = layer.CreateSprite(scene.PixelPath, OsbOrigin.Centre, scene.Center);
        sprite.ScaleVec(scene.Start, 854, 480);
        sprite.Color(scene.Start, .055, .063, .086);

        sprite.Fade(scene.Start, scene.Start + (int)scene.SceneFadeInMs, 0, 1);
        sprite.Fade(scene.FadeOutStart, scene.End, 1, 0);
    }

    internal void MakeGlow(StoryboardLayer layer)
    {
        var glowSize = scene.ImageWidth(scene.GlowPath);
        var generator = new CommandGenerator
        {
            ScaleTolerance = .002 * glowSize,
            OpacityTolerance = .01
        };

        foreach (var t in scene.Steps(scene.Start, scene.End, 2 * scene.SampleStep))
        {
            var vocalWave = scene.VocalWaveAt(t) * (scene.IsVocalAt(t) ? 1 : .25f);
            var ascension = (float)scene.AscensionSecondsAt(t);
            var glowAlpha = .05f + .09f * vocalWave + .11f * scene.KickPulseAt(t) + MathF.Min(.2f, ascension * .012f);
            var glowRadius = 150 + 40 * vocalWave + ascension * 6;
            generator.Add(new()
            {
                Time = t,
                Position = scene.Center,
                Scale = new(2 * glowRadius / glowSize),
                Opacity = glowAlpha * scene.SceneEnvelopeAt(t),
                Additive = true
            });
        }

        var sprite = layer.CreateSprite(scene.GlowPath, OsbOrigin.Centre, scene.Center);

        var accentTint = new Color4(1 - (1 - .56f) * .45f, 1 - (1 - .69f) * .45f, 1f, 1f);
        var white = new Color4(1f, 1f, 1f, 1f);
        sprite.Color(scene.Start, white);
        for (var section = 0; section < scene.Sections.GetLength(0); section++)
        {
            double start = scene.Sections[section, 0], end = scene.Sections[section, 1];
            bool loudest = scene.Sections[section, 2] >= .95, ascension = scene.Sections[section, 6] > 0;
            if (!loudest && !ascension) continue;

            sprite.Color(OsbEasing.InOutSine, start - 300, start + 300, white, accentTint);
            if (!ascension) sprite.Color(OsbEasing.InOutSine, end - 300, end + 300, accentTint, white);
        }

        generator.GenerateCommands(sprite);
        CommandSplitter.Split(sprite, layer, scene.Split, CancellationToken.None);
    }

    internal void BeatRings(StoryboardLayer layer)
    {
        var duration = 8 * scene.BeatMs;
        for (var hit = (double)scene.Start; hit + duration <= scene.End; hit += 16 * scene.BeatMs)
        {
            if (!scene.IsBeatAt(hit + 30)) continue;

            var sprite = layer.CreateSprite(scene.RingPath, OsbOrigin.Centre, scene.Center);
            sprite.Additive(hit);
            sprite.Scale(OsbEasing.Out, hit, hit + duration, MathF.Round(scene.OrbitRadiusAt(hit) / scene.RingImageRadius, 4), MathF.Round(620 / scene.RingImageRadius, 4));
            var peakAlpha = MathF.Round(.13f * (.5f + .5f * scene.Power.ValueAt(hit)) * scene.SceneEnvelopeAt(hit), 3);
            sprite.Fade(OsbEasing.Out, hit, hit + duration * .12, 0, peakAlpha);
            sprite.Fade(OsbEasing.In, hit + duration * .12, hit + duration, peakAlpha, 0);
        }
    }

    internal void MakeEllipseEchoes(StoryboardLayer layer)
    {
        makeEcho(layer, 1.6f, .045f);
        makeEcho(layer, 2.3f, .025f);
    }

    void makeEcho(StoryboardLayer layer, float radiusMul, float alpha)
    {
        foreach (var (start, end) in scene.Runs(t => scene.RingBlend.ValueAt(t) > .02f))
            RingSprite.Emit(scene,
                layer,
                start,
                end,
                radiusMul,
                t => alpha * (.6f + .4f * scene.Power.ValueAt(t)) * scene.RingBlend.ValueAt(t) * scene.SceneEnvelopeAt(t),
                1.5f,
                scene.RotationTolerance,
                .01f,
                .004f);
    }

    // Most visible at the ascension part
    internal void MakeVeils(StoryboardLayer layer)
    {
        var glowSize = scene.ImageWidth(scene.GlowPath);
        var baseScale = 300 / glowSize;
        for (var j = 0; j < 3; j++)
        {
            var generator = new CommandGenerator
            {
                PositionTolerance = 1,
                ScaleTolerance = .002 * glowSize,
                OpacityTolerance = .008
            };

            foreach (var t in scene.Steps(scene.Start, scene.End, 4 * scene.SampleStep))
            {
                var centerX = scene.CenterX + 270 * MathF.Sin((float)(t / 17000 + j * 2.1));
                var centerY = 110 + j * 130 + 34 * MathF.Sin((float)(t / 23000 + j * 1.4));
                var scaleY = baseScale * (.5f + .1f * MathF.Sin((float)(t / 9000 + j)));
                var alpha = (.022f + .02f * scene.VocalWaveAt(t)) * (scene.IsVocalAt(t) ? 1 : .35f) * scene.SceneEnvelopeAt(t);
                generator.Add(new()
                {
                    Time = t,
                    Position = new(centerX, centerY),
                    Scale = new(baseScale * 3.4f, scaleY),
                    Opacity = alpha,
                    Additive = true
                });
            }

            var sprite = layer.CreateSprite(scene.GlowPath);
            generator.GenerateCommands(sprite);
            CommandSplitter.Split(sprite, layer, scene.Split, CancellationToken.None);
        }
    }
}
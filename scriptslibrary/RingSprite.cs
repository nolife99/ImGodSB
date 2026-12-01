namespace StorybrewScripts;

using System;
using System.Threading;
using OpenTK;
using StorybrewCommon.Storyboarding;
using StorybrewCommon.Storyboarding.Util;

// shared code for the ellipsis rings
static class RingSprite
{
    internal static void Emit(Storyboard scene,
        StoryboardLayer layer,
        double start,
        double end,
        float radiusMul,
        Func<double, float> alphaAt,
        float sizeTolerance,
        float rotationTolerance,
        float fadeTolerance,
        float minAlpha = 0)
    {
        var generator = new CommandGenerator
        {
            ScaleTolerance = sizeTolerance * scene.ImageWidth(scene.RingPath) / scene.RingImageRadius,
            RotationTolerance = rotationTolerance,
            OpacityTolerance = fadeTolerance
        };

        float angle = 0, peak = 0;
        foreach (var t in scene.Steps(start, end))
        {
            var (major, minor, tilt) = scene.RingEllipse(t, radiusMul);
            angle = Storyboard.Unwrap(angle, tilt, MathF.PI);
            var alpha = alphaAt(t) * (float)Math.Min(1, Math.Min((t - start) / 400, (end - t) / 400));
            peak = MathF.Max(peak, alpha);
            generator.Add(new()
            {
                Time = t,
                Position = scene.Center,
                Scale = new Vector2(major, minor) / scene.RingImageRadius,
                Rotation = angle,
                Opacity = alpha,
                Additive = true
            });
        }

        if (peak <= minAlpha) return;

        var sprite = layer.CreateSprite(scene.RingPath);
        generator.GenerateCommands(sprite);
        CommandSplitter.Split(sprite, layer, scene.Split, CancellationToken.None);
    }
}

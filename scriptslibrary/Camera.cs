namespace StorybrewCommon.Storyboarding3d;

using System;
using Mapset;
using OpenTK;

public abstract class Camera
{
    public Vector2 Resolution = new(1366, 768);
    public double ResolutionScale { get { return OsuHitObject.StoryboardSize.Y / Resolution.Y; } }
    public double AspectRatio { get { return Resolution.X / Resolution.Y; } }

    public float DistanceForHorizontalFov(double fov)
    {
        return (float)(Resolution.X * .5 / Math.Tan(MathHelper.DegreesToRadians(fov) * .5));
    }
    public float DistanceForVerticalFov(double fov)
    {
        return (float)(Resolution.Y * .5 / Math.Tan(MathHelper.DegreesToRadians(fov) * .5));
    }

    public abstract CameraState StateAt(double time);
}
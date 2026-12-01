namespace StorybrewCommon.Storyboarding3d;

using OpenTK;
using Storyboarding.CommandValues;

public class Object3dState
{
    public static readonly Object3dState InitialState = new(Matrix4.Identity, CommandColor.White, 1);

    public readonly Matrix4 WorldTransform;
    public readonly CommandColor Color;
    public readonly float Opacity;

    public Object3dState(Matrix4 worldTransform, CommandColor color, float opacity)
    {
        WorldTransform = worldTransform;
        Color = color;
        Opacity = opacity;
    }
}
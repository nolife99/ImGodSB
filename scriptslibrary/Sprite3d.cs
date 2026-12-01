namespace StorybrewCommon.Storyboarding3d;

using System;
using System.Collections.Generic;
using Animations;
using OpenTK;
using Storyboarding;
using Storyboarding.Util;

public class Sprite3d : Node3d, HasOsbSprites
{
    private OsbSprite sprite;
    public IEnumerable<OsbSprite> Sprites { get { yield return sprite; } }

    public string SpritePath;
    public OsbOrigin SpriteOrigin = OsbOrigin.Centre;
    public bool Additive;
    public RotationMode RotationMode = RotationMode.UnitY;
    public bool UseDistanceFade = true;

    public readonly KeyframedValue<Vector2> SpriteScale = new(InterpolatingFunctions.Vector2, Vector2.One);
    public readonly KeyframedValue<double> SpriteRotation = new(InterpolatingFunctions.DoubleAngle);

    public readonly CommandGenerator Generator = new();
    public override IEnumerable<CommandGenerator> CommandGenerators { get { yield return Generator; } }

    public override void GenerateSprite(StoryboardSegment segment)
    {
        sprite = sprite ?? segment.CreateSprite(SpritePath, SpriteOrigin);
    }

    public override void GenerateStates(double time, CameraState cameraState, Object3dState object3dState)
    {
        var wvp = object3dState.WorldTransform * cameraState.ViewProjection;
        var screenPosition = cameraState.ToScreen(wvp, Vector3.Zero);

        var angle = 0.0;
        switch (RotationMode)
        {
            case RotationMode.UnitX:
            {
                var unitXPosition = cameraState.ToScreen(wvp, Vector3.UnitX);
                var delta = unitXPosition - screenPosition;
                angle += (float)Math.Atan2(delta.Y, delta.X);
            }
                break;
            case RotationMode.UnitY:
            {
                var unitYPosition = cameraState.ToScreen(wvp, Vector3.UnitY);
                var delta = unitYPosition - screenPosition;
                angle += (float)Math.Atan2(delta.Y, delta.X) - Math.PI * .5;
            }
                break;
        }

        var previousState = Generator.EndState;
        var rotation = InterpolatingFunctions.DoubleAngle(previousState?.Rotation ?? 0 - SpriteRotation.ValueAt(previousState?.Time ?? time), angle, 1) + SpriteRotation.ValueAt(time);

        var scale = SpriteScale.ValueAt(time)
            * object3dState.WorldTransform.ExtractScale().Xy
            * (float)(cameraState.FocusDistance / screenPosition.W)
            * (float)cameraState.ResolutionScale;

        var opacity = screenPosition.W < 0 ? 0 : object3dState.Opacity;
        if (UseDistanceFade) opacity *= cameraState.OpacityAt(screenPosition.W);

        Generator.Add(new()
        {
            Time = time,
            Position = screenPosition.Xy,
            Scale = scale,
            Rotation = rotation,
            Color = object3dState.Color,
            Opacity = opacity,
            Additive = Additive,
        });
    }

    public override void GenerateCommands(Action<Action, OsbSprite> action, double? startTime, double? endTime, double timeOffset, bool loopable)
    {
        Generator.GenerateCommands(sprite, action, startTime, endTime, timeOffset, loopable);
    }
}

public enum RotationMode
{
    Fixed,
    UnitX,
    UnitY,
}
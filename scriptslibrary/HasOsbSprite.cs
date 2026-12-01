namespace StorybrewCommon.Storyboarding3d;

using System.Collections.Generic;
using Storyboarding;

public interface HasOsbSprites
{
    IEnumerable<OsbSprite> Sprites { get; }
}
using System;

namespace CatOnASkateboard.TweeningStudio
{
    /// <summary>Transform property driven by a track.</summary>
    public enum TweenChannel { Position, Rotation, Scale }

    /// <summary>Transform components written by the track.</summary>
    [Flags]
    public enum TweenAxes { X = 1, Y = 2, Z = 4, XY = X | Y, XYZ = X | Y | Z }

    /// <summary>Coordinates used for the track's keys.</summary>
    public enum TweenSpace { Local, World, Anchored }

    /// <summary>Interpolation from this key to the next.</summary>
    public enum TweenInterpolation { Step, Linear, Cubic }

    /// <summary>How rotation moves between key values.</summary>
    public enum TweenRotation { Quaternion, Euler }

    /// <summary>What the timeline does at its endpoints.</summary>
    public enum TweenLoop { Once, Loop, PingPong }

    /// <summary>Clock used when the caller provides both scaled and unscaled time.</summary>
    public enum TweenClock { Scaled, Unscaled, Manual }

    /// <summary>What stays on the targets after playback stops.</summary>
    public enum TweenStop { KeepPose, Restore, Finish }
}

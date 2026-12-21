using UnityEngine;

namespace CatOnASkateboard.TweeningStudio
{
    /// <summary>Determines when a spline point's pose starts to take effect.</summary>
    public enum TweenPoseTransition
    {
        [InspectorName("From Previous Point")] FromPreviousPoint,
        [InspectorName("Instant at Point")] Instant,
        [InspectorName("From Spline Start")] FromStart
    }
}

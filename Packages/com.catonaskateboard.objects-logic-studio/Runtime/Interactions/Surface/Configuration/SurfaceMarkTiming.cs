using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Stores the lifetime, fade and permanent state for one mark.</summary>
    internal readonly struct SurfaceMarkTiming
    {
        #region Fields
        internal readonly float Lifetime;
        internal readonly float Fade;
        internal readonly bool Permanent;
        #endregion
        #region Methods
        #region Configuration
        /// <summary>Uses the shared lifetime or a spray rule for the hit surface.</summary>
        /// <param name="settings">Default lifetime and fade.</param>
        /// <param name="rule">Optional timed or permanent override.</param>
        internal SurfaceMarkTiming(SurfaceTrailSettings settings, SpraySurfaceRule rule = null)
        {
            Lifetime = rule != null && rule.TrailMode == SprayTrailMode.Timed ? rule.TrailLifetime : settings.Lifetime;
            Fade = rule != null && rule.TrailMode == SprayTrailMode.Timed ? rule.TrailFadeDuration : settings.FadeDuration;
            Permanent = rule != null && rule.TrailMode == SprayTrailMode.Permanent;
        }

        /// <summary>Checks whether a hit can refresh a mark with the same timing.</summary>
        /// <param name="other">Timing to compare with this mark.</param>
        /// <returns>True when both marks are permanent or share the same lifetime and fade.</returns>
        internal bool Matches(SurfaceMarkTiming other)
        {
            return Permanent == other.Permanent && (Permanent || Lifetime.Equals(other.Lifetime) && Fade.Equals(other.Fade));
        }

        /// <summary>Builds the timing values read by the surface mark shader.</summary>
        /// <param name="born">Time of the last hit that refreshed the mark.</param>
        /// <returns>Start time, lifetime, fade duration and permanent flag.</returns>
        internal Vector4 ShaderValue(float born)
        {
            return new Vector4(born, Lifetime, Fade, Permanent ? 1f : 0f);
        }
        #endregion
        #endregion
    }
}

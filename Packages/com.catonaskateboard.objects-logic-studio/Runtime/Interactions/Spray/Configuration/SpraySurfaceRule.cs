using System;
using CatOnASkateboard.StudioIdentity;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Chooses how long marks last after a surface rule takes effect.</summary>
    public enum SprayTrailMode { Normal, Timed, Permanent }

    /// <summary>Sets what changes after repeated hits on an object with matching flags.</summary>
    [Serializable]
    public sealed class SpraySurfaceRule
    {
        #region Fields
        [Header("Surface Rule")]
        [Tooltip("Flags to look for on the object hit by the spray.")]
        public ObjectFlag[] Flags = Array.Empty<ObjectFlag>();
        [Tooltip("Any needs one selected flag. All needs every selected flag.")]
        public ObjectFlagMatch Match;
        [Tooltip("Seconds of repeated hits before this rule applies.")]
        [Range(0.01f, 10f)]
        public float Exposure = 0.5f;
        [Tooltip("Seconds without a hit before unfinished exposure resets.")]
        [Range(0.01f, 2f)]
        public float ContactGap = 0.2f;
        [Tooltip("Mesh, material, and visibility changes applied when the exposure time is reached.")]
        public ItemAppearanceSettings Appearance = new ItemAppearanceSettings();
        [Tooltip("Multiply the material color once when the rule takes effect.")]
        public ContactEffects Tint = new ContactEffects();
        [Tooltip("Normal follows Leave Trail. Timed and Permanent leave marks after exposure, even with Leave Trail off.")]
        public SprayTrailMode TrailMode;
        [Tooltip("Seconds a Timed mark stays on this object, including its fade.")]
        [Range(0.1f, 300f)]
        public float TrailLifetime = 30f;
        [Tooltip("Last seconds of a Timed mark's life spent fading out.")]
        [Range(0.1f, 120f)]
        public float TrailFadeDuration = 6f;
        #endregion
        #region Methods
        #region Validation
        /// <summary>Checks the flag filter, effects, and mark timing used by this rule.</summary>
        /// <param name="warning">First setting that needs a fix.</param>
        /// <returns>True when this rule can respond to a matching surface.</returns>
        public bool TryValidate(out string warning)
        {
            warning = "Use positive exposure and contact gap, and choose Any or All for the flag filter.";
            if (!InteractionValues.Positive(Exposure) || !InteractionValues.Positive(ContactGap)
                || Match is not (ObjectFlagMatch.Any or ObjectFlagMatch.All))
                return false;
            if (!ObjectFlagRules.TryValidate(Flags, false, out warning))
                return false;
            warning = "Configure appearance, tint or a dedicated trail lifetime for this surface rule.";
            if (Appearance == null || Tint == null || !Appearance.HasChanges && !Tint.Tint && TrailMode == SprayTrailMode.Normal)
                return false;
            if (!Appearance.TryValidate(out warning) || !Tint.TryValidate(out warning))
                return false;
            warning = "Surface tint cannot consume an item or replace meshes; use Appearance for replacements.";
            if (Tint.Consume || Tint.Meshes.Length > 0)
                return false;
            warning = "Choose a trail mode and use positive custom lifetime and fade, with fade no longer than lifetime.";
            if (TrailMode is not (SprayTrailMode.Normal or SprayTrailMode.Timed or SprayTrailMode.Permanent)
                || TrailMode == SprayTrailMode.Timed && (!InteractionValues.Positive(TrailLifetime)
                    || !InteractionValues.Positive(TrailFadeDuration) || TrailFadeDuration > TrailLifetime))
                return false;
            warning = string.Empty;
            return true;
        }
        #endregion
        #endregion
    }
}

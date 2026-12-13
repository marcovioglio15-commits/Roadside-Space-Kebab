using System;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Sets how the released object falls, slides and bounces after Drop or Throw.</summary>
    [Serializable]
    public sealed class ReleaseSettings
    {
        #region Fields

        [Header("Body")]
        [Tooltip("Use this card's body settings after release. Turn off to keep the pre-grab settings.")]
        public bool OverrideBody = true;
        [Tooltip("Mass in kilograms after release. In Impulse mode, heavier bodies leave more slowly.")]
        [Range(0.01f, 100f)]
        public float Mass = 1f;
        [Tooltip("How quickly travel slows after release. Higher values slow it sooner.")]
        [Range(0f, 10f)]
        public float LinearDamping = 0.05f;
        [Tooltip("How quickly spin slows after release. Higher values stop it sooner.")]
        [Range(0f, 10f)]
        public float AngularDamping = 0.05f;
        [Tooltip("Let the body fall under scene gravity after release.")]
        public bool Gravity = true;
        [Tooltip("Choose the axes where Rigidbody motion or rotation stays locked after release.")]
        public RigidbodyConstraints Constraints;
        [Tooltip("How the released body checks contacts. Continuous Dynamic helps fast throws hit thin surfaces.")]
        public CollisionDetectionMode CollisionDetection = CollisionDetectionMode.ContinuousDynamic;
        [Tooltip("Maximum spin after release, in radians per second.")]
        [Range(0.1f, 50f)]
        public float MaxAngularSpeed = 20f;

        [Header("Surface")]
        [Tooltip("Use this card's friction and bounce on the object's solid colliders.")]
        public bool OverrideSurface = true;
        [Tooltip("Resistance before the object starts sliding. Use 0 to 1.")]
        [Range(0f, 1f)]
        public float StaticFriction = 0.5f;
        [Tooltip("Resistance while the object slides. Use 0 to 1.")]
        [Range(0f, 1f)]
        public float DynamicFriction = 0.4f;
        [Tooltip("Bounce against solid surfaces. Zero absorbs the bounce. One preserves it.")]
        [Range(0f, 1f)]
        public float Bounciness = 0.2f;
        [Tooltip("How Unity combines this friction with the other collider's material.")]
        public PhysicsMaterialCombine FrictionCombine = PhysicsMaterialCombine.Average;
        [Tooltip("How Unity combines the two materials' bounce. The higher-priority mode wins.")]
        public PhysicsMaterialCombine BounceCombine = PhysicsMaterialCombine.Maximum;

        #endregion

        #region Methods

        #region Validation

        /// <summary>Checks body and surface values when their override is enabled.</summary>
        /// <param name="warning">First body or surface settings that need correction.</param>
        /// <returns>True if the active settings can be applied.</returns>
        public bool TryValidate(out string warning)
        {
            warning = string.Empty;
            if (OverrideBody && (!InteractionValues.Positive(Mass) || !InteractionValues.Positive(MaxAngularSpeed)
                || !InteractionValues.Finite(LinearDamping) || LinearDamping < 0f
                || !InteractionValues.Finite(AngularDamping) || AngularDamping < 0f
                || CollisionDetection is < CollisionDetectionMode.Discrete or > CollisionDetectionMode.ContinuousSpeculative
                || (Constraints & ~RigidbodyConstraints.FreezeAll) != 0))
                warning = "Release needs positive mass/angular speed, non-negative finite damping and valid body modes.";
            else if (OverrideSurface && (!SurfaceValues.Unit(StaticFriction) || !SurfaceValues.Unit(DynamicFriction) || !SurfaceValues.Unit(Bounciness)
                || FrictionCombine is < PhysicsMaterialCombine.Average or > PhysicsMaterialCombine.Maximum
                || BounceCombine is < PhysicsMaterialCombine.Average or > PhysicsMaterialCombine.Maximum))
                warning = "Surface friction and bounce must be finite values from zero to one, with valid combine modes.";
            return warning.Length == 0;
        }

        #endregion

        #region Application

        /// <summary>Applies this card's Rigidbody settings after Grab releases the body.</summary>
        /// <param name="body">Rigidbody released by Drop or Throw.</param>
        internal void Apply(Rigidbody body)
        {
            if (!OverrideBody)
                return;
            body.mass = Mass;
            body.linearDamping = LinearDamping;
            body.angularDamping = AngularDamping;
            GravitySuspension.Set(body, Gravity);
            body.constraints = Constraints;
            body.collisionDetectionMode = CollisionDetection;
            body.maxAngularVelocity = MaxAngularSpeed;
        }

        /// <summary>Updates the release card's reusable friction and bounce material.</summary>
        /// <param name="material">Runtime material used by the solid colliders on release.</param>
        internal void Apply(PhysicsMaterial material)
        {
            material.staticFriction = StaticFriction;
            material.dynamicFriction = DynamicFriction;
            material.bounciness = Bounciness;
            material.frictionCombine = FrictionCombine;
            material.bounceCombine = BounceCombine;
        }

        #endregion

        #endregion
    }
}

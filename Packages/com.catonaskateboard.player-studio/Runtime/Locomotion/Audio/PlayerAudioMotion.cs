using CatOnASkateboard.AudioStudio;
using UnityEngine;

namespace CatOnASkateboard.PlayerStudio
{
    /// <summary>Uses existing controller contacts and camera cadence without extra per-frame physics queries.</summary>
    internal sealed class PlayerAudioMotion
    {
        #region State

        private PlayerAudioSettings settings;
        private Transform source;
        private float nextStep;
        private float nextImpact;
        private int groundLayer;
        private bool moving;
        private bool stepPlayed;

        #endregion

        #region Methods
        #region Playback

        /// <summary>Captures validated settings when the motor initializes.</summary>
        /// <param name="configuration">Audio settings from the locomotion preset.</param>
        /// <param name="player">Emitter and diagnostic owner.</param>
        internal void Bind(PlayerAudioSettings configuration, Transform player)
        {
            // Invalid audio leaves locomotion operational and reports its own warning.
            settings = null;
            source = player;
            ResetSteps();
            nextImpact = 0f;
            groundLayer = -1;
            if (configuration != null && configuration.TryValidate(out string warning))
                settings = configuration;
            else
                Debug.LogWarning("Review the Player Studio locomotion audio settings.", player);
        }

        /// <summary>Schedules footsteps and closes a short grounded walk that ended without one.</summary>
        /// <param name="velocity">Achieved controller velocity.</param>
        /// <param name="grounded">Whether the current move has support below.</param>
        /// <param name="headTilt">Whether camera step timing is currently active.</param>
        internal void Tick(Vector3 velocity, bool grounded, bool headTilt)
        {
            // Loss of support cancels the walk. It cannot produce a closing footstep.
            if (settings == null || !settings.Footsteps || !grounded)
            {
                ResetSteps();
                return;
            }
            // Finish the walk while it still owns the step, then clear it before the next idle frame.
            if (velocity.x * velocity.x + velocity.z * velocity.z <= settings.MinimumSpeed * settings.MinimumSpeed)
            {
                if (moving && !stepPlayed)
                    Step(closing: true);
                ResetSteps();
                return;
            }
            moving = true;
            if (!headTilt && Time.time >= nextStep)
            {
                Step();
                nextStep = Time.time + settings.Interval;
            }
        }

        /// <summary>Plays one step for the current walk using the latest ground surface.</summary>
        /// <param name="closing">Use the short-walk stop sound instead of the regular step.</param>
        internal void Step(bool closing = false)
        {
            // Resolve layers only at actual step boundaries, not on every frame.
            if (!moving || settings == null || !settings.Footsteps || Time.timeScale <= 0f)
                return;
            FootstepSurface surface = settings.DefaultSurface;
            foreach (FootstepLayers row in settings.Surfaces)
                if (groundLayer >= 0 && (row.Layers.value & 1 << groundLayer) != 0)
                {
                    surface = row.Surface;
                    break;
                }
            // A suppressed request still leaves this walk eligible for a closing footstep.
            stepPlayed |= StudioAudio.Play(closing ? "sfx_footstepstop" : "sfx_footstep", source, "Surface", surface.ToString()) is { IsPlaying: true };
        }

        /// <summary>Clears the current grounded walk without emitting audio.</summary>
        internal void ResetSteps()
        {
            // The interval clock starts fresh when the next walk begins.
            moving = stepPlayed = false;
            nextStep = 0f;
        }

        /// <summary>Records support and filters impact intensity along the actual contact normal.</summary>
        /// <param name="hit">Controller contact from the current Move.</param>
        /// <param name="velocity">Requested displacement divided by its duration, including gravity.</param>
        /// <param name="supported">Whether the preceding move was already grounded.</param>
        internal void Contact(ControllerColliderHit hit, Vector3 velocity, bool supported)
        {
            // Persistent ground adhesion is not a landing impact.
            if (hit.normal.y > 0.5f)
            {
                groundLayer = hit.collider.gameObject.layer;
                if (supported)
                    return;
            }
            if (settings == null || !settings.Collision.Enabled || Time.time < nextImpact)
                return;
            if (hit.rigidbody != null)
                velocity -= hit.rigidbody.GetPointVelocity(hit.point);
            float speed = -Vector3.Dot(velocity, hit.normal);
            if (speed < settings.Collision.MinimumSpeed)
                return;
            nextImpact = Time.time + settings.Collision.Cooldown;
            StudioAudio.Play("sfx_playercollision", source);
        }

        #endregion
        #endregion
    }
}

using CatOnASkateboard.AudioStudio;
using UnityEngine;

namespace CatOnASkateboard.PlayerStudio
{
    /// <summary>Plays footsteps and impacts using movement, controller hits, and camera timing.</summary>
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

        /// <summary>Loads the audio settings and resets timers when the motor starts.</summary>
        /// <param name="configuration">Audio settings from the locomotion preset.</param>
        /// <param name="player">Player transform where sounds play.</param>
        internal void Bind(PlayerAudioSettings configuration, Transform player)
        {
            settings = null;
            source = player;
            ResetSteps();
            nextImpact = 0f;
            groundLayer = -1;
            // Report invalid audio separately so the motor can still move.
            if (configuration != null && configuration.TryValidate(out string warning))
                settings = configuration;
            else
                Debug.LogWarning("Review the Player Studio locomotion audio settings.", player);
        }

        /// <summary>Tracks a grounded walk and plays steps when the camera does not set their timing.</summary>
        /// <param name="velocity">Measured controller velocity.</param>
        /// <param name="grounded">Whether the current move has support below.</param>
        /// <param name="headTilt">Whether camera step timing is currently active.</param>
        internal void Tick(Vector3 velocity, bool grounded, bool headTilt)
        {
            // Falling ends the walk without a stop step.
            if (settings == null || !settings.Footsteps || !grounded)
            {
                ResetSteps();
                return;
            }
            // A short grounded walk gets a stop step if it played no other step.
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

        /// <summary>Plays a footstep using the layer of the last ground hit.</summary>
        /// <param name="closing">Use the short-walk stop sound instead of the regular step.</param>
        internal void Step(bool closing = false)
        {
            if (!moving || settings == null || !settings.Footsteps || Time.timeScale <= 0f)
                return;
            FootstepSurface surface = settings.DefaultSurface;
            // Use the first layer override that matches.
            foreach (FootstepLayers row in settings.Surfaces)
                if (groundLayer >= 0 && (row.Layers.value & 1 << groundLayer) != 0)
                {
                    surface = row.Surface;
                    break;
                }
            // Count the step only when the audio backend starts it.
            stepPlayed |= StudioAudio.Play(closing ? "sfx_footstepstop" : "sfx_footstep", source, "Surface", surface.ToString()) is { IsPlaying: true };
        }

        /// <summary>Clears walk state and restarts timing for the next walk.</summary>
        internal void ResetSteps()
        {
            moving = stepPlayed = false;
            nextStep = 0f;
        }

        /// <summary>Records the footstep surface and plays impacts based on speed into the hit.</summary>
        /// <param name="hit">Controller contact from the current Move.</param>
        /// <param name="velocity">Requested speed for this move, including gravity.</param>
        /// <param name="supported">Whether the preceding move was already grounded.</param>
        internal void Contact(ControllerColliderHit hit, Vector3 velocity, bool supported)
        {
            // Remember ground layers, but skip a landing sound when already grounded.
            if (hit.normal.y > 0.5f)
            {
                groundLayer = hit.collider.gameObject.layer;
                if (supported)
                    return;
            }
            if (settings == null || !settings.Collision.Enabled || Time.time < nextImpact)
                return;
            // A moving body changes the relative speed at the hit point.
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

using UnityEngine;
using UnityEngine.SceneManagement;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Starts, pauses and destroys one visual effect created by an interaction.</summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("")]
    internal sealed class InteractionVfxInstance : MonoBehaviour
    {
        #region State

        private ObjectInteraction owner;
        private ContactModificationRun contact;
        private ObjectItem counterpart;
        private ParticleSystem[] particles;
        private Animator[] animators;
        private bool[] playing;
        private float[] speeds;
        private float expires;
        private bool automatic;
        private bool paused;
        private bool stopping;

        #endregion

        #region Methods

        #region Creation

        /// <summary>Spawns the effect at its selected target and starts its lifetime.</summary>
        /// <param name="owner">Exact interaction component requesting its independent effect.</param>
        /// <param name="settings">Validated prefab, placement and timing.</param>
        /// <param name="duration">Resolved manual or automatic lifetime.</param>
        internal static void Create(ObjectInteraction owner, InteractionVfxSettings settings, float duration)
        {
            ContactModificationRun contact = owner is ObjectContactModifier modifier ? modifier.SignalingRun : null;
            Transform target = settings.OnContactObject && contact != null && contact.Counterpart != null
                ? contact.Counterpart.transform : owner.transform;
            GameObject created = Instantiate(settings.Prefab, target.TransformPoint(settings.Position),
                target.rotation * Quaternion.Euler(settings.Rotation));
            SceneManager.MoveGameObjectToScene(created, target.gameObject.scene);
            created.transform.localScale = Vector3.Scale(created.transform.localScale, settings.Scale);
            if (settings.FollowObject)
                created.transform.SetParent(target, true);
            InteractionVfxInstance effect = created.AddComponent<InteractionVfxInstance>();
            effect.owner = owner;
            effect.contact = contact;
            effect.counterpart = contact != null ? contact.Counterpart : null;
            effect.automatic = settings.AutoTiming;
            effect.expires = Time.time + duration;
            // Find particles and animators once if automatic timing can pause them later.
            if (effect.automatic)
            {
                effect.particles = created.GetComponentsInChildren<ParticleSystem>(true);
                effect.animators = created.GetComponentsInChildren<Animator>(true);
                effect.playing = new bool[effect.particles.Length];
                effect.speeds = new float[effect.animators.Length];
            }
        }

        #endregion

        #region Lifetime

        /// <summary>Detaches the effect so it can finish after the source item is consumed.</summary>
        internal void ReleaseOwner()
        {
            // Keep the remaining lifetime and world pose when the owner goes away.
            if (paused)
                SetPaused(false);
            automatic = false;
            owner = null;
            contact = null;
            counterpart = null;
            transform.SetParent(null, true);
        }

        /// <summary>Expires the effect and tracks its owner while automatic timing is enabled.</summary>
        private void Update()
        {
            if (stopping)
                return;
            if (automatic)
            {
                if (owner == null || !owner.isActiveAndEnabled
                    || (contact != null ? !contact.KeepsEffect(counterpart) : !owner.VfxRunning))
                {
                    Stop();
                    return;
                }
                SetPaused(contact != null ? contact.IsPaused : owner.VfxPaused);
                // Move the deadline by the paused time so the effect can finish after resume.
                if (paused)
                {
                    expires += Time.deltaTime;
                    return;
                }
            }
            if (Time.time >= expires)
                Stop();
        }

        /// <summary>Pauses playback or restores the particle and animator state saved at pause.</summary>
        /// <param name="requested">Whether the source timed interaction is paused.</param>
        private void SetPaused(bool requested)
        {
            if (paused == requested)
                return;
            paused = requested;
            for (int index = 0; index < particles.Length; index++)
                if (particles[index] != null)
                {
                    if (paused)
                    {
                        playing[index] = particles[index].isPlaying;
                        particles[index].Pause(false);
                    }
                    else if (playing[index])
                        particles[index].Play(false);
                }
            for (int index = 0; index < animators.Length; index++)
                if (animators[index] != null)
                {
                    if (paused)
                    {
                        speeds[index] = animators[index].speed;
                        animators[index].speed = 0f;
                    }
                    else
                        animators[index].speed = speeds[index];
                }
        }

        /// <summary>Hides the effect now and schedules it for destruction.</summary>
        internal void Stop()
        {
            if (stopping)
                return;
            stopping = true;
            gameObject.SetActive(false);
            Destroy(gameObject);
        }

        /// <summary>Destroys the instance when its scene or following target disables it in Play.</summary>
        private void OnDisable()
        {
            if (!stopping && Application.isPlaying)
            {
                stopping = true;
                Destroy(gameObject);
            }
        }

        #endregion

        #endregion
    }
}

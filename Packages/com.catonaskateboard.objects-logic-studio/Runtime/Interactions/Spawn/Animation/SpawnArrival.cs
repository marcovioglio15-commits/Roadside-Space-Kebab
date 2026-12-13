using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Plays one object's arrival before handing its body and interactions back.</summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(-5000)]
    [AddComponentMenu("")]
    internal sealed class SpawnArrival : MonoBehaviour
    {
        #region State

        private SuspendedItemState state;
        private SpawnBatch batch;
        private SpawnAnimationSettings settings;
        private Vector3 endPosition;
        private Quaternion endRotation;
        private Vector3 endScale;
        private float started;
        private bool finished;

        #endregion

        #region Methods

        #region Initialization

        /// <summary>Prepares and shows an inactive spawn at the start of its arrival.</summary>
        /// <param name="created">Inactive prefab instance.</param>
        /// <param name="position">Final world position.</param>
        /// <param name="rotation">Final world orientation.</param>
        /// <param name="configuration">Starting pose, duration and progress curve.</param>
        /// <param name="completion">Batch that waits for this arrival.</param>
        internal static void Begin(GameObject created, Vector3 position, Quaternion rotation, SpawnAnimationSettings configuration, SpawnBatch completion)
        {
            // Suspend the original cards and colliders before the object becomes visible.
            SpawnArrival arrival = created.AddComponent<SpawnArrival>();
            arrival.state = new SuspendedItemState(created);
            arrival.settings = configuration;
            arrival.batch = completion;
            arrival.endPosition = position;
            arrival.endRotation = rotation;
            arrival.endScale = created.transform.localScale;
            arrival.started = Time.time;
            arrival.state.Suspend();
            arrival.Apply(0f);
            created.SetActive(true);
        }

        #endregion

        #region Animation

        /// <summary>Advances the arrival in game time and restores the item at the final pose.</summary>
        private void LateUpdate()
        {
            if (finished || Time.timeScale <= 0f)
                return;
            float progress = (Time.time - started) / settings.Duration;
            if (progress < 1f)
            {
                Apply(settings.Progress.Evaluate(progress));
                return;
            }
            // Set the final pose before restoring physics and completing the batch.
            Apply(1f);
            finished = true;
            state.Restore();
            batch.Finish(true);
            Destroy(this);
        }

        /// <summary>Moves and scales the object between its two poses.</summary>
        /// <param name="progress">Progress sampled from the arrival curve, which can overshoot.</param>
        private void Apply(float progress)
        {
            transform.SetPositionAndRotation(Vector3.LerpUnclamped(endPosition + endRotation * settings.Offset, endPosition, progress),
                Quaternion.SlerpUnclamped(endRotation * Quaternion.Euler(settings.Rotation), endRotation, progress));
            transform.localScale = Vector3.Scale(endScale, Vector3.LerpUnclamped(settings.Scale, Vector3.one, progress));
        }

        /// <summary>Tells the batch if the object was destroyed before the arrival finished.</summary>
        private void OnDestroy()
        {
            if (!finished)
            {
                finished = true;
                batch?.Finish(false);
            }
        }

        #endregion

        #endregion
    }
}

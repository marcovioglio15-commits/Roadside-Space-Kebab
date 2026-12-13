using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Matches the visitor's Walk animation speed to its movement.</summary>
    internal sealed class SpawnFlowWalkPlayback
    {
        #region State

        private readonly Animator target;
        private readonly Transform root;
        private readonly float referenceScale;
        private readonly float referenceSpeed;
        private readonly int parameter;
        private readonly string parameterName;
        private bool initialized;
        private bool available;
        private float original;
        private float applied;

        #endregion

        #region Methods
        #region Lifecycle

        /// <summary>Saves the Walk speed parameter and reference scale for this visit.</summary>
        /// <param name="target">Animator on the spawned visitor.</param>
        /// <param name="root">Spawned root used to read its current scale.</param>
        /// <param name="prefab">Prefab root that supplies the original scale.</param>
        /// <param name="settings">Walk state, multiplier and reference speed.</param>
        internal SpawnFlowWalkPlayback(Animator target, Transform root, Transform prefab, SpawnFlowAnimatorSettings settings)
        {
            this.target = target;
            this.root = root;
            referenceScale = prefab.lossyScale.y;
            referenceSpeed = settings.WalkReferenceSpeed;
            parameterName = settings.Walk.SpeedParameter;
            parameter = Animator.StringToHash(parameterName);
        }

        /// <summary>Restores the Animator's starting multiplier when the visit ends.</summary>
        internal void Restore()
        {
            if (available && target != null)
                target.SetFloat(parameter, original);
        }

        #endregion
        #region Walk Speed

        /// <summary>Adjusts Walk for the visitor's travel speed and current size.</summary>
        /// <param name="speed">Path travel in metres per game second, excluding instant moves.</param>
        internal void Apply(float speed)
        {
            // Wait until Unity has enabled the Animator before reading its values.
            if (target == null || !target.isActiveAndEnabled)
                return;
            Initialize();
            if (!available)
                return;
            float rate = original * speed * referenceScale / (referenceSpeed * root.lossyScale.y);
            if (!float.IsFinite(rate) || Mathf.Approximately(rate, applied))
                return;
            target.SetFloat(parameter, rate);
            applied = rate;
        }

        /// <summary>Checks the selected float parameter and saves its value before changing it.</summary>
        private void Initialize()
        {
            // Check once so a missing parameter does not warn on every movement update.
            if (initialized)
                return;
            initialized = true;
            foreach (AnimatorControllerParameter candidate in target.parameters)
                if (candidate.nameHash == parameter && candidate.type == AnimatorControllerParameterType.Float)
                {
                    available = true;
                    original = applied = target.GetFloat(parameter);
                    return;
                }
            Debug.LogWarning("Day Flow Walk needs its configured float Speed Multiplier: " + parameterName, target);
        }

        #endregion
        #endregion
    }
}

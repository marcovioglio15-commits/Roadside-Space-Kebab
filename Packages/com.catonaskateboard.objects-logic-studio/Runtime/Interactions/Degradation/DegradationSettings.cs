using System;
using CatOnASkateboard.StudioIdentity;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Chooses whether time or impacts advance degradation.</summary>
    public enum DegradationMode { Time, Impacts }
    /// <summary>Chooses when grabbing or carrying affects degradation.</summary>
    public enum DegradationCarryPolicy { FromSpawn, AfterFirstGrab, OnlyWhileCarried }

    /// <summary>Chooses the sound when impact damage breaks the object.</summary>
    public enum DegradationBreakSound { Glass, Ceramic }

    /// <summary>Sets the trigger and changes for one degradation stage.</summary>
    [Serializable]
    public sealed class DegradationStep
    {
        #region Fields

        [Header("Step")]
        [Tooltip("Name shown for this step in the editor.")]
        public string Name = "Stage";
        [Tooltip("Scaled seconds needed to reach this step from the previous one.")]
        [Range(0.1f, 300f)]
        public float Duration = 10f;
        [Tooltip("Number of counted impacts needed to reach this step.")]
        [Range(1, 32)]
        public int Impacts = 1;
        [Tooltip("Mesh, material, and visibility changes applied when this step starts.")]
        public ItemAppearanceSettings Appearance = new ItemAppearanceSettings();
        [Tooltip("Apply a flag change when this step starts.")]
        public bool ChangeFlag;
        [Tooltip("Flag used by this step. Clear uses no flag.")]
        public ObjectFlag Flag;
        [Tooltip("Change to make to the item's flags when the step starts.")]
        public ObjectFlagOperation Operation;

        #endregion
    }

    /// <summary>Sets one fragment's prefab and local pose for the final break.</summary>
    [Serializable]
    public sealed class DegradationFragment
    {
        #region Fields

        [Header("Fragment")]
        [Tooltip("Active prefab to spawn when degradation destroys the object.")]
        public GameObject Prefab;
        [Tooltip("Fragment position relative to the object's final pivot.")]
        public Vector3 Position;
        [Tooltip("Fragment rotation relative to the object's final orientation.")]
        public Vector3 Rotation;

        #endregion
    }

    /// <summary>Sets how the object degrades and what happens after its last step.</summary>
    [Serializable]
    public sealed class DegradationSettings
    {
        #region Fields

        [Header("Progress")]
        [Tooltip("Advance by elapsed time or by strong enough impacts.")]
        public DegradationMode Mode;
        [Tooltip("Start at spawn, after the first Grab, or only while held. The last two options require Grab.")]
        public DegradationCarryPolicy Carry;
        [Tooltip("Let simulated weapon hits count in After First Grab before the object is picked up.")]
        public bool AllowSimulatedImpactBeforeGrab;
        [Tooltip("Impulse needed to count a hit, in newton-seconds. Simulated hits can count once per full multiple.")]
        [Range(0.01f, 100f)]
        public float MinimumImpulse = 1f;
        [Tooltip("Minimum scaled seconds between counted hits.")]
        [Range(0f, 5f)]
        public float ImpactInterval = 0.1f;
        [Tooltip("Steps in the order they happen.")]
        public DegradationStep[] Steps = Array.Empty<DegradationStep>();
        [Header("Collision Audio")]
        [Tooltip("Dish clash settings for contacts before the final step.")]
        public DegradationCollisionAudioSettings CollisionAudio = new DegradationCollisionAudioSettings();
        [Header("Final Stage")]
        [Tooltip("Destroy the object after the last step completes.")]
        public bool DestroyAtEnd;
        [Tooltip("Play a break sound when the last impact destroys the object.")]
        public bool BreakSound = true;
        [Tooltip("Glass or ceramic sound played on the final break.")]
        public DegradationBreakSound BreakMaterial;
        [Tooltip("Optional pieces to spawn when the object breaks.")]
        public DegradationFragment[] Fragments = Array.Empty<DegradationFragment>();

        #endregion
        #region Methods
        #region Validation

        /// <summary>Checks the active trigger, each step, and any final break settings.</summary>
        /// <param name="warning">Explains the first problem in the sequence.</param>
        /// <returns>True when all requested steps and outputs can be used.</returns>
        public bool TryValidate(out string warning)
        {
            warning = "Choose supported degradation and carry modes, with at least one step.";
            if (Mode is not (DegradationMode.Time or DegradationMode.Impacts)
                || Carry is not (DegradationCarryPolicy.FromSpawn or DegradationCarryPolicy.AfterFirstGrab or DegradationCarryPolicy.OnlyWhileCarried)
                || Steps == null || Steps.Length == 0)
                return false;
            warning = "Impact degradation needs a positive finite impulse and a non-negative finite interval.";
            if (Mode == DegradationMode.Impacts && (!InteractionValues.Positive(MinimumImpulse) || !float.IsFinite(ImpactInterval) || ImpactInterval < 0f))
                return false;
            warning = "Configure degradation collision audio.";
            if (CollisionAudio == null || !CollisionAudio.TryValidate(out warning))
                return false;
            // Each step needs the active trigger plus valid appearance and flag settings.
            foreach (DegradationStep step in Steps)
            {
                warning = "Each degradation step needs valid appearance, a positive duration or impact count, and a valid enabled flag change.";
                if (step == null || step.Appearance == null || (Mode == DegradationMode.Time ? !InteractionValues.Positive(step.Duration) : step.Impacts <= 0)
                    || step.ChangeFlag && (!ObjectFlagRules.IsValidOperation(step.Operation) || step.Operation != ObjectFlagOperation.Clear && step.Flag == null))
                    return false;
                if (!step.Appearance.TryValidate(out warning))
                    return false;
            }
            if (DestroyAtEnd)
            {
                // Only a destructive last step needs break audio and fragment checks.
                warning = "Choose a glass or ceramic break cue for final impact destruction.";
                if (Mode == DegradationMode.Impacts && BreakSound && BreakMaterial is not (DegradationBreakSound.Glass or DegradationBreakSound.Ceramic))
                    return false;
                warning = "Choose active fragment prefab roots with finite local poses.";
                if (Fragments == null)
                    return false;
                foreach (DegradationFragment fragment in Fragments)
                    if (fragment == null || !SpawnManagementSettings.Prefab(fragment.Prefab) || !fragment.Prefab.activeSelf
                        || !InteractionValues.Finite(fragment.Position) || !InteractionValues.Finite(fragment.Rotation))
                        return false;
            }
            warning = string.Empty;
            return true;
        }

        #endregion
        #endregion
    }
}

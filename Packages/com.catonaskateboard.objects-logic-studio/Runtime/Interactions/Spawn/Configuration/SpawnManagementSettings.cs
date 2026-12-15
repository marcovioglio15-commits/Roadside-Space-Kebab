using System;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Chooses spawning from interaction completions or running the day and visitor schedule.</summary>
    public enum SpawnManagementMode { CompletionRules, DayFlow }

    /// <summary>Sets the Day Flow plan or the rules for spawning from completed interactions.</summary>
    [Serializable]
    public sealed class SpawnManagementSettings
    {
        #region Fields

        [Header("Flow")]
        [Tooltip("Completion Rules listens to other objects. Day Flow handles visitors, days and scene changes.")]
        public SpawnManagementMode Mode;
        [Tooltip("Day and visitor plan. Put the manager on its own scene root.")]
        public SpawnFlowPlan Flow;

        [Header("Completion Conditions")]
        [Tooltip("Prefab to watch. Each instance has its own completion counts.")]
        public GameObject SourcePrefab;
        [Tooltip("Cards or dialogue steps that count when they complete on a source instance.")]
        public SpawnCondition[] Conditions = Array.Empty<SpawnCondition>();
        [Tooltip("Require all conditions on one source instance. Turn off to accept any one condition.")]
        public bool RequireAll = true;
        [Tooltip("Let one source instance trigger again. Clear its counts after each cycle.")]
        public bool Repeat;
        [Tooltip("Cycles allowed per source instance. A cycle still counts if its chance roll fails.")]
        public int CyclesPerInstance = 1;
        [Header("Spawn Selection")]
        [Tooltip("Prefab assets this rule can spawn.")]
        public SpawnChoice[] Choices = Array.Empty<SpawnChoice>();
        [Tooltip("Pick by weight, equal chance or list order.")]
        public SpawnSelection Selection;
        [Tooltip("Number of objects to spawn when a cycle passes its chance roll.")]
        public int Draws = 1;
        [Tooltip("Pick each entry at most once in the same batch.")]
        public bool WithoutReplacement;
        [Tooltip("Chance that a completed cycle spawns its batch. Zero never spawns. One always spawns.")]
        [Range(0f, 1f)]
        public float Chance = 1f;
        [Tooltip("Start the random generator from the same seed in each Play session.")]
        public bool FixedSeed;
        [Tooltip("Starting value for repeatable random draws.")]
        public int Seed = 1;
        [Tooltip("Optional arrival animation. Spawned objects can interact after they reach their final pose.")]
        public SpawnAnimationSettings Animation = new SpawnAnimationSettings();
        [Header("Placement And Timing")]
        [Tooltip("Shortest wait in game seconds after the conditions pass.")]
        [Range(0f, 60f)]
        public float MinimumDelay;
        [Tooltip("Longest wait in game seconds. Match Minimum Delay for a fixed wait.")]
        [Range(0f, 60f)]
        public float MaximumDelay;
        [Tooltip("Spawn point relative to the rule's transform.")]
        public Vector3 Position;
        [Tooltip("Spawn angles in degrees relative to the rule's transform.")]
        public Vector3 Rotation;
        [Tooltip("Radius in metres for random placement around the spawn point. Zero always uses the same point.")]
        [Range(0f, 50f)]
        public float Radius;
        [Tooltip("Add a random turn around the spawned object's up axis.")]
        public bool RandomYaw;
        [Tooltip("Limit how many spawned objects can exist at once.")]
        public bool LimitAlive;
        [Tooltip("Maximum spawned objects still in the scene. The rule waits for enough room for a full batch.")]
        public int MaximumAlive = 10;

        #endregion

        #region Methods

        #region Validation

        /// <summary>Checks the Day Flow plan or the completion conditions and spawn options.</summary>
        /// <param name="warning">First missing reference or invalid setting.</param>
        /// <returns>True if the selected mode has the settings it needs.</returns>
        public bool TryValidate(out string warning)
        {
            warning = string.Empty;
            if (Mode == SpawnManagementMode.DayFlow)
            {
                warning = "Assign a Day Flow Plan.";
                return Flow != null && Flow.TryValidate(out warning);
            }
            if (Mode != SpawnManagementMode.CompletionRules)
            {
                warning = "Choose a supported Spawn Management mode.";
                return false;
            }
            if (!Prefab(SourcePrefab) || Conditions == null || Conditions.Length == 0)
                warning = "Choose a source prefab and add at least one existing interaction condition.";
            else if (Repeat && CyclesPerInstance <= 0 || Draws <= 0 || Selection is not (SpawnSelection.WeightedRandom or SpawnSelection.UniformRandom or SpawnSelection.Sequence))
                warning = "Use positive whole numbers for cycles and draws, and a supported selection mode.";
            else if (!InteractionValues.Finite(Chance) || Chance < 0f || Chance > 1f
                || !InteractionValues.Finite(MinimumDelay) || MinimumDelay < 0f
                || !InteractionValues.Finite(MaximumDelay) || MaximumDelay < MinimumDelay)
                warning = "Use chance from 0 to 1 and finite delays of 0 or more. Maximum Delay must be at least Minimum Delay.";
            else if (!InteractionValues.Finite(Position) || !InteractionValues.Finite(Rotation)
                || !InteractionValues.Finite(Radius) || Radius < 0f || LimitAlive && MaximumAlive < Draws)
                warning = "Check the spawn pose and radius. Maximum Alive must fit a full batch.";
            else if (Choices == null || Choices.Length == 0)
                warning = "Add at least one output prefab.";
            if (warning.Length > 0)
                return false;

            warning = "Configure the spawn animation settings.";
            if (Animation == null || !Animation.TryValidate(out warning))
                return false;

            // Count each source card once. Another spawn rule cannot serve as a condition.
            for (int index = 0; index < Conditions.Length; index++)
            {
                SpawnCondition condition = Conditions[index];
                if (condition == null || condition.Source == null || !condition.Source.transform.IsChildOf(SourcePrefab.transform)
                    || condition.Count <= 0 || condition.Source is ObjectSpawnManager)
                {
                    warning = "Choose a source card other than Spawn Management and set Count to at least 1.";
                    return false;
                }
                warning = "Configure the dialogue step choice for each source condition.";
                if (condition.Step == null || !condition.Step.TryValidate(condition.Source, out warning))
                    return false;
                for (int previous = 0; previous < index; previous++)
                    if (Conditions[previous].Source == condition.Source)
                    {
                        warning = "Select each source interaction only once.";
                        return false;
                    }
            }
            // In Weighted Random, zero weights cannot take up a draw slot.
            int eligible = 0;
            foreach (SpawnChoice choice in Choices)
            {
                if (choice == null || !Prefab(choice.Prefab) || !choice.Prefab.activeSelf
                    || !InteractionValues.Finite(choice.Weight) || choice.Weight < 0f)
                {
                    warning = "Each output needs an active prefab root and a finite weight of 0 or more.";
                    return false;
                }
                if (Selection != SpawnSelection.WeightedRandom || choice.Weight > 0f)
                    eligible++;
            }
            if (eligible == 0 || WithoutReplacement && Draws > eligible)
                warning = "Provide enough eligible choices for the requested draw without replacement.";
            return warning.Length == 0;
        }

        /// <summary>Checks that a spawn reference points to the root of a prefab asset.</summary>
        /// <param name="prefab">Output or source prefab reference.</param>
        /// <returns>True if the object is an asset root outside any scene.</returns>
        internal static bool Prefab(GameObject prefab)
        {
            return prefab != null && !prefab.scene.IsValid() && prefab.transform.parent == null;
        }

        #endregion

        #endregion
    }
}

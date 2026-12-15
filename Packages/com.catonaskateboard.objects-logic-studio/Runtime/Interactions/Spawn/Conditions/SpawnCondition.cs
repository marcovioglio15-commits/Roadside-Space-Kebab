using System;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Counts completions from one card on each instance of the source prefab.</summary>
    [Serializable]
    public sealed class SpawnCondition
    {
        #region Fields

        [Tooltip("Source prefab card whose completions count toward the spawn.")]
        public ObjectInteraction Source;
        [Tooltip("Number of completions needed from one source instance.")]
        public int Count = 1;
        [Tooltip("Prefab card ID saved when this rule is applied.")]
        [HideInInspector]
        public string SourceId = string.Empty;
        [Tooltip("Optional dialogue step to count. Leave empty to count the whole dialogue.")]
        public DialogueStepReference Step = new DialogueStepReference();

        #endregion
    }

    /// <summary>Stores an output prefab and its weight in a random draw.</summary>
    [Serializable]
    public sealed class SpawnChoice
    {
        #region Fields

        [Tooltip("Prefab to spawn when this entry is picked.")]
        public GameObject Prefab;
        [Tooltip("Higher weights make this prefab more likely in Weighted Random. Zero skips it.")]
        [Range(0f, 10f)]
        public float Weight = 1f;

        #endregion
    }

    /// <summary>Chooses weighted chance, equal chance or list order when spawning.</summary>
    public enum SpawnSelection { WeightedRandom, UniformRandom, Sequence }
}

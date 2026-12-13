using System;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Sets a custom reveal delay for one slot on the order board.</summary>
    [Serializable]
    public sealed class OrderSlotRevealDelay
    {
        #region Fields

        [Header("Slot Reveal")]
        [Tooltip("Use this slot's delay. Turn off to use the board's delay.")]
        public bool Override;
        [Tooltip("Game seconds after the previous slot appears. The first slot appears at once.")]
        [Range(0f, 10f)]
        public float Delay;

        #endregion
    }
}

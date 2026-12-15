using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Keeps the collider list used by cards the observer targets in the scene.</summary>
    [RequireComponent(typeof(ObjectItem))]
    public abstract class ObjectTargetedInteraction : ObjectSingleInteraction
    {
        #region Properties

        /// <summary>Reach and aim checks for the card's button action.</summary>
        public abstract TransferTargetSettings Target { get; }
        /// <summary>Colliders captured at activation or Play Mode entry.</summary>
        internal Collider[] Colliders { get; private set; }

        #endregion

        #region Methods

        #region Lifecycle

        /// <summary>Finds colliders before the observer can consider the card for input.</summary>
        protected override void OnEnable()
        {
            if (InteractionRuntimeState.IsStaging)
                return;
            // Stored children can be present in the hierarchy. Targeting filters out their disabled shapes.
            Colliders = GetComponentsInChildren<Collider>(true);
            base.OnEnable();
        }

        /// <summary>Refreshes collider lists when Play Mode starts with the scene still loaded.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void RefreshSession()
        {
            // OnEnable may not run again after collider edits when scene reload is off.
            foreach (ObjectTargetedInteraction interaction in FindObjectsByType<ObjectTargetedInteraction>())
                interaction.Colliders = interaction.GetComponentsInChildren<Collider>(true);
        }

        #endregion

        #endregion
    }
}

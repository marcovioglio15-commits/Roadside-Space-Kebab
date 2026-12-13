using System.Collections.Generic;
using CatOnASkateboard.PlayerStudio;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Connects the scene's existing HUD panels to the Hover Observer.</summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Canvas))]
    [AddComponentMenu("Objects Logic Studio/Scene HUD")]
    public sealed class ObjectSceneHud : MonoBehaviour
    {
        #region Serialized Fields

        [Header("Gameplay Panels")]
        [Tooltip("Label reused for all hover targets, including spawned items.")]
        [SerializeField]
        private HoverLabel hover;
        [Tooltip("Panel that shows dialogue text and choices.")]
        [SerializeField]
        private DialogueHud dialogue;
        [Tooltip("Panel that shows the icon and charge ring during assembly.")]
        [SerializeField]
        private AssemblyChargeHud assembly;
        [Tooltip("Cursor shown at the center of the gameplay view.")]
        [SerializeField]
        private PlayerCenteredCursor cursor;

        [Tooltip("Optional panel that shows the order timer.")]
        [SerializeField]
        private OrderTimerHud orderTimer;

        #endregion

        #region State

        private static readonly List<ObjectSceneHud> registered = new List<ObjectSceneHud>();
        private HoverObserver owner;
        private Transform player;

        #endregion

        #region Properties

        /// <summary>Label used by all hover targets in this scene.</summary>
        public HoverLabel Hover => hover;
        /// <summary>Panel used for dialogue in this scene.</summary>
        public DialogueHud Dialogue => dialogue;
        /// <summary>Panel that shows progress while the player charges assembly.</summary>
        public AssemblyChargeHud Assembly => assembly;

        #endregion

        #region Methods

        #region Registration

        /// <summary>Adds this HUD to the lookup when it or its scene becomes active.</summary>
        private void OnEnable()
        {
            if (!registered.Contains(this))
                registered.Add(this);
        }

        /// <summary>Releases the panels and removes this HUD from the scene lookup.</summary>
        private void OnDisable()
        {
            Unbind(owner);
            registered.Remove(this);
        }

        /// <summary>Restores the HUD lookup even when Play leaves the scene loaded.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Rebuild()
        {
            registered.Clear();
            // Clear previous ownership before adding the HUDs already in the scene.
            foreach (ObjectSceneHud hud in FindObjectsByType<ObjectSceneHud>())
            {
                hud.Unbind(hud.owner);
                registered.Add(hud);
            }
        }

        /// <summary>Finds the single active HUD in the observer's scene.</summary>
        /// <param name="scene">Gameplay scene containing the observer.</param>
        /// <returns>The HUD, or null when there are zero or multiple matches.</returns>
        internal static ObjectSceneHud Find(Scene scene)
        {
            ObjectSceneHud result = null;
            // Another loaded scene may have its own HUD.
            foreach (ObjectSceneHud hud in registered)
                if (hud != null && hud.isActiveAndEnabled && hud.gameObject.scene == scene)
                {
                    if (result != null)
                        return null;
                    result = hud;
                }
            return result;
        }

        #endregion

        #region Ownership

        /// <summary>Checks that all panels and the cursor use this HUD's Canvas.</summary>
        /// <returns>True when the required panels and cursor are valid and no nested Canvas is present.</returns>
        public bool IsValid()
        {
            Canvas canvas = GetComponent<Canvas>();
            return hover != null && dialogue != null && assembly != null && cursor != null
                && hover.Canvas == canvas && dialogue.Canvas == canvas && assembly.Canvas == canvas
                && hover.IsValid() && dialogue.IsValid() && assembly.IsValid()
                && (orderTimer == null || orderTimer.Canvas == canvas && orderTimer.IsValid())
                && cursor.transform.IsChildOf(transform) && cursor.canvasRenderer != null
                && GetComponentsInChildren<Canvas>(true).Length == 1;
        }

        /// <summary>Connects the panels to an observer and updates the cursor if the player changes.</summary>
        /// <param name="observer">Observer requesting control of this HUD.</param>
        /// <returns>True when this observer can use the HUD.</returns>
        internal bool Bind(HoverObserver observer)
        {
            // Check the hierarchy when the observer first claims the HUD.
            if (observer == null || owner != null && owner != observer || owner != observer && !IsValid())
                return false;
            owner = observer;
            hover.Bind(observer);
            dialogue.Bind(observer);
            assembly.Bind(observer);
            if (orderTimer != null)
                orderTimer.Bind(observer);
            // A respawn can change the camera rig while the HUD stays in place.
            if (player != observer.Player)
            {
                player = observer.Player;
                cursor.Bind(player != null ? player.GetComponentInChildren<PlayerCameraRig>(true) : null);
            }
            return true;
        }

        /// <summary>Clears the current observer and leaves the panels ready for reuse.</summary>
        /// <param name="observer">Observer releasing this HUD.</param>
        internal void Unbind(HoverObserver observer)
        {
            if (owner != observer)
                return;
            // Scene unload can remove the panels before the HUD.
            if (hover != null)
                hover.Unbind(observer);
            if (dialogue != null)
                dialogue.Unbind(observer);
            if (assembly != null)
                assembly.Unbind(observer);
            if (orderTimer != null)
                orderTimer.Unbind(observer);
            if (cursor != null)
                cursor.Bind(null);
            owner = null;
            player = null;
        }

        #endregion

        #endregion
    }
}

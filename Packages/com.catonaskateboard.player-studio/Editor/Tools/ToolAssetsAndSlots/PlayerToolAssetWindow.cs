using CatOnASkateboard.StudioColors.Editor;
using UnityEditor;
using UnityEditor.Callbacks;
using UnityEngine;

namespace CatOnASkateboard.PlayerStudio.Editor
{
    /// <summary>Uses the shared tool Inspectors to edit saved assets through drafts.</summary>
    internal abstract class PlayerToolAssetWindow : StudioWindow
    {
        #region Fields

        [Header("Hierarchy Context")]
        [Tooltip("Hierarchy used to browse animation targets and draw the muzzle preview.")]
        [SerializeField]
        private Transform hierarchy;
        [Tooltip("Shows switch animations for a player who can switch tools.")]
        [SerializeField]
        private bool switching = true;

        [Tooltip("Shows the settings used when a held object acts as a weapon.")]
        [SerializeField]
        private bool additional;

        private UnityEditor.Editor inspector;

        #endregion

        #region Properties

        /// <summary>Whether switch settings apply in this window.</summary>
        protected bool Switching => switching;

        /// <summary>Whether the window is editing an additional weapon.</summary>
        protected bool Additional => additional;

        #endregion

        #region Methods

        #region Lifecycle

        /// <summary>Finds or opens a separate draft window for the chosen asset.</summary>
        /// <typeparam name="T">Tool or animation window type.</typeparam>
        /// <param name="source">Saved preset to edit.</param>
        /// <param name="root">Hierarchy to browse from the Inspector.</param>
        /// <param name="allowSwitching">Whether switch settings apply.</param>
        /// <param name="title">Window caption.</param>
        /// <param name="carried">Whether to show additional weapon settings.</param>
        protected static void ShowAsset<T>(ScriptableObject source, Transform root, bool allowSwitching, string title, bool carried = false)
            where T : PlayerToolAssetWindow
        {
            if (source == null || !EditorUtility.IsPersistent(source))
                return;
            // Keep one window per preset so reopening it keeps its draft.
            T window = null;
            foreach (T candidate in Resources.FindObjectsOfTypeAll<T>())
                if (candidate.Source == source)
                {
                    window = candidate;
                    break;
                }
            if (window == null)
            {
                window = CreateInstance<T>();
                window.SelectPreset(source);
            }
            if (root != null)
                window.hierarchy = root;
            window.switching = allowSwitching;
            window.additional = carried;
            window.BindInspector();
            window.titleContent = new GUIContent(title, source.name);
            window.Show();
            window.Focus();
            window.Repaint();
        }

        /// <summary>Opens the tool or animation draft when the asset is double-clicked in Project.</summary>
        /// <param name="entityId">Asset selected by Unity.</param>
        /// <returns>True when a tool or animation asset handled the open request.</returns>
        [OnOpenAsset]
        private static bool OpenAsset(EntityId entityId)
        {
            switch (EditorUtility.EntityIdToObject(entityId))
            {
                case PlayerTool tool:
                    PlayerToolWindow.Open(tool, null, true, false);
                    return true;
                case PlayerToolAnimationPreset animation:
                    PlayerToolAnimationWindow.Open(animation, null);
                    return true;
                default:
                    return false;
            }
        }

        /// <summary>Releases the cached Inspector when the window closes or reloads.</summary>
        protected override void OnDisable()
        {
            ReleaseInspector();
            base.OnDisable();
        }

        /// <summary>Clears the cached Inspector. The session owns the draft.</summary>
        private void ReleaseInspector()
        {
            if (inspector != null)
                DestroyImmediate(inspector);
            inspector = null;
        }

        #endregion

        #region Drawing

        /// <summary>Draws the asset Inspector with the current draft as its target.</summary>
        /// <param name="data">Temporary serialized preset being edited.</param>
        protected override void DrawTab(SerializedObject data)
        {
            // Reuse the Inspector for the same draft so its open sections stay in place.
            if (inspector == null || inspector.target != data.targetObject)
            {
                ReleaseInspector();
                inspector = UnityEditor.Editor.CreateEditor(data.targetObject);
                BindInspector();
            }
            inspector.OnInspectorGUI();
        }

        /// <summary>Passes the current hierarchy and tool mode to the cached Inspector.</summary>
        private void BindInspector()
        {
            switch (inspector)
            {
                case PlayerToolEditor tool:
                    tool.Bind(hierarchy, switching, additional);
                    break;
                case PlayerToolAnimationPresetEditor animation:
                    animation.Bind(hierarchy);
                    break;
            }
        }

        #endregion

        #endregion
    }
}

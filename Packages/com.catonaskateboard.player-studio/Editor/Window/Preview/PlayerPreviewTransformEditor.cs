using System;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.PlayerStudio.Editor
{
    /// <summary>Shows the Transform draft controls and opens them when you pick the player in the preview.</summary>
    [Serializable]
    internal sealed class PlayerPreviewTransformEditor
    {
        #region Serialized Fields

        [Header("Preview Editing")]
        [Tooltip("Shows the local Transform fields above the preview.")]
        [SerializeField]
        private bool expanded;

        [Tooltip("Player Transform fields and saved handle options.")]
        [SerializeField]
        private PlayerTransformDraftView playerView = new PlayerTransformDraftView();

        #endregion

        #region Properties

        /// <summary>Whether the Transform panel is open.</summary>
        public bool Expanded => expanded;

        #endregion

        #region Methods

        #region Panel

        /// <summary>Opens or closes the Transform panel from the preview toolbar.</summary>
        public void Toggle()
        {
            expanded = !expanded;
        }
        /// <summary>Shows the local Transform fields when the panel is open and a player is loaded.</summary>
        /// <param name="root">Player Transform draft.</param>
        /// <param name="owner">Window to record for Undo.</param>
        /// <returns>True when a field changes the draft.</returns>
        public bool Draw(PlayerTransformEditSession root, UnityEngine.Object owner)
        {
            return expanded && root.Source != null && playerView.Draw(root, owner);
        }

        #endregion

        #region Handles and Picking

        /// <summary>Shows scene handles for the Transform draft in Edit Mode.</summary>
        /// <param name="root">Player Transform draft.</param>
        /// <param name="owner">Window to record for Undo.</param>
        /// <returns>True when a handle changed the pose.</returns>
        public bool DrawHandles(PlayerTransformEditSession root, UnityEngine.Object owner)
        {
            // Camera navigation keeps priority over manipulation.
            return expanded && !Tools.viewToolActive && !EditorApplication.isPlayingOrWillChangePlaymode
                && playerView.DrawHandles(root, owner);
        }

        /// <summary>Opens the Transform panel when a free click hits the selected player or its Body bounds.</summary>
        /// <param name="host">Player currently open in Player Studio.</param>
        /// <param name="root">Transform draft used to position the capsule bounds.</param>
        /// <returns>True when the click opens the panel.</returns>
        public bool Pick(PlayerHost host, PlayerTransformEditSession root)
        {
            // Let navigation and active scene handles take the click first.
            int control = GUIUtility.GetControlID(FocusType.Passive);
            if (host == null || Tools.viewToolActive || Event.current.alt || EditorApplication.isPlayingOrWillChangePlaymode)
                return false;
            if (Event.current.type == EventType.Layout)
                HandleUtility.AddDefaultControl(control);
            if (Event.current.type != EventType.MouseDown || Event.current.button != 0
                || GUIUtility.hotControl != 0 || HandleUtility.nearestControl != control)
                return false;
            GameObject picked = HandleUtility.PickGameObject(Event.current.mousePosition, false);
            bool pickedPlayer = picked != null && picked.GetComponentInParent<PlayerHost>() == host;
            if (!pickedPlayer)
            {
                // Use the capsule's bounds when the click hits no renderer.
                if (picked != null || !root.TryValidateNumbers(out _) || !host.TryGetBodySettings(out PlayerBodySettings body, out _))
                    return false;
                Ray worldRay = HandleUtility.GUIPointToWorldRay(Event.current.mousePosition);
                Matrix4x4 inverse = root.WorldMatrix.inverse;
                if (!new Bounds(body.Center, new Vector3(body.Radius * 2f, body.Height, body.Radius * 2f))
                    .IntersectRay(new Ray(inverse.MultiplyPoint3x4(worldRay.origin), inverse.MultiplyVector(worldRay.direction))))
                    return false;
            }
            expanded = true;
            Event.current.Use();
            return true;
        }

        #endregion

        #endregion
    }
}

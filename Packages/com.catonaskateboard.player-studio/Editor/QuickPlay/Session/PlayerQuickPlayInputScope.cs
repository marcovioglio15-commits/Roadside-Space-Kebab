using UnityEngine;
using UnityEngine.InputSystem;

namespace CatOnASkateboard.PlayerStudio.Editor
{
    /// <summary>Shares temporary Input System settings across Quick Play views.</summary>
    internal static class PlayerQuickPlayInputScope
    {
        #region State

        private static InputSettings original;
        private static InputSettings temporary;
        private static int users;

        #endregion

        #region Methods

        #region Ownership

        /// <summary>Routes input to Play Mode while a Quick Play view needs it.</summary>
        internal static void Acquire()
        {
            // The first view saves the original settings. Later views share its copy.
            if (users++ > 0)
                return;
            original = InputSystem.settings;
            temporary = UnityEngine.Object.Instantiate(original);
            temporary.hideFlags = HideFlags.HideAndDontSave;
            temporary.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            temporary.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            // Keep the Input System from destroying its default settings object during the swap.
            HideFlags flags = original.hideFlags;
            if (flags == HideFlags.HideAndDontSave)
                original.hideFlags = flags & ~HideFlags.DontSaveInEditor;
            try
            {
                InputSystem.settings = temporary;
            }
            finally
            {
                if (original != null)
                    original.hideFlags = flags;
            }
        }

        /// <summary>Restores the previous input routing when the last view releases it.</summary>
        internal static void Release()
        {
            // Restore the original only if our temporary settings are still active.
            if (users == 0 || --users > 0)
                return;
            if (InputSystem.settings == temporary && original != null)
                InputSystem.settings = original;
            if (temporary != null)
                UnityEngine.Object.DestroyImmediate(temporary);
            temporary = original = null;
        }

        #endregion

        #endregion
    }
}

using CatOnASkateboard.StudioIdentity.Editor;
using CatOnASkateboard.StudioColors.Editor;
using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Keeps delayed field and flag choices on the workspace card that opened the menu.</summary>
    [InitializeOnLoad]
    internal static class ObjectFlagWorkspaceBridge
    {
        #region Methods

        #region Persistence

        /// <summary>Connects field menus and flag popups to workspace saving and selection checks.</summary>
        static ObjectFlagWorkspaceBridge()
        {
            StudioFieldMenu.Changed += Persist;
            StudioFieldMenu.CollectGuards += CaptureGuard;
            ObjectFlagSelector.CollectSelectionGuards += CaptureGuard;
        }

        /// <summary>Saves the editor draft after a popup writes its choice.</summary>
        /// <param name="owner">Object modified by the popup.</param>
        private static void Persist(UnityEngine.Object owner)
        {
            if (owner is ObjectWorkspace workspace)
                workspace.Persist();
        }

        /// <summary>Saves a check that a delayed choice still belongs to the same selection.</summary>
        /// <param name="owner">Workspace or native asset being edited.</param>
        /// <param name="path">Serialized field awaiting a flag choice.</param>
        /// <param name="guards">Checks the popup runs before writing its choice.</param>
        private static void CaptureGuard(UnityEngine.Object owner, string path, List<Func<bool>> guards)
        {
            // A workspace can still exist after the user picks a different card.
            if (owner is not ObjectWorkspace workspace)
                return;
            string context = Context(workspace, path);
            guards.Add(() => Context(workspace, path) == context);
        }

        /// <summary>Builds a key for the observer or the selected prefab card.</summary>
        /// <param name="workspace">Draft that opened the popup.</param>
        /// <param name="path">Field whose owner determines the context.</param>
        /// <returns>Selection key that changes when the popup's target changes.</returns>
        private static string Context(ObjectWorkspace workspace, string path)
        {
            // Observer fields depend on scene bindings instead of a prefab address.
            if (path.StartsWith("Observer.", StringComparison.Ordinal))
                return workspace.Observer.ObserverId + "|" + workspace.Observer.CameraId + "|" + workspace.Observer.PlayerId;
            return JsonUtility.ToJson(workspace.Target) + "|" + workspace.Category + "|" + workspace.Single.ComponentId
                + "|" + workspace.Extended.Kind + "|" + workspace.Extended.ComponentId;
        }

        #endregion

        #endregion
    }
}

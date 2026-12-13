using CatOnASkateboard.StudioColors.Editor;
using CatOnASkateboard.StudioIdentity;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Opens the flag editor for the selected prefab object.</summary>
    internal static class ObjectIdentityControls
    {
        #region Methods

        #region Drawing

        /// <summary>Opens Object Flags and adds Object Identity first when needed.</summary>
        /// <param name="target">Selected branch inside the open prefab workspace.</param>
        /// <param name="pending">True when pending edits prevent adding a component.</param>
        internal static void Draw(GameObject target, bool pending)
        {
            ObjectIdentity identity = target.GetComponent<ObjectIdentity>();
            using (new EditorGUI.DisabledScope(pending && identity == null))
                if (StudioButton.Draw(new GUIContent(identity != null ? "Edit Object Flags" : "Add Object Identity",
                    "Open this object's flags for editing.")))
                {
                    if (identity == null)
                    {
                        identity = Undo.AddComponent<ObjectIdentity>(target);
                        ObjectAuthoringSave.Save(target);
                    }
                    ObjectIdentityWindow.Open(identity);
                }
        }

        #endregion

        #endregion
    }
}

using CatOnASkateboard.StudioColors.Editor;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Opens Mass Edit Property from a setting's context menu.</summary>
    internal sealed class ObjectMassEditWindow : EditorWindow
    {
        #region State

        private ObjectMassEditView view;

        #endregion
        #region Methods
        #region Lifetime

        /// <summary>Lists matching prefab fields and starts with the value from the clicked field.</summary>
        /// <param name="target">Field path, component type and starting value.</param>
        /// <param name="tooltip">Tooltip from the clicked field.</param>
        internal static void Open(ObjectFieldTarget target, string tooltip)
        {
            ObjectMassEditWindow window = CreateInstance<ObjectMassEditWindow>();
            window.view = new ObjectMassEditView(target, tooltip);
            window.titleContent = new GUIContent("Mass Edit Property");
            window.minSize = new Vector2(560f, 340f);
            window.Show();
        }

        /// <summary>Listens for asset edits, Undo and Redo that can make the scan stale.</summary>
        private void OnEnable()
        {
            EditorApplication.projectChanged += Invalidate;
            StudioSourceChanges.Changed += Invalidate;
            Undo.undoRedoPerformed += Invalidate;
        }

        /// <summary>Unhooks editor callbacks and releases the value buffer.</summary>
        private void OnDisable()
        {
            EditorApplication.projectChanged -= Invalidate;
            StudioSourceChanges.Changed -= Invalidate;
            Undo.undoRedoPerformed -= Invalidate;
            view?.Dispose();
        }

        /// <summary>Marks open results for refresh after an asset change.</summary>
        private void Invalidate()
        {
            view?.Invalidate();
            Repaint();
        }

        #endregion
        #region Drawing

        /// <summary>Draws the batch view or closes the window if its field is gone.</summary>
        private void OnGUI()
        {
            if (view == null)
            {
                Close();
                return;
            }
            using EditorGUI.DisabledScope locked = new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode);
            view.Draw(ObjectWorkspace.instance);
        }

        #endregion
        #endregion
    }
}

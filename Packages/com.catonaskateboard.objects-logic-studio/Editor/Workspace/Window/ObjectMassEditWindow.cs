using CatOnASkateboard.StudioColors.Editor;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Hosts a property batch opened from an exact context-menu field.</summary>
    internal sealed class ObjectMassEditWindow : EditorWindow
    {
        #region State

        private ObjectMassEditView view;

        #endregion
        #region Methods
        #region Lifetime

        /// <summary>Opens matching prefabs with the clicked draft value ready to edit.</summary>
        /// <param name="target">Resolved property and original captured value.</param>
        /// <param name="tooltip">Explanation carried from the source field.</param>
        internal static void Open(ObjectFieldTarget target, string tooltip)
        {
            ObjectMassEditWindow window = CreateInstance<ObjectMassEditWindow>();
            window.view = new ObjectMassEditView(target, tooltip);
            window.titleContent = new GUIContent("Mass Edit Property");
            window.minSize = new Vector2(560f, 340f);
            window.Show();
        }

        /// <summary>Invalidates results when an external write or native history changes the source files.</summary>
        private void OnEnable()
        {
            EditorApplication.projectChanged += Invalidate;
            StudioSourceChanges.Changed += Invalidate;
            Undo.undoRedoPerformed += Invalidate;
        }

        /// <summary>Unhooks editor notifications and releases the unapplied serialized value.</summary>
        private void OnDisable()
        {
            EditorApplication.projectChanged -= Invalidate;
            StudioSourceChanges.Changed -= Invalidate;
            Undo.undoRedoPerformed -= Invalidate;
            view?.Dispose();
        }

        /// <summary>Shows when the matching prefabs need a fresh scan.</summary>
        private void Invalidate()
        {
            view?.Invalidate();
            Repaint();
        }

        #endregion
        #region Drawing

        /// <summary>Draws the captured property without changing the current prefab selection.</summary>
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

using StudioGUI = CatOnASkateboard.StudioColors.Editor.StudioFieldGUI;
using CatOnASkateboard.StudioColors.Editor;
using CatOnASkateboard.StudioIdentity;
using CatOnASkateboard.StudioIdentity.Editor;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Edits the selected object's flags in a separate window.</summary>
    internal sealed class ObjectIdentityWindow : EditorWindow
    {
        #region Serialized Fields

        [Header("Object")]
        [Tooltip("Object Identity whose flags this window edits.")]
        [SerializeField]
        private ObjectIdentity identity;
        private Vector2 scroll;

        #endregion

        #region Methods

        #region Window

        /// <summary>Listens for changes made in the searchable flag popup.</summary>
        private void OnEnable()
        {
            ObjectFlagSelector.SelectionChanged += SaveSelection;
        }

        /// <summary>Releases the popup subscription when this editor closes.</summary>
        private void OnDisable()
        {
            ObjectFlagSelector.SelectionChanged -= SaveSelection;
        }

        /// <summary>Saves flag changes made by the popup to this window's object.</summary>
        /// <param name="owner">Serialized target changed by a flag popup.</param>
        private void SaveSelection(Object owner)
        {
            if (identity == null || owner != identity)
                return;
            ObjectAuthoringSave.Save(identity.gameObject);
            Repaint();
        }

        /// <summary>Opens the flag editor for the given object identity.</summary>
        /// <param name="target">Identity on the selected prefab branch or scene object.</param>
        internal static void Open(ObjectIdentity target)
        {
            ObjectIdentityWindow window = GetWindow<ObjectIdentityWindow>(true, "Object Flags", true);
            window.identity = target;
            window.minSize = new Vector2(390f, 125f);
            window.Show();
            window.Focus();
        }

        /// <summary>Shows the object, saves changed flags and reports invalid selections.</summary>
        private void OnGUI()
        {
            using EditorGUILayout.ScrollViewScope view = new EditorGUILayout.ScrollViewScope(scroll);
            scroll = view.scrollPosition;
            if (identity == null)
            {
                EditorGUILayout.LabelField("Select an object in Objects Logic Studio.");
                return;
            }
            using (new EditorGUI.DisabledScope(true))
                StudioGUI.ObjectField(new GUIContent("Object", "Object whose flags are open here."), identity.gameObject, typeof(GameObject), true);
            using SerializedObject data = new SerializedObject(identity);
            data.Update();
            ObjectFlagSelector.Draw(data.FindProperty("flags"));
            if (data.ApplyModifiedProperties())
                ObjectAuthoringSave.Save(identity.gameObject);
            if (!ObjectFlagRules.TryValidate(identity.AuthoredFlags, true, out string warning))
                EditorGUILayout.LabelField(warning, EditorStyles.wordWrappedMiniLabel);
        }

        #endregion

        #endregion
    }
}

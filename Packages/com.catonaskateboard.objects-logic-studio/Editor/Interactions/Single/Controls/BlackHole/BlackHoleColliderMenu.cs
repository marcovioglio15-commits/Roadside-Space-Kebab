using CatOnASkateboard.StudioColors.Editor;
using System;
using CatOnASkateboard.PlayerStudio;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Lets the editor select one destination collider when a branch has several.</summary>
    internal static class BlackHoleColliderMenu
    {
        #region Methods
        #region Selection

        /// <summary>Shows the saved destination and opens the list of colliders.</summary>
        /// <param name="settings">Black Hole draft settings.</param>
        /// <param name="source">Ejector that owns the colliders.</param>
        internal static void Draw(SerializedProperty settings, GameObject source)
        {
            // Read only the saved collider until the user opens the menu.
            Collider current = source != null ? ((BlackHoleSettings)settings.boxedValue).Resolve(source.transform) : null;
            using StudioFieldLayout field = new StudioFieldLayout(new GUIContent("Destination Collider", "Choose where the pull ends. The number matches the collider's order in the Inspector."));
            Rect rect = field.GetRect(EditorGUIUtility.singleLineHeight);
            rect = field.ValueRect(rect);
            using EditorGUI.DisabledScope disabled = new EditorGUI.DisabledScope(source == null);
            if (GUI.Button(rect, new GUIContent(current != null ? Label(source.transform, current) : "Select Collider"), EditorStyles.popup))
                Show(settings, source, current);
        }

        /// <summary>Lists solid and trigger colliders separately in the picker.</summary>
        /// <param name="settings">Draft that stores the path and collider index.</param>
        /// <param name="source">Ejector at the root of the search.</param>
        /// <param name="current">Saved collider to mark as selected, if it exists.</param>
        private static void Show(SerializedProperty settings, GameObject source, Collider current)
        {
            GenericMenu menu = new GenericMenu();
            UnityEngine.Object owner = settings.serializedObject.targetObject;
            string property = settings.propertyPath;
            // Disable branches whose names do not lead back to the same collider.
            foreach (Collider collider in source.GetComponentsInChildren<Collider>(true))
            {
                string path = AnimationUtility.CalculateTransformPath(collider.transform, source.transform);
                GUIContent label = new GUIContent(Label(source.transform, collider));
                if (PlayerHierarchy.Resolve(source.transform, path) != collider.transform)
                    menu.AddDisabledItem(new GUIContent(label.text + " (ambiguous path)"));
                else
                    menu.AddItem(label, collider == current, () => Assign(owner, property, source, collider));
            }
            if (menu.GetItemCount() == 0)
                menu.AddDisabledItem(new GUIContent("No colliders in this hierarchy"));
            menu.ShowAsContext();
        }

        /// <summary>Saves the selected collider to the current draft with Undo support.</summary>
        /// <param name="owner">Object that holds the draft.</param>
        /// <param name="property">Serialized path to the Black Hole settings.</param>
        /// <param name="source">Ejector used as the root of the collider path.</param>
        /// <param name="selected">Collider selected from the menu.</param>
        internal static void Assign(UnityEngine.Object owner, string property, GameObject source, Collider selected)
        {
            // The window or collider can go away while the menu is open.
            if (owner == null || source == null || selected == null || !selected.transform.IsChildOf(source.transform))
                return;
            using SerializedObject data = new SerializedObject(owner);
            SerializedProperty settings = data.FindProperty(property);
            if (settings == null)
                return;
            settings.FindPropertyRelative("ColliderPath").stringValue = AnimationUtility.CalculateTransformPath(selected.transform, source.transform);
            settings.FindPropertyRelative("ColliderIndex").intValue = Array.IndexOf(selected.GetComponents<Collider>(), selected);
            data.ApplyModifiedProperties();
            if (owner is ObjectWorkspace workspace)
                workspace.Persist();
        }

        /// <summary>Formats the picker label for one collider.</summary>
        /// <param name="root">Ejector root.</param>
        /// <param name="collider">Collider to show in the picker.</param>
        /// <returns>Path, Inspector order, collider shape and trigger state.</returns>
        private static string Label(Transform root, Collider collider)
        {
            string path = AnimationUtility.CalculateTransformPath(collider.transform, root);
            string shape = collider switch
            {
                BoxCollider => "Box", SphereCollider => "Sphere", CapsuleCollider => "Capsule",
                MeshCollider => "Mesh", TerrainCollider => "Terrain", _ => "Collider"
            };
            return (path.Length == 0 ? "Root" : path) + " / #" + (Array.IndexOf(collider.GetComponents<Collider>(), collider) + 1)
                + " " + shape + (collider.isTrigger ? " (Trigger)" : " (Solid)") + (!collider.enabled ? " [Disabled]" : string.Empty);
        }

        #endregion
        #endregion
    }
}

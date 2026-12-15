using System;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.StudioColors.Editor
{
    /// <summary>Copies and pastes all fields covered by a section header.</summary>
    public static class StudioFieldGroup
    {
        #region State

        private static StudioPropertyValue[] clipboard;
        private static string[] names;
        /// <summary>Lets tools add their own actions to the menu for the selected fields.</summary>
        public static event Action<GenericMenu, SerializedProperty[]> Populate;

        #endregion
        #region Methods
        #region Menu

        /// <summary>Opens the section menu and saves the values needed after drawing ends.</summary>
        /// <param name="rect">Section or interaction header.</param>
        /// <param name="properties">Fields covered by the header.</param>
        /// <param name="key">Persistent section color key.</param>
        public static void Context(Rect rect, SerializedProperty[] properties, string key)
        {
            if (Event.current.type != EventType.ContextClick || !rect.Contains(Event.current.mousePosition))
                return;
            GenericMenu menu = new GenericMenu();
            if (properties.Length > 0 && Array.TrueForAll(properties, property => property != null))
            {
                // Keep copies and paths because menu callbacks run after this draw pass.
                StudioPropertyValue[] values = Array.ConvertAll(properties, property => new StudioPropertyValue(property));
                string[] fields = Array.ConvertAll(properties, property => property.name);
                string[] paths = Array.ConvertAll(properties, property => property.propertyPath);
                UnityEngine.Object owner = properties[0].serializedObject.targetObject;
                Func<bool>[] guards = Array.ConvertAll(paths, path => StudioFieldMenu.Guard(owner, path));
                bool handled = StudioFieldMenu.TryClipboard(menu, properties);
                if (!handled)
                    menu.AddItem(new GUIContent("Copy"), false, () => { clipboard = values; names = fields; });
                if (!handled && GUI.enabled && !EditorApplication.isPlayingOrWillChangePlaymode && Accepts(properties))
                {
                    StudioPropertyValue[] pasted = clipboard;
                    menu.AddItem(new GUIContent("Paste"), false, () => Paste(owner, paths, pasted, guards));
                }
                else if (!handled)
                    menu.AddDisabledItem(new GUIContent("Paste"));
                int count = menu.GetItemCount();
                Populate?.Invoke(menu, properties);
                if (menu.GetItemCount() == count)
                    StudioFieldMenu.Unavailable(menu);
            }
            else
            {
                menu.AddDisabledItem(new GUIContent("Copy"));
                menu.AddDisabledItem(new GUIContent("Paste"));
                StudioFieldMenu.Unavailable(menu);
            }
            StudioFieldColors.Menu(menu, key);
            menu.ShowAsContext();
            Event.current.Use();
        }

        /// <summary>Checks every copied field before enabling a group paste.</summary>
        /// <param name="properties">Proposed destination selection.</param>
        /// <returns>True when field names and serialized types match in order.</returns>
        private static bool Accepts(SerializedProperty[] properties)
        {
            if (clipboard == null || clipboard.Length != properties.Length)
                return false;
            for (int index = 0; index < properties.Length; index++)
                if (names[index] != properties[index].name || !clipboard[index].Accepts(properties[index]))
                    return false;
            return true;
        }

        /// <summary>Checks and pastes the whole group, then tells the window that its fields changed.</summary>
        /// <param name="owner">Original destination draft or asset.</param>
        /// <param name="paths">Paths of the destination fields.</param>
        /// <param name="values">Values saved by Copy.</param>
        /// <param name="guards">Checks that each destination still belongs to the open editing session.</param>
        private static void Paste(UnityEngine.Object owner, string[] paths, StudioPropertyValue[] values, Func<bool>[] guards)
        {
            // Check every destination before applying any copied field.
            if (owner == null || EditorApplication.isPlayingOrWillChangePlaymode || Array.Exists(guards, guard => !guard()))
                return;
            using SerializedObject data = new SerializedObject(owner);
            for (int index = 0; index < paths.Length; index++)
                if (!values[index].Accepts(data.FindProperty(paths[index])))
                    return;
            StudioFieldMenu.RecordChange(owner);
            for (int index = 0; index < paths.Length; index++)
                values[index].Apply(data.FindProperty(paths[index]));
            data.ApplyModifiedProperties();
            StudioFieldMenu.Notify(owner);
        }

        #endregion
        #endregion
    }
}

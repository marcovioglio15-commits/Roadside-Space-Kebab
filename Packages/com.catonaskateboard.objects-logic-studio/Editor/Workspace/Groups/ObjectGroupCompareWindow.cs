using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Shows what a group preset or a prefab import would change.</summary>
    internal sealed class ObjectGroupCompareWindow : EditorWindow
    {
        #region Fields

        [Header("Comparison")]
        [Tooltip("Before and after values for the settings that differ.")]
        [SerializeField]
        private string[] differences = Array.Empty<string>();
        [Tooltip("Scroll position in the comparison.")]
        [SerializeField]
        private Vector2 scroll;

        #endregion

        #region Methods

        #region Comparison

        /// <summary>Compares a group preset with the open group draft.</summary>
        /// <param name="document">Draft containing the open group.</param>
        /// <param name="group">Settings group being compared.</param>
        /// <param name="preset">Saved group preset.</param>
        internal static void Open(ObjectWorkspace document, ObjectGroupInfo group, ObjectGroupPreset preset)
        {
            ObjectGroupCompareWindow window = CreateInstance<ObjectGroupCompareWindow>();
            window.titleContent = new GUIContent(group.Title + " · Compare");
            List<string> rows = new List<string>();
            ObjectPresetValue[] local = ObjectGroupPresetStore.Capture(document, group);
            if (preset.Group.Key != group.Key || preset.Values.Length != preset.Group.Paths.Length)
                rows.Add("This preset belongs to a different group.");
            else
                for (int index = 0; index < local.Length; index++)
                {
                    int saved = Array.IndexOf(preset.Group.Paths, group.Paths[index]);
                    if (saved >= 0)
                        Compare(ObjectWorkspace.Copy(preset.Values[saved]), local[index], string.Empty, rows);
                }
            window.differences = rows.Count == 0 ? new[] { "This group matches the preset." } : rows.ToArray();
            window.minSize = new Vector2(360f, 200f);
            window.Show();
        }

        /// <summary>Compares a prefab component with the import preview.</summary>
        /// <param name="current">Existing component, or null for an addition.</param>
        /// <param name="proposed">Validated component from the import preview.</param>
        internal static void Open(Component current, Component proposed)
        {
            ObjectGroupCompareWindow window = CreateInstance<ObjectGroupCompareWindow>();
            window.titleContent = new GUIContent("Configuration changes");
            List<string> rows = new List<string>();
            if (current == null)
                rows.Add("Add " + ObjectInteractionCatalog.Name(proposed as ObjectInteraction));
            else
            {
                ObjectComponentPreset before = ObjectPresetCapture.Component(current, current.transform.root);
                ObjectComponentPreset after = ObjectPresetCapture.Component(proposed, proposed.transform.root);
                foreach (ObjectPresetValue field in after.Fields)
                {
                    ObjectPresetValue original = Array.Find(before.Fields, candidate => candidate.Name == field.Name);
                    if (original != null)
                        Compare(original, field, string.Empty, rows);
                }
            }
            window.differences = rows.Count == 0 ? new[] { "This interaction already matches." } : rows.ToArray();
            window.minSize = new Vector2(420f, 240f);
            window.Show();
        }

        /// <summary>Finds changed values inside a settings block for the comparison list.</summary>
        /// <param name="preset">Value in the preset or prefab.</param>
        /// <param name="local">Value in the draft or import preview.</param>
        /// <param name="parent">Label of the containing settings block.</param>
        /// <param name="rows">List that receives changed values.</param>
        private static void Compare(ObjectPresetValue preset, ObjectPresetValue local, string parent, List<string> rows)
        {
            // Compare local links by their place in the hierarchy. Preview copies have different file IDs.
            if (preset.Link is { Local: true } && local.Link is { Local: true })
            {
                preset.Link.SourceGuid = local.Link.SourceGuid = string.Empty;
                preset.Link.FileId = local.Link.FileId = 0;
            }
            if (JsonUtility.ToJson(preset) == JsonUtility.ToJson(local))
                return;
            string label = parent + ObjectNames.NicifyVariableName(local.Name);
            if (preset.Children.Count == local.Children.Count && local.Children.Count > 0)
            {
                for (int index = 0; index < local.Children.Count; index++)
                    Compare(preset.Children[index], local.Children[index], label + " / ", rows);
                return;
            }
            rows.Add(label + "\nBefore: " + Value(preset) + "    After: " + Value(local));
        }

        /// <summary>Formats a setting for the comparison list.</summary>
        /// <param name="value">Field value to display.</param>
        /// <returns>Display text for the value or a short change label.</returns>
        private static string Value(ObjectPresetValue value)
        {
            if (value.Array)
                return value.Children.Count + " items";
            return value.Kind switch
            {
                SerializedPropertyType.Boolean => value.Integer != 0 ? "On" : "Off",
                SerializedPropertyType.String => value.Text,
                SerializedPropertyType.Float => value.Number.ToString("0.###"),
                SerializedPropertyType.Integer or SerializedPropertyType.Enum or SerializedPropertyType.LayerMask => value.Integer.ToString(),
                SerializedPropertyType.ObjectReference => value.Link?.Asset != null ? value.Link.Asset.name
                    : value.Link is { Local: true } ? value.Link.Path.Length > 0 ? value.Link.Path : "Object root" : "None",
                SerializedPropertyType.Color => value.Color.ToString(),
                SerializedPropertyType.Vector2 or SerializedPropertyType.Vector3 or SerializedPropertyType.Vector4 => value.Vector.ToString(),
                _ => "Changed"
            };
        }

        #endregion

        #region Drawing

        /// <summary>Draws the saved comparison rows.</summary>
        private void OnGUI()
        {
            scroll = EditorGUILayout.BeginScrollView(scroll);
            foreach (string row in differences)
                EditorGUILayout.LabelField(row, EditorStyles.wordWrappedLabel);
            EditorGUILayout.EndScrollView();
        }

        #endregion

        #endregion
    }
}

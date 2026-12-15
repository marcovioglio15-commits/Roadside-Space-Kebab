using System;
using CatOnASkateboard.StudioColors.Editor;
using CatOnASkateboard.StudioIdentity;
using CatOnASkateboard.StudioIdentity.Editor;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Shows contact magnet settings and opens the 3D layout preview.</summary>
    internal static class ContactMagnetControls
    {
        #region Methods
        #region Drawing

        /// <summary>Shows the motion and layout fields for enabled contact magnets.</summary>
        /// <param name="settings">Serialized docking configuration.</param>
        /// <param name="workspace">Workspace with the modifier draft and preview object.</param>
        internal static void Draw(SerializedProperty settings, ObjectWorkspace workspace)
        {
            if (!workspace.Sections.Draw("Lock Item With Magnets", "Hold matching contact items at compatible magnets.", settings))
                return;
            using StudioIndentScope indent = new StudioIndentScope();
            HoverControls.Field(settings, "Enabled");
            if (!settings.FindPropertyRelative("Enabled").boolValue)
                return;
            HoverControls.Field(settings, "Instant");
            if (!settings.FindPropertyRelative("Instant").boolValue)
                HoverControls.Field(settings, "Duration");
            if (StudioButton.Draw(new GUIContent("Magnet Layout", "Position and rotate the magnets in 3D.")))
            {
                settings.serializedObject.ApplyModifiedProperties();
                AssemblyPreviewWindow.OpenContact(workspace);
                GUIUtility.ExitGUI();
            }
            // Edit the slots in the current draft or open them in the layout preview.
            HoverControls.Field(settings, "WhenOccupied");
            DrawBackground(settings.FindPropertyRelative("PreviewPrefab"), workspace.Target.Resolve());
            SerializedProperty magnets = settings.FindPropertyRelative("Magnets");
            for (int index = 0; index < magnets.arraySize; index++)
            {
                SerializedProperty magnet = magnets.GetArrayElementAtIndex(index);
                using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
                {
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        magnet.isExpanded = StudioArrayGUI.Foldout(magnet, new GUIContent($"{index + 1}. {magnet.FindPropertyRelative("Name").stringValue}", "Set this magnet's pose, priority and flags."));
                        if (GUILayout.Button(new GUIContent("−", "Remove this magnet."), GUILayout.Width(28f)))
                        {
                            magnets.DeleteArrayElementAtIndex(index);
                            break;
                        }
                    }
                    if (magnet.isExpanded)
                        DrawMagnet(magnet);
                }
            }
            if (!StudioButton.Draw(new GUIContent("+ Add Magnet", "Add a slot for a matching contact item.")))
                return;
            magnets.arraySize++;
            SerializedProperty added = magnets.GetArrayElementAtIndex(magnets.arraySize - 1);
            added.boxedValue = new ContactMagnet { Name = "Magnet " + magnets.arraySize };
            added.isExpanded = true;
        }

        /// <summary>Picks a background model for the magnet layout.</summary>
        /// <param name="property">Optional background prefab override.</param>
        /// <param name="owner">Interaction object to show when no prefab is assigned.</param>
        internal static void DrawBackground(SerializedProperty property, GameObject owner)
        {
            // Show the owner by default and save an override only when the field changes.
            EditorGUI.BeginChangeCheck();
            UnityEngine.Object selected = StudioFieldGUI.ObjectField(StudioFieldMenu.Value(property, new GUIContent("Preview Object", property.tooltip)),
                property.objectReferenceValue != null ? property.objectReferenceValue : owner, typeof(GameObject), false);
            if (EditorGUI.EndChangeCheck())
                property.objectReferenceValue = selected;
        }

        /// <summary>Shows the magnet pose, flag filter and optional preview model.</summary>
        /// <param name="magnet">Magnet in the contact settings or layout draft.</param>
        internal static void DrawMagnet(SerializedProperty magnet)
        {
            // The contact and preview models store the filter toggle under different field names.
            HoverControls.Field(magnet, "Name");
            SerializedProperty any = magnet.FindPropertyRelative("AnyItem") ?? magnet.FindPropertyRelative("AnyIngredient");
            any.boolValue = !StudioFieldGUI.Toggle(StudioFieldMenu.Value(any, new GUIContent("Filter By Flags", "Require one of the selected flags for this magnet.")), !any.boolValue);
            HoverControls.Field(magnet, "Priority");
            if (!any.boolValue)
                ObjectFlagSelector.Draw(magnet.FindPropertyRelative("Flags"));
            InventoryFillMagnetControls.Pose(magnet, false);
            SerializedProperty prefab = magnet.FindPropertyRelative("PreviewPrefab");
            prefab.objectReferenceValue = StudioFieldGUI.ObjectField(StudioFieldMenu.Value(prefab, new GUIContent("Preview Prefab", prefab.tooltip)),
                prefab.objectReferenceValue, typeof(GameObject), false);
        }

        #endregion
        #region Projection

        /// <summary>Copies contact magnet poses into the format used by the shared preview.</summary>
        /// <param name="settings">Contact docking configuration.</param>
        /// <returns>Magnet copies used to draw the layout.</returns>
        internal static AssemblyProductSettings Preview(ContactMagnetSettings settings)
        {
            return new AssemblyProductSettings
            {
                Magnets = Array.ConvertAll(settings.Magnets, magnet => new AssemblyMagnet
                {
                    Name = magnet.Name, AnyIngredient = magnet.AnyItem,
                    Flags = magnet.Flags == null ? null : (ObjectFlag[])magnet.Flags.Clone(),
                    Position = magnet.Position, Rotation = magnet.Rotation, PreviewPrefab = magnet.PreviewPrefab
                })
            };
        }

        #endregion
        #endregion
    }
}

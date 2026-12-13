using System.Collections.Generic;
using CatOnASkateboard.AudioStudio;
using CatOnASkateboard.StudioColors.Editor;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Draws the ambience and radio settings and shows their listening range in the Scene view.</summary>
    internal static class AmbientControls
    {
        #region Methods
        #region Drawing

        /// <summary>Shows the event picker or station controls for the selected mode.</summary>
        /// <param name="settings">Emitter draft.</param>
        /// <param name="sections">Saved foldout state.</param>
        internal static void Draw(SerializedProperty settings, ObjectStudioSections sections)
        {
            using StudioIndentScope indent = new StudioIndentScope();
            if (sections.Draw("Audio mode", "Choose automatic ambience or player-controlled radio.", settings, "Mode", "Radius"))
            {
                using StudioIndentScope sectionContent1 = new StudioIndentScope();
                HoverControls.Field(settings, "Mode", "Audio Mode");
                HoverControls.Field(settings, "Radius");
            }
            if (settings.FindPropertyRelative("Mode").enumValueIndex == (int)AmbientMode.Radio)
            {
                Radio(settings.FindPropertyRelative("Radio"), sections);
                return;
            }
            SerializedProperty selected = settings.FindPropertyRelative("Event");
            if (!sections.Draw("Ambient sound", "Choose an event from the Audio Studio catalog.", settings, "Event"))
                return;
            using StudioIndentScope sectionContent2 = new StudioIndentScope();
            using StudioFieldLayout field = new StudioFieldLayout(new GUIContent("Event", selected.tooltip));
            Rect rect = field.ValueRect(field.GetRect(EditorGUIUtility.singleLineHeight));
            if (GUI.Button(rect, selected.stringValue, EditorStyles.popup))
                Menu(selected, rect);
        }

        /// <summary>Draws station order, input targeting and radio sound settings.</summary>
        /// <param name="settings">Radio settings within the emitter draft.</param>
        /// <param name="sections">Saved foldout state.</param>
        private static void Radio(SerializedProperty settings, ObjectStudioSections sections)
        {
            TransferInteractionControls.Target(settings.FindPropertyRelative("Target"), sections);
            if (!sections.Draw("Radio channels", "Set the station order and choose which one starts in Play Mode.", settings, "SeparateBackgroundMusic", "SpatialBlend", "ChannelSound", "Parameter", "Channels", "InitialChannel"))
                return;
            using StudioIndentScope sectionContent3 = new StudioIndentScope();
            HoverControls.Field(settings, "SeparateBackgroundMusic");
            HoverControls.Field(settings, "SpatialBlend");
            HoverControls.Field(settings, "ChannelSound");
            HoverControls.Field(settings, "Parameter");
            SerializedProperty channels = settings.FindPropertyRelative("Channels");
            SerializedProperty initial = settings.FindPropertyRelative("InitialChannel");
            initial.intValue = StudioFieldGUI.IntField(StudioFieldMenu.Value(initial, new GUIContent("Initial Channel", initial.tooltip)),
                initial.intValue, 0, Mathf.Max(0, channels.arraySize - 1));
            // Stop drawing old list entries after a channel is moved or removed.
            for (int index = 0; index < channels.arraySize; index++)
            {
                SerializedProperty channel = channels.GetArrayElementAtIndex(index);
                if (StudioArrayGUI.Header(channels, index, new GUIContent(channel.FindPropertyRelative("Name").stringValue, channels.tooltip)))
                    break;
                if (!channel.isExpanded)
                    continue;
                using StudioIndentScope indent = new StudioIndentScope();
                HoverControls.Field(channel, "Name");
                HoverControls.Field(channel, "Value");
            }
            StudioArrayGUI.Add(channels, "Add Radio Channel", () => new RadioChannel());
        }

        /// <summary>Lists ambient event keys from the saved audio presets when the picker opens.</summary>
        /// <param name="property">Field that stores the selected event key.</param>
        /// <param name="rect">Popup anchor.</param>
        private static void Menu(SerializedProperty property, Rect rect)
        {
            // Show each key once. The loaded scene decides which audio preset supplies it.
            SortedSet<string> keys = new SortedSet<string> { "amb_aircon", "amb_generator", "amb_neonsign", "amb_traffic" };
            foreach (string guid in AssetDatabase.FindAssets("t:AudioPreset"))
            {
                AudioPreset preset = AssetDatabase.LoadAssetAtPath<AudioPreset>(AssetDatabase.GUIDToAssetPath(guid));
                if (preset == null || preset.Events == null)
                    continue;
                foreach (AudioBinding binding in preset.Events)
                    if (binding?.Key != null && binding.Key.StartsWith("amb_", System.StringComparison.OrdinalIgnoreCase))
                        keys.Add(binding.Key);
            }
            GenericMenu menu = new GenericMenu();
            foreach (string key in keys)
                menu.AddItem(new GUIContent(key), property.stringValue == key,
                    StudioFieldMenu.DelayedEdit(property, current => current.stringValue = key));
            menu.DropDown(rect);
        }

        /// <summary>Marks where the selected emitter fades to silence.</summary>
        /// <param name="ambient">Selected emitter.</param>
        /// <param name="type">Selection flags supplied by Unity.</param>
        [DrawGizmo(GizmoType.Selected | GizmoType.Active)]
        private static void Gizmo(ObjectAmbient ambient, GizmoType type)
        {
            // Skip the guide when the emitter has settings that prevent playback.
            if (!ambient.DrawGizmos || !ambient.TryValidate(out _))
                return;
            using Handles.DrawingScope scope = new Handles.DrawingScope(new Color(0.3f, 0.8f, 1f, 0.8f));
            Handles.DrawWireDisc(ambient.transform.position, Vector3.up, ambient.Settings.Radius);
            Handles.Label(ambient.transform.position, (ambient.Settings.Mode == AmbientMode.Radio ? "Radio" : ambient.Settings.Event)
                + " · " + ambient.Settings.Radius.ToString("0.#") + " m");
        }

        #endregion
        #endregion
    }
}

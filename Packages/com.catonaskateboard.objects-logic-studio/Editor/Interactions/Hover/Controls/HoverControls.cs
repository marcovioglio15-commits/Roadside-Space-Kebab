using StudioGUI = CatOnASkateboard.StudioColors.Editor.StudioFieldGUI;
using CatOnASkateboard.StudioColors.Editor;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Draws Hover settings and shares the standard field controls with other cards.</summary>
    internal static class HoverControls
    {
        #region State

        private static readonly string[] backgroundTypes = { "Simple", "Sliced" };

        #endregion

        #region Methods

        #region Configuration

        /// <summary>Shows aim, placement and motion settings used by the selected modes.</summary>
        /// <param name="configuration">Hover draft or preset.</param>
        /// <param name="sections">Saved foldout state.</param>
        /// <param name="labels">Text rules, when editing a card on an object.</param>
        internal static void Draw(SerializedProperty configuration, ObjectStudioSections sections, SerializedProperty labels = null)
        {
            SerializedProperty settings = configuration.FindPropertyRelative("settings");
            if (sections.Draw("Detection", "Choose targeting, player range and visibility checks.", settings, "targetMode", "playerDistance", "centerRadius", "queryInterval", "releaseDelay", "obstacleMask"))
                using (new StudioIndentScope())
                {
                    Field(settings, "targetMode");
                    Field(settings, "playerDistance");
                    if ((HoverTargetMode)settings.FindPropertyRelative("targetMode").enumValueIndex == HoverTargetMode.ViewCenter)
                        Field(settings, "centerRadius");
                    Field(settings, "queryInterval");
                    Field(settings, "releaseDelay");
                    Field(settings, "obstacleMask");
                }
            if (sections.Draw("Suspension", "Temporarily hide this hover while carried or moving.", settings, "suspendCarried", "suspendMoving", "speedThreshold"))
                using (new StudioIndentScope())
                {
                    Field(settings, "suspendCarried");
                    Field(settings, "suspendMoving");
                    if (settings.FindPropertyRelative("suspendMoving").boolValue)
                        Field(settings, "speedThreshold");
                }
            if (sections.Draw("Placement", "Set the aim point and where the label appears.", settings, "anchorOffset", "fixedHud", "worldOffset", "screenOffset", "followSmoothing"))
                using (new StudioIndentScope())
                {
                    Field(settings, "anchorOffset");
                    Field(settings, "fixedHud", "Fixed HUD");
                    if (!settings.FindPropertyRelative("fixedHud").boolValue)
                    {
                        Field(settings, "worldOffset");
                        Field(settings, "followSmoothing");
                    }
                    Field(settings, "screenOffset");
                }
            if (sections.Draw("Appearance", "Choose how the label opens and closes.", settings, "appearance", "duration", "startScale", "popIn", "exitDuration"))
                using (new StudioIndentScope())
                {
                    Field(settings, "appearance");
                    if ((HoverAppearance)settings.FindPropertyRelative("appearance").enumValueIndex == HoverAppearance.PopUp)
                    {
                        Field(settings, "duration");
                        Field(settings, "startScale");
                    }
                    Field(settings, "popIn");
                    if (settings.FindPropertyRelative("popIn").boolValue)
                        Field(settings, "exitDuration");
                }
            DrawStyle(configuration.FindPropertyRelative("style"), sections, labels);
        }

        /// <summary>Shows text, layout and the background options in use.</summary>
        /// <param name="style">Label style in the draft or preset.</param>
        /// <param name="sections">Saved foldout state.</param>
        /// <param name="labels">Text rules, when editing a card on an object.</param>
        private static void DrawStyle(SerializedProperty style, ObjectStudioSections sections, SerializedProperty labels)
        {
            if (sections.Draw("Text", "Set the label text and how it fits.", style, "content", "font", "fontSize", "fontStyle", "textColor", "alignment", "richText", "horizontalOverflow", "verticalOverflow"))
                using (new StudioIndentScope())
                {
                    SerializedProperty content = style.FindPropertyRelative("content");
                    if (ObjectGroupScope.Allows(content))
                    {
                        using ObjectFieldFocus.Marker marker = new ObjectFieldFocus.Marker(content);
                        EditorGUILayout.LabelField(new GUIContent("Content", content.tooltip));
                        content.stringValue = StudioGUI.TextArea(StudioFieldMenu.Value(content, content.stringValue), GUILayout.MinHeight(42f));
                    }
                    if (labels != null)
                        HoverInteractionTextControls.Draw(labels, sections);
                    Field(style, "font");
                    Field(style, "fontSize");
                    Field(style, "fontStyle");
                    Field(style, "textColor");
                    Field(style, "alignment");
                    Field(style, "richText");
                    Field(style, "horizontalOverflow");
                    Field(style, "verticalOverflow");
                }
            else if (labels != null && ObjectGroupScope.Active)
                HoverInteractionTextControls.Draw(labels, sections);
            if (sections.Draw("Layout", "Set the label size and the text's position inside it.", style, "size", "textSizeOffset", "textOffset"))
                using (new StudioIndentScope())
                {
                    Field(style, "size");
                    Field(style, "textSizeOffset");
                    Field(style, "textOffset");
                }
            if (sections.Draw("Background", "Set the image or colour behind the label text.", style, "showBackground", "backgroundColor", "backgroundSprite", "backgroundType"))
                using (new StudioIndentScope())
                {
                    Field(style, "showBackground");
                    if (style.FindPropertyRelative("showBackground").boolValue)
                    {
                        Field(style, "backgroundColor");
                        Field(style, "backgroundSprite");
                        if (style.FindPropertyRelative("backgroundSprite").objectReferenceValue != null)
                        {
                            SerializedProperty type = style.FindPropertyRelative("backgroundType");
                            type.enumValueIndex = StudioGUI.Popup(StudioFieldMenu.Value(type, new GUIContent(type.displayName, type.tooltip)), type.enumValueIndex, backgroundTypes);
                        }
                    }
                }
        }

        #endregion

        #region Fields

        /// <summary>Draws a card field with its tooltip and a slider for numeric values.</summary>
        /// <param name="parent">Serialized settings that own the field.</param>
        /// <param name="name">Serialized field name.</param>
        /// <param name="caption">Custom label to use in this panel, if any.</param>
        /// <param name="tooltip">Custom tooltip to use in this panel, if any.</param>
        internal static void Field(SerializedProperty parent, string name, string caption = null, string tooltip = null)
        {
            SerializedProperty property = parent.FindPropertyRelative(name);
            if (!ObjectGroupScope.Allows(property))
                return;
            using ObjectFieldFocus.Marker focus = new ObjectFieldFocus.Marker(property);
            GUIContent label = new GUIContent(caption ?? Label(property), tooltip ?? ObjectFieldText.Tooltip(property));
            // Use the shared numeric controls first and Unity's property field for other types.
            if (ObjectNumericFields.Draw(property, label))
                return;
            switch (property.propertyType)
            {
                case SerializedPropertyType.Boolean:
                    property.boolValue = StudioGUI.Toggle(StudioFieldMenu.Value(property, label), property.boolValue);
                    break;
                case SerializedPropertyType.Integer:
                    property.intValue = StudioGUI.IntField(StudioFieldMenu.Value(property, label), property.intValue);
                    break;
                case SerializedPropertyType.Float:
                    property.floatValue = StudioGUI.FloatField(StudioFieldMenu.Value(property, label), property.floatValue);
                    break;
                case SerializedPropertyType.String:
                    property.stringValue = StudioGUI.TextField(StudioFieldMenu.Value(property, label), property.stringValue);
                    break;
                case SerializedPropertyType.Enum:
                    property.enumValueIndex = StudioGUI.Popup(StudioFieldMenu.Value(property, label), property.enumValueIndex, property.enumDisplayNames);
                    break;
                case SerializedPropertyType.Vector2:
                    property.vector2Value = StudioGUI.Vector2Field(StudioFieldMenu.Value(property, label), property.vector2Value);
                    break;
                case SerializedPropertyType.Vector3:
                    property.vector3Value = StudioGUI.Vector3Field(StudioFieldMenu.Value(property, label), property.vector3Value);
                    break;
                case SerializedPropertyType.Color:
                    property.colorValue = StudioGUI.ColorField(StudioFieldMenu.Value(property, label), property.colorValue);
                    break;
                default:
                    StudioGUI.PropertyField(property, label, true);
                    break;
            }
        }

        /// <summary>Uses shorter panel labels for field names that do not fit the shared column.</summary>
        /// <param name="property">Setting to label.</param>
        /// <returns>Panel label or the default Inspector display name.</returns>
        internal static string Label(SerializedProperty property)
        {
            return property.name switch
            {
                "WhileContact" => "While in Contact",
                "AutoReturnDuration" => "Return Duration",
                "AutoReturnRotation" => "Return Rotation",
                "AcceptReturnedProduct" => "Accept Returns",
                "LimitToDispenserSpace" => "Dispenser Spaces",
                "ForwardRotation" => "Rotation to B",
                "ReturnRotation" => "Rotation to A",
                "CompleteAfterSeparation" => "Finish on Separation",
                "ContactFlagOperation" => "Flag Operation",
                "ContactQueryInterval" => "Contact Interval",
                "RepeatAfterSeparation" => "Repeat on Separation",
                "RequireSightToContinue" => "Sight to Continue",
                "RequireSightToStart" => "Sight to Start",
                "ResumeAfterInterruption" => "Resume Interrupted",
                "HoverOnly" => "Only While Hovered",
                "AllowGravitySuspension" => "Gravity Suspension",
                _ => property.displayName
            };
        }

        #endregion

        #endregion
    }
}

using System;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.StudioColors.Editor
{
    /// <summary>Places a field label beside its value when there is room, or above it in a narrow pane.</summary>
    public readonly struct StudioFieldLayout : IDisposable
    {
        #region State

        private const float panePadding = 26f;
        private const float prefixPadding = 2f;
        private static float paneWidth;
        private static SectionColumn section;
        private readonly float previousLabelWidth;
        private readonly float captionHeight;
        private readonly float valueInset;
        private readonly GUIContent caption;

        #endregion

        #region Properties

        /// <summary>Label for a field that fits on one row, or an empty label when stacked.</summary>
        public GUIContent InlineLabel => captionHeight > 0f ? GUIContent.none : caption;

        #endregion

        #region Methods

        #region Layout

        /// <summary>Measures the label and decides whether it fits beside the value.</summary>
        /// <param name="label">Complete field caption and tooltip.</param>
        /// <param name="minimumValueWidth">Minimum usable width for the native value widget.</param>
        public StudioFieldLayout(GUIContent label, float minimumValueWidth = 110f)
        {
            previousLabelWidth = EditorGUIUtility.labelWidth;
            caption = label ?? GUIContent.none;
            captionHeight = 0f;
            valueInset = 0f;
            if (string.IsNullOrEmpty(caption.text))
                return;

            // Use bold width because Unity can bold prefab overrides.
            float width = Mathf.Max(1f, PaneWidth() - panePadding);
            float indentation = EditorGUI.IndentedRect(new Rect(0f, 0f, width, 0f)).x;
            float required = CaptionStyle(false).CalcSize(caption).x + indentation + 10f;
            float available = width - minimumValueWidth;
            bool fits = required <= available;
            if (fits && section != null && Event.current.type == EventType.Layout)
                section.Measured = Mathf.Max(section.Measured, required);

            // Keep fields aligned to the section's value column where there is room.
            float column = Mathf.Max(previousLabelWidth, section?.Width ?? 0f);
            if (fits)
            {
                EditorGUIUtility.labelWidth = Mathf.Clamp(column, required, available);
                return;
            }
            captionHeight = Mathf.Max(EditorGUIUtility.singleLineHeight,
                CaptionStyle(true).CalcHeight(caption, Mathf.Max(1f, width - indentation)));
            // Add back Unity's prefix gap when the stacked field has an empty inline label.
            if (section != null)
                valueInset = Mathf.Max(0f, Mathf.Min(column, available) + prefixPadding - indentation);
        }

        /// <summary>Reads the current pane width or uses the editor view width.</summary>
        /// <returns>Current width in GUI points before native row padding.</returns>
        private static float PaneWidth()
        {
            float width = paneWidth > 0f ? paneWidth : EditorGUIUtility.currentViewWidth;
            return float.IsFinite(width) && width > 0f ? width : 360f;
        }

        /// <summary>Finds the label style used for measurement, including outside an IMGUI event.</summary>
        /// <param name="wrapped">Whether the caption occupies a separate wrapping row.</param>
        /// <returns>The style used to measure the complete caption.</returns>
        private static GUIStyle CaptionStyle(bool wrapped)
        {
            if (Event.current != null)
                return wrapped ? EditorStyles.wordWrappedLabel : EditorStyles.boldLabel;
            GUISkin skin = EditorGUIUtility.GetBuiltinSkin(EditorSkin.Inspector);
            return skin.FindStyle(wrapped ? "WordWrappedLabel" : "BoldLabel") ?? skin.label;
        }

        /// <summary>Reserves the whole field rectangle for drawing and context clicks.</summary>
        /// <param name="controlHeight">Height required by the native field.</param>
        /// <param name="options">Optional IMGUI layout constraints.</param>
        /// <returns>Complete rectangle occupied by the field.</returns>
        public Rect GetRect(float controlHeight, params GUILayoutOption[] options)
        {
            return EditorGUILayout.GetControlRect(true, Height(controlHeight), options);
        }

        /// <summary>Adds the height of a wrapped label, if needed, to the value height.</summary>
        /// <param name="controlHeight">Height required by the native field.</param>
        /// <returns>Total height of the caption and field.</returns>
        public float Height(float controlHeight)
        {
            return captionHeight > 0f ? controlHeight + captionHeight + EditorGUIUtility.standardVerticalSpacing : controlHeight;
        }

        /// <summary>Draws the stacked label and returns the remaining area for the field.</summary>
        /// <param name="row">Complete rectangle reserved for this field.</param>
        /// <returns>Field rectangle with the stacked caption removed.</returns>
        public Rect Control(Rect row)
        {
            if (captionHeight <= 0f)
                return row;
            Rect label = row;
            label.height = captionHeight;
            EditorGUI.LabelField(label, caption, EditorStyles.wordWrappedLabel);
            row.yMin = label.yMax + EditorGUIUtility.standardVerticalSpacing;
            row.xMin += valueInset;
            return row;
        }

        /// <summary>Draws the label and returns the value area for a custom control.</summary>
        /// <param name="row">Complete rectangle reserved for this field.</param>
        /// <returns>The rectangle used by the value widget.</returns>
        public Rect ValueRect(Rect row) => EditorGUI.PrefixLabel(Control(row), InlineLabel);

        /// <summary>Restores the caller's native label width after this field is drawn.</summary>
        public void Dispose() => EditorGUIUtility.labelWidth = previousLabelWidth;

        #endregion

        #region Section Scopes

        /// <summary>Stores one section's measured label column between Layout and Repaint.</summary>
        private sealed class SectionColumn
        {
            internal float Width;
            internal float Measured;
        }

        /// <summary>Gives one foldout its own label column and restores the parent's layout on exit.</summary>
        public readonly struct SectionScope : IDisposable
        {
            private readonly SectionColumn previous;
            private readonly int previousIndent;
            private readonly float previousPane;
            private readonly bool active;
            private readonly bool measuring;

            #region Methods

            /// <summary>Starts measuring or drawing a foldout body with its own indent.</summary>
            /// <param name="indent">Native indentation to add to the body.</param>
            /// <param name="inset">Width already reserved to the left of the body by its layout group.</param>
            public SectionScope(int indent, float inset = 0f) : this()
            {
                if (Event.current == null)
                    return;

                // Keep the measured column across Layout and Repaint events.
                active = true;
                previous = section;
                previousIndent = EditorGUI.indentLevel;
                previousPane = paneWidth;
                EditorGUI.indentLevel += indent;
                if (inset > 0f)
                    paneWidth = Mathf.Max(1f, PaneWidth() - inset);
                section = (SectionColumn)GUIUtility.GetStateObject(typeof(SectionColumn), GUIUtility.GetControlID(FocusType.Passive));
                measuring = Event.current.type == EventType.Layout;
                if (measuring)
                    section.Measured = 0f;
            }

            /// <summary>Saves the measured width and restores the parent section and indent.</summary>
            public void Dispose()
            {
                if (!active)
                    return;
                if (measuring)
                    section.Width = section.Measured;
                section = previous;
                EditorGUI.indentLevel = previousIndent;
                paneWidth = previousPane;
            }

            #endregion
        }

        /// <summary>Uses the width of a settings pane that occupies only part of the editor window.</summary>
        public readonly struct WidthScope : IDisposable
        {
            private readonly float previous;

            #region Methods

            /// <summary>Supplies the available width during this pane's IMGUI pass.</summary>
            /// <param name="width">Measured pane width in GUI points.</param>
            public WidthScope(float width)
            {
                previous = paneWidth;
                if (float.IsFinite(width) && width > 0f)
                    paneWidth = width;
            }

            /// <summary>Restores the width of the enclosing editor surface.</summary>
            public void Dispose() => paneWidth = previous;

            #endregion
        }

        #endregion

        #endregion
    }
}

using System;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Keeps the selected text while the tag menu is open.</summary>
    internal sealed class DialogueTextSelection
    {
        #region Types

        /// <summary>Stores the text and selection from the moment the menu opens.</summary>
        internal readonly struct Range
        {
            internal readonly string Text;
            internal readonly int Start;
            internal readonly int End;

            #region Methods

            /// <summary>Stores the selection from left to right within the current page.</summary>
            /// <param name="text">Page before insertion.</param>
            /// <param name="cursor">Current text cursor index.</param>
            /// <param name="anchor">Index where the selection started.</param>
            internal Range(string text, int cursor, int anchor)
            {
                // A selection dragged from right to left has its indices reversed.
                Text = text;
                Start = Mathf.Clamp(Math.Min(cursor, anchor), 0, text.Length);
                End = Mathf.Clamp(Math.Max(cursor, anchor), 0, text.Length);
            }

            /// <summary>Adds tags around the selected text or inserts an example at the text cursor.</summary>
            /// <param name="opening">Opening tag or standalone marker.</param>
            /// <param name="closing">Closing tag, or an empty string for a standalone marker.</param>
            /// <param name="example">Text to wrap if nothing is selected.</param>
            /// <param name="start">Start of the selection inside the tag.</param>
            /// <param name="end">End of the selection inside the tag.</param>
            /// <returns>Page text with the new tag inserted.</returns>
            internal string Insert(string opening, string closing, string example, out int start, out int end)
            {
                // Standalone markers precede selected text without deleting it.
                string content = End > Start ? Text.Substring(Start, End - Start) : example;
                start = Start + opening.Length;
                end = start + content.Length;
                return Text.Substring(0, Start) + opening + content + closing + Text.Substring(End);
            }

            #endregion
        }

        #endregion

        #region State

        private UnityEngine.Object owner;
        private string path;
        private Range range;
        private bool restoreFocus;

        #endregion

        #region Methods

        #region Editing

        /// <summary>Draws the page text and saves its selection for the tag picker.</summary>
        /// <param name="text">Text field in the current draft.</param>
        internal void Draw(SerializedProperty text)
        {
            // Use the entry and field path to identify this page after the menu closes.
            string controlName = "DialogueText." + text.serializedObject.targetObject.GetEntityId() + "." + text.propertyPath;
            EditorGUILayout.LabelField(new GUIContent("Text", text.tooltip));
            Rect rect = EditorGUILayout.GetControlRect(false, Mathf.Clamp(EditorStyles.textArea.CalcHeight(new GUIContent(text.stringValue),
                Mathf.Max(100f, EditorGUIUtility.currentViewWidth - 50f)), 64f, 220f));
            GUI.SetNextControlName(controlName);
            EditorGUI.BeginChangeCheck();
            string value = GUI.TextArea(rect, text.stringValue, EditorStyles.textArea);
            if (EditorGUI.EndChangeCheck())
                text.stringValue = value;
            if (restoreFocus && Matches(text))
            {
                // Put focus and selection back after drawing the text control.
                EditorGUI.FocusTextInControl(controlName);
                TextEditor editor = (TextEditor)GUIUtility.GetStateObject(typeof(TextEditor), GUIUtility.keyboardControl);
                editor.text = range.Text;
                editor.cursorIndex = range.End;
                editor.selectIndex = range.Start;
                restoreFocus = false;
            }
            if (GUI.GetNameOfFocusedControl() != controlName)
                return;
            TextEditor focused = (TextEditor)GUIUtility.GetStateObject(typeof(TextEditor), GUIUtility.keyboardControl);
            owner = text.serializedObject.targetObject;
            path = text.propertyPath;
            range = new Range(text.stringValue, focused.cursorIndex, focused.selectIndex);
        }

        /// <summary>Returns this page's last selection or an insertion point at its end.</summary>
        /// <param name="text">Page opening the token menu.</param>
        /// <returns>Selection to use even after the menu takes focus.</returns>
        internal Range Capture(SerializedProperty text)
        {
            return Matches(text) ? range : new Range(text.stringValue, text.stringValue.Length, text.stringValue.Length);
        }

        /// <summary>Inserts the chosen tag if the page still matches the saved selection.</summary>
        /// <param name="text">Draft text field receiving the tag.</param>
        /// <param name="selection">Selection captured when the menu opened.</param>
        /// <param name="opening">Opening or standalone token.</param>
        /// <param name="closing">Matching closing token.</param>
        /// <param name="example">Text selected for editing when no range was selected.</param>
        internal void Insert(SerializedProperty text, Range selection, string opening, string closing, string example)
        {
            if (text.stringValue != selection.Text)
                return;
            text.stringValue = selection.Insert(opening, closing, example, out int start, out int end);
            owner = text.serializedObject.targetObject;
            path = text.propertyPath;
            range = new Range(text.stringValue, start, end);
            restoreFocus = true;
        }

        /// <summary>Checks if the stored selection still belongs to this page.</summary>
        /// <param name="text">Current page property.</param>
        /// <returns>True if the page and its text match the saved selection.</returns>
        private bool Matches(SerializedProperty text)
        {
            return owner == text.serializedObject.targetObject && path == text.propertyPath && range.Text == text.stringValue;
        }

        #endregion

        #endregion
    }
}

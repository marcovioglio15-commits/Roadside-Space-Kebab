using System;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Draws the original graph pin controls and edits each pin's optional color.</summary>
    internal static class DialogueGraphPins
    {
        #region Types

        /// <summary>Stores the pin closest to the pointer while building its context menu.</summary>
        private struct Pick
        {
            internal float Distance;
            internal DialoguePinColor Color;
            internal Action<DialoguePinColor> Apply;
        }

        #endregion

        #region State

        private static GUIStyle pinStyle;

        #endregion

        #region Methods

        /// <summary>Draws a pin using the theme's control style and its optional custom tint.</summary>
        /// <param name="port">Pin bounds in the viewport.</param>
        /// <param name="label">Existing pin symbol and tooltip.</param>
        /// <param name="color">Saved color or the default theme tint.</param>
        internal static void Draw(Rect port, GUIContent label, DialoguePinColor color)
        {
            Color previous = GUI.backgroundColor;
            if (color.Enabled)
                GUI.backgroundColor = color.Value;
            pinStyle ??= new GUIStyle(EditorStyles.miniButton)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = 9,
                padding = new RectOffset()
            };
            GUI.Box(port, label, pinStyle);
            GUI.backgroundColor = previous;
            if (color.Enabled && Event.current.type == EventType.Repaint)
                EditorGUI.DrawRect(new Rect(port.x + 2f, port.yMax - 3f, port.width - 4f, 1.5f), color.Value);
        }

        /// <summary>Converts a graph pin to its visible control rectangle.</summary>
        /// <param name="pin">Pin center in graph coordinates.</param>
        /// <param name="viewport">Zoom and pan of the graph.</param>
        /// <returns>Pin rectangle with a minimum pointer target size.</returns>
        internal static Rect Bounds(Vector2 pin, ObjectSettingsTreeViewport viewport)
        {
            float size = Mathf.Max(12f, 16f * viewport.Zoom);
            return new Rect(pin * viewport.Zoom + viewport.Offset - Vector2.one * (size * 0.5f), Vector2.one * size);
        }

        /// <summary>Offers color controls for the closest pin under the pointer.</summary>
        /// <param name="menu">Context menu being built.</param>
        /// <param name="tree">Draft that stores the pin appearance.</param>
        /// <param name="layout">Current positions of blocks and pins.</param>
        /// <param name="viewport">Zoom and pan of the graph.</param>
        /// <param name="pointer">Pointer in viewport coordinates.</param>
        /// <param name="changed">Callback after a color is saved.</param>
        /// <returns>True when the pointer is over a pin.</returns>
        internal static bool AddContext(GenericMenu menu, DialogueTree tree, DialogueGraphLayout layout,
            ObjectSettingsTreeViewport viewport, Vector2 pointer, Action changed)
        {
            Pick selected = new Pick { Distance = float.PositiveInfinity };
            Compare(ref selected, Bounds(DialogueGraphLayout.StartOutput(layout.StartRect), viewport), pointer,
                tree.StartPin, value => tree.StartPin = value);
            foreach (DialogueNode block in tree.Nodes)
            {
                if (block == null || string.IsNullOrEmpty(block.Id) || !layout.Blocks.TryGetValue(block.Id, out Rect rect))
                    continue;
                Compare(ref selected, Bounds(DialogueGraphLayout.Input(rect, false), viewport), pointer,
                    block.InputPin, value => block.InputPin = value);
                if (block.End)
                    continue;
                if (block.Type == DialogueBlockType.Interruption && !block.IsGlobalInterruption)
                    Compare(ref selected, Bounds(DialogueGraphLayout.Input(rect, true), viewport), pointer,
                        block.InterruptionInputPin, value => block.InterruptionInputPin = value);
                Compare(ref selected, Bounds(DialogueGraphLayout.InterruptionOutput(rect), viewport), pointer,
                    block.InterruptionOutputPin, value => block.InterruptionOutputPin = value);
                for (int index = 0; index < (block.Entries?.Length ?? 0); index++)
                {
                    DialogueRow row = block.Entries[index];
                    if (row != null)
                        Compare(ref selected, Bounds(DialogueGraphLayout.Output(rect, index), viewport), pointer,
                            row.OutputPin, value => row.OutputPin = value);
                }
            }
            if (selected.Apply == null)
                return false;
            Color preset = EditorGUIUtility.isProSkin ? new Color(0.42f, 0.42f, 0.42f) : new Color(0.7f, 0.7f, 0.7f);
            DialogueGraphColors.AddMenu(menu, string.Empty, selected.Color.Enabled ? selected.Color.Value : preset, selected.Color.Enabled, value =>
            {
                if (tree == null)
                    return;
                Undo.RecordObject(tree, "Set dialogue pin color");
                selected.Apply(new DialoguePinColor { Enabled = value.HasValue, Value = value.GetValueOrDefault() });
                EditorUtility.SetDirty(tree);
                changed();
            });
            return true;
        }

        /// <summary>Chooses the nearest pin when two visible controls touch at the current zoom.</summary>
        /// <param name="selected">Closest pin found so far.</param>
        /// <param name="port">Candidate pin rectangle.</param>
        /// <param name="pointer">Pointer position.</param>
        /// <param name="color">Color stored on this pin.</param>
        /// <param name="apply">Callback that writes the color back to this pin.</param>
        private static void Compare(ref Pick selected, Rect port, Vector2 pointer, DialoguePinColor color, Action<DialoguePinColor> apply)
        {
            if (!port.Contains(pointer))
                return;
            float distance = (port.center - pointer).sqrMagnitude;
            if (distance <= selected.Distance)
                selected = new Pick { Distance = distance, Color = color, Apply = apply };
        }

        #endregion
    }
}

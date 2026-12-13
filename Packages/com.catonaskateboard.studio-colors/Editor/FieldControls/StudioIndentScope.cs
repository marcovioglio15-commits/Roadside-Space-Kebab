using System;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.StudioColors.Editor
{
    /// <summary>Indents the fields, buttons and custom rows inside a foldout as one group.</summary>
    public sealed class StudioIndentScope : IDisposable
    {
        #region Types

        /// <summary>Skips layout creation while editor controls are used only to collect metadata.</summary>
        public readonly struct Suspension : IDisposable
        {
            private readonly bool active;

            #region Methods

            /// <summary>Temporarily skips creating layout groups while a tool collects field details.</summary>
            /// <param name="suspend">Whether this scope collects metadata without drawing controls.</param>
            public Suspension(bool suspend)
            {
                active = suspend;
                if (active)
                    suspensions++;
            }

            /// <summary>Restores layout creation after this discovery pass.</summary>
            public void Dispose()
            {
                if (active)
                    suspensions--;
            }

            #endregion
        }

        #endregion

        #region State

        private static int suspensions;
        private readonly EditorGUILayout.HorizontalScope row;
        private readonly EditorGUILayout.VerticalScope column;
        private readonly StudioFieldLayout.SectionScope fields;

        #endregion

        #region Methods

        #region Lifetime

        /// <summary>Indents a group and resets its child controls to the same starting line.</summary>
        public StudioIndentScope()
        {
            if (suspensions > 0 || Event.current == null)
                return;
            // Indent the layout once. Reset the indent count inside it to avoid adding the space twice.
            float inset = 24f + EditorGUI.IndentedRect(new Rect()).x;
            row = new EditorGUILayout.HorizontalScope();
            GUILayout.Space(inset);
            column = new EditorGUILayout.VerticalScope();
            fields = new StudioFieldLayout.SectionScope(-EditorGUI.indentLevel, inset);
        }

        /// <summary>Restores the caller's indent and closes any layout groups opened by this scope.</summary>
        public void Dispose()
        {
            fields.Dispose();
            column?.Dispose();
            row?.Dispose();
        }

        #endregion

        #endregion
    }
}

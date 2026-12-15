using System;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Edits a dialogue graph in its own Apply and Discard window.</summary>
    public sealed class DialogueTreeWindow : StudioAssetWindow
    {
        #region Serialized Fields

        [Header("Context")]
        [Tooltip("Available Orders settings used by the graph and trigger pickers.")]
        [SerializeReference]
        private OrderSettings orders;
        [Tooltip("Object that supplies local interactions for the graph's triggers.")]
        [SerializeField]
        private GameObject destination;

        #endregion

        #region State

        private DialogueTreeEditor treeEditor;

        #endregion

        #region Properties

        /// <summary>Asset type accepted by this window.</summary>
        protected override Type AssetType => typeof(DialogueTree);
        /// <summary>Lets the graph manage scrolling in its own canvas.</summary>
        protected override bool ScrollInspector => false;

        #endregion

        #region Methods

        #region Window

        /// <summary>Opens the selected graph with its destination's trigger choices.</summary>
        /// <param name="tree">Dialogue tree asset to edit.</param>
        /// <param name="context">Available Orders settings for the pickers, if any.</param>
        /// <param name="destination">Object that supplies the local triggers, if known.</param>
        public static void Open(DialogueTree tree, OrderSettings context = null, GameObject destination = null)
        {
            DialogueTreeWindow window = GetWindow<DialogueTreeWindow>("Dialogue Tree");
            // Keep the context that belongs to any unsaved graph edits.
            if (!window.hasUnsavedChanges)
            {
                window.orders = context != null ? ObjectWorkspace.Copy(context) : null;
                window.destination = destination;
            }
            window.Select(tree);
            window.minSize = new Vector2(940f, 680f);
        }

        /// <summary>Draws the graph with the current window height and trigger context.</summary>
        /// <param name="editor">Inspector for the graph draft.</param>
        protected override void DrawInspector(UnityEditor.Editor editor)
        {
            treeEditor = (DialogueTreeEditor)editor;
            treeEditor.Draw(Mathf.Max(470f, position.height - 100f), orders, destination);
        }

        /// <summary>Shows Apply or recovery problems in the graph's warning area.</summary>
        /// <param name="message">Current Apply, recovery or outside-edit issue.</param>
        protected override void DrawWarning(string message)
        {
            if (treeEditor != null && treeEditor.SetExternalWarning(message))
                Repaint();
        }

        /// <summary>Checks entries, connections and local trigger dependencies before Apply.</summary>
        /// <param name="proposal">Tree draft to check.</param>
        /// <param name="issue">First graph problem to fix.</param>
        /// <returns>True if the tree can be saved.</returns>
        protected override bool Validate(ScriptableObject proposal, out string issue)
        {
            return ((DialogueTree)proposal).TryValidate(out issue, orders, destination: destination);
        }

        #endregion

        #endregion
    }
}

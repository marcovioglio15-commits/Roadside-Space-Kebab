using System;
using CatOnASkateboard.StudioColors.Editor;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Draws the dialogue graph and the Inspector for the selected block.</summary>
    [CustomEditor(typeof(DialogueTree))]
    internal sealed class DialogueTreeEditor : UnityEditor.Editor
    {
        #region State

        private readonly DialogueGraphCanvas canvas = new DialogueGraphCanvas();
        private Vector2 scroll;
        private string warning = string.Empty;
        private string externalWarning = string.Empty;
        private DialogueTree template;
        private float inspectorWidth = 310f;
        private bool resizing;

        #endregion

        #region Methods

        #region Lifecycle

        /// <summary>Loads the pane width and watches for Undo and project changes.</summary>
        private void OnEnable()
        {
            inspectorWidth = SessionState.GetFloat("ObjectsLogicStudio.Dialogue.InspectorWidth", 310f);
            Undo.undoRedoPerformed += Changed;
            EditorApplication.projectChanged += Changed;
            Changed();
        }

        /// <summary>Stops watching for changes when the graph closes.</summary>
        private void OnDisable()
        {
            Undo.undoRedoPerformed -= Changed;
            EditorApplication.projectChanged -= Changed;
        }

        /// <summary>Checks the graph again after an edit and refreshes the warning.</summary>
        private void Changed()
        {
            warning = ((DialogueTree)target).TryValidate(out string issue) ? string.Empty : issue;
            Repaint();
        }

        /// <summary>Opens the graph window from the saved tree asset.</summary>
        public override void OnInspectorGUI()
        {
            if (StudioButton.Draw(new GUIContent("Open Dialogue Tree", "Edit the blocks and links in the graph window.")))
                DialogueTreeWindow.Open((DialogueTree)target);
        }

        #endregion

        #region Layout

        /// <summary>Updates the graph warning with a message from Apply or recovery.</summary>
        /// <param name="message">Current window warning, or an empty string to clear it.</param>
        /// <returns>True when the window needs another repaint.</returns>
        internal bool SetExternalWarning(string message)
        {
            if (externalWarning == message)
                return false;
            externalWarning = message;
            return true;
        }

        /// <summary>Draws the graph, block settings and the current warning.</summary>
        /// <param name="height">Available height above the Apply/Discard footer.</param>
        /// <param name="orders">Available Orders settings for the trigger picker, if any.</param>
        /// <param name="destination">Object that supplies local triggers, if known.</param>
        internal void Draw(float height, OrderSettings orders, GameObject destination)
        {
            DialogueTree tree = (DialogueTree)target;
            float rightWidth = Mathf.Clamp(inspectorWidth, 260f, Mathf.Max(260f, EditorGUIUtility.currentViewWidth - 310f));
            float leftWidth = Mathf.Max(280f, EditorGUIUtility.currentViewWidth - rightWidth - 36f);
            Rect graph;
            Rect divider;
            using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
            {
                if (GUILayout.Button(new GUIContent("Fit Tree", "Fit all blocks in the graph view."), EditorStyles.toolbarButton))
                    canvas.Frame(tree, new Vector2(leftWidth, height - 26f));
                GUILayout.FlexibleSpace();
                if (GUILayout.Button(new GUIContent("Save As Preset", "Save a copy of the graph with the same entry and trigger assets."), EditorStyles.toolbarButton))
                {
                    if (tree.TryValidate(out string exportIssue, orders, destination: destination))
                        Export(tree);
                    else
                        EditorUtility.DisplayDialog("Dialogue Tree", exportIssue, "OK");
                }
            }
            using (new EditorGUILayout.HorizontalScope())
            {
                graph = GUILayoutUtility.GetRect(leftWidth, height - 26f, GUILayout.Width(leftWidth), GUILayout.Height(height - 26f));
                divider = GUILayoutUtility.GetRect(6f, height - 26f, GUILayout.Width(6f), GUILayout.Height(height - 26f));
                using (new EditorGUILayout.VerticalScope(GUILayout.Width(rightWidth)))
                using (EditorGUILayout.ScrollViewScope view = new EditorGUILayout.ScrollViewScope(scroll, GUILayout.Height(height - 26f)))
                {
                    scroll = view.scrollPosition;
                    DrawInspector(tree, orders, destination);
                }
            }
            Resize(divider);
            canvas.Draw(graph, tree, null, Changed, Repaint);
            string issue = string.IsNullOrEmpty(externalWarning) ? warning : externalWarning;
            if (!string.IsNullOrEmpty(issue))
            {
                Color previous = GUI.color;
                GUI.color = new Color(1f, 0.82f, 0.25f);
                GUI.Label(new Rect(graph.x + 10f, graph.yMax - 42f, graph.width - 20f, 36f), issue, EditorStyles.wordWrappedMiniLabel);
                GUI.color = previous;
            }
        }

        /// <summary>Lets the user drag the divider to set the width of the block Inspector.</summary>
        /// <param name="divider">Handle between the graph and entry fields.</param>
        private void Resize(Rect divider)
        {
            // Save the pane width in the editor session when the drag ends.
            EditorGUIUtility.AddCursorRect(divider, MouseCursor.ResizeHorizontal);
            EditorGUI.DrawRect(new Rect(divider.center.x - 1f, divider.y, 2f, divider.height), new Color(0.35f, 0.35f, 0.35f));
            Event current = Event.current;
            switch (current.type)
            {
                case EventType.MouseDown when current.button == 0 && divider.Contains(current.mousePosition):
                    resizing = true;
                    GUIUtility.hotControl = GUIUtility.GetControlID(FocusType.Passive);
                    current.Use();
                    break;
                case EventType.MouseDrag when resizing:
                    inspectorWidth = Mathf.Clamp(inspectorWidth - current.delta.x, 260f, Mathf.Max(260f, EditorGUIUtility.currentViewWidth - 310f));
                    current.Use();
                    Repaint();
                    break;
                case EventType.MouseUp when resizing:
                    resizing = false;
                    GUIUtility.hotControl = 0;
                    SessionState.SetFloat("ObjectsLogicStudio.Dialogue.InspectorWidth", inspectorWidth);
                    current.Use();
                    break;
            }
        }

        /// <summary>Draws graph-wide choices and the selected block's settings.</summary>
        /// <param name="tree">Graph draft to edit.</param>
        /// <param name="orders">Available Orders settings for the trigger picker, if any.</param>
        /// <param name="destination">Object that supplies local triggers, if known.</param>
        private void DrawInspector(DialogueTree tree, OrderSettings orders, GameObject destination)
        {
            serializedObject.Update();
            template = (DialogueTree)StudioFieldGUI.ObjectField(new GUIContent("Preset", "Graph to copy into this draft."), template, typeof(DialogueTree), false);
            using (new EditorGUI.DisabledScope(template == null || template == tree))
                if (StudioButton.Draw(new GUIContent("Import Sheet", "Replace the draft's blocks and links with a copy of the selected preset.")))
                {
                    // Copy blocks and rows while keeping their shared entry and trigger assets.
                    Undo.RecordObject(tree, "Import dialogue sheet");
                    tree.Start = template.Start;
                    tree.ArrivalBlock = template.ArrivalBlock;
                    tree.StartPosition = template.StartPosition;
                    tree.HasStartPosition = template.HasStartPosition;
                    tree.StartColor = template.StartColor;
                    tree.HasStartColor = template.HasStartColor;
                    tree.StartPin = template.StartPin;
                    tree.HasStartBlockColor = template.HasStartBlockColor;
                    tree.StartBlockColor = template.StartBlockColor;
                    tree.StartRoute = ObjectWorkspace.Copy(template.StartRoute);
                    tree.Nodes = Array.ConvertAll(template.Nodes, block => ObjectWorkspace.Copy(block));
                    EditorUtility.SetDirty(tree);
                    serializedObject.Update();
                    Changed();
                }
            DialogueNodeInspector.Connection(serializedObject.FindProperty("Start"), tree, "Start Block",
                block => !block.End && block.Type != DialogueBlockType.Interruption);
            if (!string.IsNullOrEmpty(tree.ArrivalBlock) || Array.Exists(tree.Nodes, block => block is { End: false, Type: DialogueBlockType.Routing }))
                DialogueNodeInspector.Connection(serializedObject.FindProperty("ArrivalBlock"), tree, "Arrival Block",
                    block => !block.End && block.Type == DialogueBlockType.Dialogue, "Use Start Block");
            int index = Array.FindIndex(tree.Nodes, block => block?.Id == canvas.Selected);
            if (index >= 0)
            {
                EditorGUILayout.Space(8f);
                DialogueNodeInspector.Draw(serializedObject.FindProperty("Nodes").GetArrayElementAtIndex(index), tree, canvas.SelectedRow, orders, destination);
            }
            if (serializedObject.ApplyModifiedProperties())
                Changed();
        }

        /// <summary>Saves a new tree asset from the current draft.</summary>
        /// <param name="tree">Draft to copy into a new preset.</param>
        private static void Export(DialogueTree tree)
        {
            string path = EditorUtility.SaveFilePanelInProject("Save Dialogue Tree", tree.name + " Copy", "asset", "Choose where to save the graph copy.");
            if (string.IsNullOrEmpty(path))
                return;
            DialogueTree copy = Instantiate(tree);
            copy.name = System.IO.Path.GetFileNameWithoutExtension(path);
            AssetDatabase.CreateAsset(copy, AssetDatabase.GenerateUniqueAssetPath(path));
            Undo.RegisterCreatedObjectUndo(copy, "Save dialogue tree preset");
            AssetDatabase.SaveAssets();
        }

        #endregion

        #endregion
    }
}

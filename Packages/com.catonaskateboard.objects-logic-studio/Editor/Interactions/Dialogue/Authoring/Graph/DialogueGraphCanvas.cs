using System;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Draws the dialogue graph and handles selection, dragging and links.</summary>
    internal sealed class DialogueGraphCanvas
    {
        #region State

        private readonly ObjectSettingsTreeViewport viewport = new ObjectSettingsTreeViewport();
        private readonly DialogueGraphLayout layout = new DialogueGraphLayout();
        private readonly DialogueGraphConnections connections = new DialogueGraphConnections();
        private string linking = string.Empty;
        private bool linkingInterruption;
        private bool draggingLink;
        private bool framed;
        private DialogueNode dragged;
        private bool draggingStart;
        private Vector2 dragOrigin;
        private Vector2 pointerOrigin;
        private bool moved;
        private Rect inputBounds;
        private GUIStyle titleStyle;
        private GUIStyle captionStyle;
        private float styleZoom = -1f;
        private bool darkSkin;
        internal string Selected = string.Empty;
        internal string SelectedRow = string.Empty;

        #endregion

        #region Methods

        #region Navigation

        /// <summary>Fits Start and all blocks inside this graph view.</summary>
        /// <param name="tree">Tree to fit in the view.</param>
        /// <param name="size">Available space in the window.</param>
        internal void Frame(DialogueTree tree, Vector2 size)
        {
            layout.Build(tree);
            connections.Build(tree, layout);
            Rect bounds = connections.Bounds(layout.Bounds);
            viewport.Fit(bounds.size + Vector2.one * 32f, size);
            viewport.Offset -= (bounds.min - Vector2.one * 16f) * viewport.Zoom;
            framed = true;
        }

        /// <summary>Draws the graph and handles navigation and edits allowed by the view.</summary>
        /// <param name="area">Window area available for the graph.</param>
        /// <param name="tree">Tree draft to draw.</param>
        /// <param name="active">ID of the block to highlight during playback, if any.</param>
        /// <param name="changed">Callback after a graph edit.</param>
        /// <param name="repaint">Window repaint request.</param>
        /// <param name="readOnly">Whether connection and entry edits are disabled.</param>
        internal void Draw(Rect area, DialogueTree tree, string active, Action changed, Action repaint, bool readOnly = false)
        {
            layout.Build(tree);
            if (!framed && Event.current.type == EventType.Repaint)
                Frame(tree, area.size);
            PrepareStyles();
            EditorGUI.DrawRect(area, EditorGUIUtility.isProSkin ? new Color(0.12f, 0.12f, 0.12f) : new Color(0.78f, 0.78f, 0.78f));
            GUI.BeginGroup(area);
            inputBounds = new Rect(Vector2.zero, area.size);
            HandleNavigation(area, repaint);
            if (Event.current.type is EventType.Repaint or EventType.ContextClick or EventType.MouseDown)
                connections.Build(tree, layout);
            if (!readOnly && GUI.enabled)
            {
                HandleConnection(tree, changed, repaint);
                if (dragged == null && !draggingStart && string.IsNullOrEmpty(linking))
                    connections.HandlePointer(tree, viewport, inputBounds.Contains(Event.current.mousePosition), changed, repaint);
                if (dragged != null || draggingStart || inputBounds.Contains(Event.current.mousePosition))
                    HandleBlocks(tree, changed, repaint);
            }
            if (Event.current.type == EventType.Repaint)
            {
                connections.Draw(tree, viewport, SelectedRow);
                DrawPreview(tree);
            }
            foreach (DialogueNode block in tree.Nodes)
                if (block != null && !string.IsNullOrEmpty(block.Id) && layout.Blocks.TryGetValue(block.Id, out Rect rect))
                    DrawBlock(tree, block, rect, active, changed, readOnly);
            DrawStart(tree);
            if (!readOnly && Event.current.type == EventType.Repaint)
                connections.DrawHandles(tree, viewport);
            GUI.EndGroup();
        }

        /// <summary>Zooms around the pointer and pans the whole graph.</summary>
        /// <param name="area">Canvas viewport.</param>
        /// <param name="repaint">Window repaint callback.</param>
        private void HandleNavigation(Rect area, Action repaint)
        {
            Event current = Event.current;
            Rect local = new Rect(Vector2.zero, area.size);
            if (!local.Contains(current.mousePosition))
                return;
            if (current.type == EventType.ScrollWheel)
            {
                viewport.ZoomAt(current.mousePosition, viewport.Zoom * Mathf.Exp(-current.delta.y * 0.08f));
                current.Use();
                repaint();
            }
            else if (current.type == EventType.MouseDrag && (current.button == 2 || current.alt))
            {
                viewport.Pan(current.delta);
                current.Use();
                repaint();
            }
        }

        #endregion

        #region Styles

        /// <summary>Sizes graph labels for the current zoom and editor theme.</summary>
        private void PrepareStyles()
        {
            if (titleStyle == null || darkSkin != EditorGUIUtility.isProSkin)
            {
                titleStyle = new GUIStyle(EditorStyles.boldLabel);
                captionStyle = new GUIStyle(EditorStyles.miniLabel) { clipping = TextClipping.Clip };
                darkSkin = EditorGUIUtility.isProSkin;
                styleZoom = -1f;
            }
            if (Mathf.Approximately(styleZoom, viewport.Zoom))
                return;
            styleZoom = viewport.Zoom;
            titleStyle.fontSize = Mathf.Max(8, Mathf.RoundToInt(15f * styleZoom));
            captionStyle.fontSize = Mathf.Max(7, Mathf.RoundToInt(11f * styleZoom));
        }

        #endregion

        #region Graph Editing

        /// <summary>Handles dragging Start and block headers and opens the add or delete menu.</summary>
        /// <param name="tree">Graph draft that receives the edits.</param>
        /// <param name="changed">Draft change callback.</param>
        /// <param name="repaint">Window repaint request.</param>
        private void HandleBlocks(DialogueTree tree, Action changed, Action repaint)
        {
            Event current = Event.current;
            // Handle right-click here before row buttons read the event.
            if (current.type == EventType.ContextClick || current.type == EventType.MouseDown && current.button == 1)
            {
                Vector2 point = viewport.ToTree(current.mousePosition);
                DialogueNode hovered = Array.Find(tree.Nodes, block => block != null && !string.IsNullOrEmpty(block.Id)
                    && layout.Blocks.TryGetValue(block.Id, out Rect rect) && rect.Contains(point));
                GenericMenu menu = new GenericMenu();
                if (connections.AddWaypointContext(menu, tree, point, 6f / viewport.Zoom, changed)
                    || DialogueGraphPins.AddContext(menu, tree, layout, viewport, current.mousePosition, changed))
                {
                    menu.ShowAsContext();
                    current.Use();
                    return;
                }
                if (hovered != null)
                {
                    Color defaultColor = EditorGUIUtility.isProSkin ? new Color(0.24f, 0.24f, 0.24f) : new Color(0.72f, 0.72f, 0.72f);
                    DialogueGraphColors.AddMenu(menu, string.Empty, hovered.HasColor ? hovered.Color : defaultColor, hovered.HasColor, value =>
                    {
                        if (tree == null || FindBlock(tree, hovered.Id) is not DialogueNode block)
                            return;
                        Undo.RecordObject(tree, "Set dialogue block color");
                        block.HasColor = value.HasValue;
                        block.Color = value.GetValueOrDefault();
                        EditorUtility.SetDirty(tree);
                        changed();
                    });
                    menu.AddItem(new GUIContent("Copy Block"), false,
                        () => DialogueGraphClipboard.CopyBlock(hovered, layout.Blocks[hovered.Id].position));
                    AddPasteBlock(menu, tree, point, changed);
                    menu.AddItem(new GUIContent("Delete Block"), false, () =>
                    {
                        if (tree == null)
                            return;
                        DialogueGraphEdits.Remove(tree, hovered.Id, string.Empty);
                        Selected = SelectedRow = string.Empty;
                        changed();
                    });
                }
                else if (layout.StartRect.Contains(point))
                {
                    Color defaultColor = EditorGUIUtility.isProSkin ? new Color(0.24f, 0.24f, 0.24f) : new Color(0.72f, 0.72f, 0.72f);
                    DialogueGraphColors.AddMenu(menu, string.Empty, tree.HasStartBlockColor ? tree.StartBlockColor : defaultColor,
                        tree.HasStartBlockColor, value =>
                        {
                            if (tree == null)
                                return;
                            Undo.RecordObject(tree, "Set Start block color");
                            tree.HasStartBlockColor = value.HasValue;
                            tree.StartBlockColor = value.GetValueOrDefault();
                            EditorUtility.SetDirty(tree);
                            changed();
                        });
                }
                else if (!connections.AddContext(menu, tree, point, 6f / viewport.Zoom, changed))
                {
                    menu.AddItem(new GUIContent("Add Block"), false, () =>
                    {
                        if (tree == null)
                            return;
                        Selected = DialogueGraphEdits.Add(tree, point).Id;
                        SelectedRow = string.Empty;
                        changed();
                    });
                    AddPasteBlock(menu, tree, point, changed);
                }
                menu.ShowAsContext();
                current.Use();
                return;
            }
            if (dragged != null || draggingStart)
            {
                // Record one Undo state for the whole drag.
                if (current.type == EventType.MouseDrag && current.button == 0)
                {
                    if (!moved)
                        Undo.RecordObject(tree, "Move dialogue block");
                    moved = true;
                    Vector2 position = dragOrigin + (current.mousePosition - pointerOrigin) / viewport.Zoom;
                    if (draggingStart)
                    {
                        tree.StartPosition = position;
                        tree.HasStartPosition = true;
                    }
                    else
                    {
                        dragged.Position = position;
                        dragged.HasPosition = true;
                    }
                    EditorUtility.SetDirty(tree);
                    current.Use();
                    repaint();
                }
                else if (current.type == EventType.MouseUp && current.button == 0)
                {
                    dragged = null;
                    draggingStart = false;
                    GUIUtility.hotControl = 0;
                    if (moved)
                        changed();
                    current.Use();
                }
                return;
            }
            if (current.type != EventType.MouseDown || current.button != 0 || current.alt || !string.IsNullOrEmpty(linking))
                return;
            if (viewport.ToScreen(layout.StartRect).Contains(current.mousePosition))
            {
                BeginDrag(null, layout.StartRect.position, repaint);
                return;
            }
            foreach (DialogueNode block in tree.Nodes)
                if (block != null && !string.IsNullOrEmpty(block.Id) && layout.Blocks.TryGetValue(block.Id, out Rect rect)
                    && viewport.ToScreen(new Rect(rect.x, rect.y, rect.width, block.End ? rect.height : 44f)).Contains(current.mousePosition))
                {
                    if (block.End || !Port(DialogueGraphLayout.InterruptionOutput(rect)).Contains(current.mousePosition))
                        BeginDrag(block, rect.position, repaint);
                    break;
                }
        }

        /// <summary>Offers to paste a block at the point that opened the menu.</summary>
        /// <param name="menu">Context menu for a block or blank area.</param>
        /// <param name="tree">Graph draft that receives the new block.</param>
        /// <param name="point">Pointer location in the graph.</param>
        /// <param name="changed">Callback after pasting.</param>
        private void AddPasteBlock(GenericMenu menu, DialogueTree tree, Vector2 point, Action changed)
        {
            if (!DialogueGraphClipboard.HasBlock)
            {
                menu.AddDisabledItem(new GUIContent("Paste Block"));
                return;
            }
            menu.AddItem(new GUIContent("Paste Block"), false, () =>
            {
                if (tree == null || DialogueGraphClipboard.PasteBlock(tree, point) is not DialogueNode pasted)
                    return;
                Selected = pasted.Id;
                SelectedRow = string.Empty;
                changed();
            });
        }

        /// <summary>Captures the pointer and starting position before a graph item moves.</summary>
        /// <param name="block">Block to drag, or null for the Start marker.</param>
        /// <param name="position">Position in graph coordinates before the drag.</param>
        /// <param name="repaint">Window repaint request.</param>
        private void BeginDrag(DialogueNode block, Vector2 position, Action repaint)
        {
            dragged = block;
            draggingStart = block == null;
            dragOrigin = position;
            pointerOrigin = Event.current.mousePosition;
            moved = false;
            Selected = block?.Id ?? string.Empty;
            SelectedRow = string.Empty;
            GUIUtility.hotControl = GUIUtility.GetControlID(FocusType.Passive);
            Event.current.Use();
            repaint();
        }

        /// <summary>Connects a dragged output, cancels it, or offers to create a destination.</summary>
        /// <param name="tree">Graph draft receiving the connection.</param>
        /// <param name="changed">Connection edit callback.</param>
        /// <param name="repaint">Canvas repaint request.</param>
        private void HandleConnection(DialogueTree tree, Action changed, Action repaint)
        {
            if (string.IsNullOrEmpty(linking))
                return;
            Event current = Event.current;
            if (current.type == EventType.KeyDown && current.keyCode == KeyCode.Escape)
            {
                linking = string.Empty;
                current.Use();
            }
            else if (current.type == EventType.MouseDrag && current.button == 0)
            {
                draggingLink = true;
                current.Use();
            }
            else if (current.button == 0 && (current.type == EventType.MouseUp && draggingLink || current.type == EventType.MouseDown))
            {
                DialogueNode target = PointedTarget(tree, current.mousePosition);
                if (target != null && Connect(tree, linking, linkingInterruption, target))
                {
                    Selected = target.Id;
                    SelectedRow = linking = string.Empty;
                    draggingLink = false;
                    changed();
                    current.Use();
                }
                else if (current.type == EventType.MouseUp)
                {
                    string source = linking;
                    bool interruption = linkingInterruption;
                    Vector2 point = viewport.ToTree(current.mousePosition);
                    if (inputBounds.Contains(current.mousePosition) && target == null && !layout.StartRect.Contains(point)
                        && !ContainsBlock(point))
                    {
                        GenericMenu menu = new GenericMenu();
                        menu.AddItem(new GUIContent(interruption ? "Create Interruption Block" : "Create Block"), false, () =>
                        {
                            if (tree == null || (interruption ? FindBlock(tree, source) == null : FindRow(tree, source).row == null))
                                return;
                            DialogueNode block = DialogueGraphEdits.Add(tree, point);
                            if (interruption)
                            {
                                block.Type = DialogueBlockType.Interruption;
                                block.Name = "Interruption";
                            }
                            Connect(tree, source, interruption, block);
                            Selected = block.Id;
                            SelectedRow = string.Empty;
                            changed();
                        });
                        menu.ShowAsContext();
                    }
                    linking = string.Empty;
                    draggingLink = false;
                    current.Use();
                }
            }
            repaint();
        }

        /// <summary>Finds the destination pin or block header under the pointer.</summary>
        /// <param name="tree">Graph supplying the available blocks.</param>
        /// <param name="mouse">Pointer in viewport coordinates.</param>
        /// <returns>Block under the selected type of input pin, or null.</returns>
        private DialogueNode PointedTarget(DialogueTree tree, Vector2 mouse)
        {
            for (int index = tree.Nodes.Length - 1; index >= 0; index--)
            {
                DialogueNode block = tree.Nodes[index];
                if (block == null || string.IsNullOrEmpty(block.Id) || !layout.Blocks.TryGetValue(block.Id, out Rect rect))
                    continue;
                if (linkingInterruption)
                {
                    if (!block.End && block.Type == DialogueBlockType.Interruption && !block.IsGlobalInterruption
                        && Port(DialogueGraphLayout.Input(rect, true)).Contains(mouse))
                        return block;
                }
                else if (Port(DialogueGraphLayout.Input(rect, false)).Contains(mouse)
                    || viewport.ToScreen(new Rect(rect.x, rect.y, rect.width - 12f, 40f)).Contains(mouse))
                    return block;
            }
            return null;
        }

        /// <summary>Checks if a point is inside a block before offering to create a new destination.</summary>
        /// <param name="point">Pointer in graph coordinates.</param>
        /// <returns>True when a block already occupies the point.</returns>
        private bool ContainsBlock(Vector2 point)
        {
            foreach (Rect block in layout.Blocks.Values)
                if (block.Contains(point))
                    return true;
            return false;
        }

        /// <summary>Saves a link if the source and destination types can be connected.</summary>
        /// <param name="tree">Graph draft that stores the connections.</param>
        /// <param name="source">ID of the output block or row.</param>
        /// <param name="interruption">Whether the source is the alternative pin.</param>
        /// <param name="target">Destination block.</param>
        /// <returns>True if the source can reach the target through this pin.</returns>
        private static bool Connect(DialogueTree tree, string source, bool interruption, DialogueNode target)
        {
            if (interruption)
            {
                DialogueNode block = FindBlock(tree, source);
                if (block == null || block.End || target.End || target.Type != DialogueBlockType.Interruption || target.IsGlobalInterruption)
                    return false;
                DialogueGraphEdits.Connect(tree, block, target.Id);
                return true;
            }
            (DialogueNode owner, DialogueRow row, int _) = FindRow(tree, source);
            if (row == null || owner.End || owner.Type == DialogueBlockType.Routing && (target.End || target.Type != DialogueBlockType.Dialogue)
                || owner.Type == DialogueBlockType.Dialogue && !target.End && target.Type == DialogueBlockType.Interruption
                || owner.Type == DialogueBlockType.Interruption && owner == target)
                return false;
            DialogueGraphEdits.Connect(tree, row, target.Id);
            return true;
        }

        #endregion

        #region Graph Drawing

        /// <summary>Draws the block header, entry rows and connection ports.</summary>
        /// <param name="tree">Graph draft shown in the view.</param>
        /// <param name="block">Block to draw.</param>
        /// <param name="rect">Block bounds in graph coordinates.</param>
        /// <param name="active">ID of the current block during playback.</param>
        /// <param name="changed">Edit callback.</param>
        /// <param name="readOnly">True when the graph is a preview.</param>
        private void DrawBlock(DialogueTree tree, DialogueNode block, Rect rect, string active, Action changed, bool readOnly)
        {
            Rect screen = viewport.ToScreen(rect);
            Color previous = GUI.backgroundColor;
            if (block.HasColor)
                GUI.backgroundColor = block.Color;
            GUI.Box(screen, GUIContent.none, EditorStyles.helpBox);
            GUI.backgroundColor = previous;
            if (block.HasColor)
                EditorGUI.DrawRect(viewport.ToScreen(new Rect(rect.x + 2f, rect.y + 2f, rect.width - 4f, 4f)), block.Color);
            if (block.Id == active || block.Id == Selected)
                Handles.DrawSolidRectangleWithOutline(screen, Color.clear, block.Id == active ? new Color(0.45f, 0.72f, 0.48f) : new Color(0.35f, 0.63f, 0.86f));
            Rect header = viewport.ToScreen(new Rect(rect.x + 16f, rect.y + 6f, rect.width - 32f, 28f));
            GUI.Label(header, new GUIContent(block.Name, "Select or drag the block by its header."), titleStyle);
            DialogueGraphPins.Draw(Port(DialogueGraphLayout.Input(rect, false)),
                new GUIContent("I", "Input for the normal dialogue route or an interruption return."), block.InputPin);
            if (block.End)
                return;
            if (block.Type == DialogueBlockType.Interruption)
            {
                if (!block.IsGlobalInterruption)
                    DialogueGraphPins.Draw(Port(DialogueGraphLayout.Input(rect, true)),
                        new GUIContent("I", "Drag or click an interruption output, then connect it to this pin."), block.InterruptionInputPin);
                GUI.Label(viewport.ToScreen(new Rect(rect.x + 16f, rect.y + 33f, rect.width - 32f, 16f)),
                    new GUIContent(block.IsGlobalInterruption ? "Always Interrupt" : "Interruption",
                        "This block can take over when one of its triggers matches."), captionStyle);
            }
            else if (block.Type == DialogueBlockType.Routing)
                GUI.Label(viewport.ToScreen(new Rect(rect.x + 16f, rect.y + 33f, rect.width - 32f, 16f)), "Routing", captionStyle);
            DrawOutput(DialogueGraphLayout.InterruptionOutput(rect), block.Id, block.InterruptionOutputPin,
                "Link to an Interruption pin to let that block take over on its triggers.", true, readOnly);
            for (int index = 0; index < (block.Entries?.Length ?? 0); index++)
            {
                DialogueRow row = block.Entries[index];
                if (row == null)
                    continue;
                Rect rowRect = DialogueGraphLayout.Row(rect, index);
                Rect child = viewport.ToScreen(rowRect);
                if (SelectedRow == row.Id)
                    GUI.backgroundColor = new Color(0.45f, 0.68f, 0.9f);
                if (GUI.Button(child, GUIContent.none, EditorStyles.helpBox))
                {
                    Selected = block.Id;
                    SelectedRow = row.Id;
                }
                GUI.backgroundColor = previous;
                GUI.Label(viewport.ToScreen(new Rect(rowRect.x + 9f, rowRect.y + 5f, rowRect.width - 20f, 22f)), row.Name, captionStyle);
                GUI.Label(viewport.ToScreen(new Rect(rowRect.x + 9f, rowRect.y + 28f, rowRect.width - 20f, 22f)), TriggerLabel(row), captionStyle);
                bool returning = block.Type == DialogueBlockType.Interruption;
                DrawOutput(DialogueGraphLayout.Output(rect, index), row.Id, row.OutputPin, returning
                    ? "Connect to a return block, or leave empty to resume the interrupted block."
                    : "Drag to the next block's input, or click this pin and then the block header.", false, readOnly);
            }
            GUIContent add = block.Type == DialogueBlockType.Routing
                ? new GUIContent("+ Add Trigger", "Add a trigger and destination to this routing block.")
                : new GUIContent("+ Add Entry", "Add a dialogue entry to this block.");
            if (!readOnly && GUI.Button(viewport.ToScreen(new Rect(rect.x + 24f, rect.yMax - 30f, rect.width - 36f, 24f)), add, EditorStyles.miniButton))
            {
                Selected = block.Id;
                SelectedRow = DialogueGraphEdits.AddEntry(tree, block).Id;
                changed();
            }
        }

        /// <summary>Draws a pin and records the output when the user starts a connection.</summary>
        /// <param name="pin">Pin in graph coordinates.</param>
        /// <param name="id">Block or row ID that owns the pin.</param>
        /// <param name="color">Optional tint of the output pin.</param>
        /// <param name="tooltip">Instructions for connecting the pin.</param>
        /// <param name="interruption">Whether the pin sends an alternative interruption link.</param>
        /// <param name="readOnly">Whether the graph is a preview.</param>
        private void DrawOutput(Vector2 pin, string id, DialoguePinColor color, string tooltip, bool interruption, bool readOnly)
        {
            Rect port = Port(pin);
            DialogueGraphPins.Draw(port, new GUIContent("O", tooltip), color);
            if (readOnly || Event.current.type != EventType.MouseDown || Event.current.button != 0 || !port.Contains(Event.current.mousePosition))
                return;
            linking = id;
            linkingInterruption = interruption;
            draggingLink = false;
            Event.current.Use();
        }

        /// <summary>Converts a graph pin to its visible control rectangle.</summary>
        /// <param name="pin">Pin center in graph coordinates.</param>
        /// <returns>Pin bounds in viewport coordinates with a minimum hit area.</returns>
        private Rect Port(Vector2 pin)
        {
            return DialogueGraphPins.Bounds(pin, viewport);
        }

        /// <summary>Draws the path from the selected output to the hovered pin or pointer.</summary>
        /// <param name="tree">Tree that supplies the source and destination pins.</param>
        private void DrawPreview(DialogueTree tree)
        {
            if (string.IsNullOrEmpty(linking) || !inputBounds.Contains(Event.current.mousePosition))
                return;
            (DialogueNode owner, DialogueRow _, int index) = FindRow(tree, linking);
            DialogueNode block = linkingInterruption ? FindBlock(tree, linking) : owner;
            if (block == null || !layout.Blocks.TryGetValue(block.Id, out Rect origin))
                return;
            DialogueNode target = PointedTarget(tree, Event.current.mousePosition);
            Vector2 from = linkingInterruption ? DialogueGraphLayout.InterruptionOutput(origin) : DialogueGraphLayout.Output(origin, index);
            Vector2 to = target == null ? viewport.ToTree(Event.current.mousePosition) : DialogueGraphLayout.Input(layout.Blocks[target.Id], linkingInterruption);
            connections.DrawPreview(from, to, viewport, target == null, linkingInterruption || block.Type == DialogueBlockType.Interruption);
        }

        /// <summary>Draws the Start marker over the beginning of its arrow.</summary>
        /// <param name="tree">Tree that stores the marker pin color.</param>
        private void DrawStart(DialogueTree tree)
        {
            Rect start = viewport.ToScreen(layout.StartRect);
            Color previous = GUI.backgroundColor;
            if (tree.HasStartBlockColor)
                GUI.backgroundColor = tree.StartBlockColor;
            GUI.Box(start, new GUIContent("Start", "Where the conversation begins. Drag to move the marker."), EditorStyles.helpBox);
            GUI.backgroundColor = previous;
            if (tree.HasStartBlockColor)
                EditorGUI.DrawRect(new Rect(start.x + 2f, start.y + 2f, start.width - 4f, 2f), tree.StartBlockColor);
            DialogueGraphPins.Draw(Port(DialogueGraphLayout.StartOutput(layout.StartRect)),
                new GUIContent("O", "Output for the Start Block selected in the Inspector."), tree.StartPin);
        }

        #endregion

        #region Lookups

        /// <summary>Finds the block that owns a graph pin.</summary>
        /// <param name="tree">Graph draft to search.</param>
        /// <param name="id">ID of the block that owns the pin.</param>
        /// <returns>The block or null after deletion.</returns>
        private static DialogueNode FindBlock(DialogueTree tree, string id) => Array.Find(tree.Nodes, block => block?.Id == id);

        /// <summary>Finds the source row before completing a connection.</summary>
        /// <param name="tree">Tree draft to search.</param>
        /// <param name="id">ID of the row that owns the output.</param>
        /// <returns>Source block, row and index, or the default tuple after deletion.</returns>
        private static (DialogueNode block, DialogueRow row, int index) FindRow(DialogueTree tree, string id)
        {
            foreach (DialogueNode block in tree.Nodes)
                if (block?.Entries != null)
                    for (int index = 0; index < block.Entries.Length; index++)
                    {
                        DialogueRow row = block.Entries[index];
                        if (row?.Id == id)
                            return (block, row, index);
                    }
            return default;
        }

        /// <summary>Shows the trigger and the kind of delivery or contact it accepts.</summary>
        /// <param name="row">Entry whose trigger is displayed.</param>
        /// <returns>Trigger label, or a prompt if there is no trigger.</returns>
        internal static string TriggerLabel(DialogueRow row)
        {
            if (row.Trigger == null)
                return "Choose Trigger";
            return row.Trigger.Type switch
            {
                DialogueTrigger.Consumption => row.Trigger.Consumption == null ? "Configure Consumption"
                    : "Consumption / " + ObjectNames.NicifyVariableName(row.Trigger.Consumption.Result.ToString()),
                DialogueTrigger.Contact => row.Trigger.Contact == null ? "Configure Contact"
                    : "Contact / " + ObjectNames.NicifyVariableName(row.Trigger.Contact.Source.ToString()),
                _ => ObjectNames.NicifyVariableName(row.Trigger.Type.ToString())
            };
        }

        #endregion

        #endregion
    }
}

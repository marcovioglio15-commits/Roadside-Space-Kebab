using System.Collections.Generic;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Places graph blocks by depth unless they have a saved position.</summary>
    internal sealed class DialogueGraphLayout
    {
        #region State

        internal const float Width = 300f;
        internal const float RowHeight = 72f;
        internal readonly Dictionary<string, Rect> Blocks = new Dictionary<string, Rect>();
        private readonly Dictionary<string, DialogueNode> nodes = new Dictionary<string, DialogueNode>();
        private readonly Dictionary<string, int> columns = new Dictionary<string, int>();
        private readonly Queue<string> pending = new Queue<string>();
        private readonly Dictionary<int, float> heights = new Dictionary<int, float>();
        internal Rect Bounds { get; private set; }
        internal Rect StartRect { get; private set; }

        #endregion

        #region Methods

        #region Arrangement

        /// <summary>Builds the graph layout from Start and stacks blocks that share a column.</summary>
        /// <param name="tree">Dialogue tree to lay out for the editor.</param>
        internal void Build(DialogueTree tree)
        {
            Blocks.Clear();
            nodes.Clear();
            columns.Clear();
            pending.Clear();
            heights.Clear();
            foreach (DialogueNode block in tree.Nodes)
                if (block != null && !string.IsNullOrEmpty(block.Id))
                    nodes[block.Id] = block;
            if (!string.IsNullOrEmpty(tree.Start) && nodes.ContainsKey(tree.Start))
            {
                columns[tree.Start] = 0;
                pending.Enqueue(tree.Start);
            }
            // Visit each linked block once so looping links keep their original column.
            while (pending.Count > 0)
            {
                string id = pending.Dequeue();
                DialogueNode block = nodes[id];
                if (block.End)
                    continue;
                if (block.Entries != null)
                    foreach (DialogueRow row in block.Entries)
                        PlaceAfter(row?.Next, id);
                if (block.Interruptions != null)
                    foreach (DialogueInterruptionLink link in block.Interruptions)
                        if (!string.IsNullOrEmpty(link?.Target) && nodes.TryGetValue(link.Target, out DialogueNode target)
                            && !target.IsGlobalInterruption)
                            PlaceAfter(link.Target, id);
            }
            StartRect = new Rect(tree.HasStartPosition ? tree.StartPosition : new Vector2(18f, 40f), new Vector2(90f, 32f));
            Bounds = StartRect;
            // Dragged blocks keep their saved positions.
            foreach (DialogueNode block in tree.Nodes)
            {
                if (block == null || string.IsNullOrEmpty(block.Id))
                    continue;
                int column = columns.TryGetValue(block.Id, out int depth) ? depth : 0;
                float top = heights.TryGetValue(column, out float previous) ? previous : 40f;
                float height = block.End ? 56f : 88f + (block.Entries?.Length ?? 0) * RowHeight;
                Rect rect = new Rect(150f + column * 410f, top, Width, height);
                if (block.HasPosition)
                    rect.position = block.Position;
                Blocks[block.Id] = rect;
                heights[column] = rect.yMax + 70f;
                Bounds = Rect.MinMaxRect(Mathf.Min(Bounds.xMin, rect.xMin), Mathf.Min(Bounds.yMin, rect.yMin),
                    Mathf.Max(Bounds.xMax, rect.xMax), Mathf.Max(Bounds.yMax, rect.yMax));
            }
        }

        /// <summary>Assigns an unplaced destination to the column after its source.</summary>
        /// <param name="target">ID of a linked destination.</param>
        /// <param name="source">ID of the block already placed.</param>
        private void PlaceAfter(string target, string source)
        {
            if (string.IsNullOrEmpty(target) || !nodes.ContainsKey(target) || columns.ContainsKey(target))
                return;
            columns[target] = columns[source] + 1;
            pending.Enqueue(target);
        }

        /// <summary>Places the normal input or the alternative interruption input.</summary>
        /// <param name="block">Block rectangle.</param>
        /// <param name="interruption">Whether the link enters the interruption pin.</param>
        /// <returns>Pin center in graph coordinates.</returns>
        internal static Vector2 Input(Rect block, bool interruption) => new Vector2(block.xMin, block.yMin + (interruption ? 43f : 20f));

        /// <summary>Places the block-level interruption output in its header.</summary>
        /// <param name="block">Block rectangle.</param>
        /// <returns>Pin center in graph coordinates.</returns>
        internal static Vector2 InterruptionOutput(Rect block) => new Vector2(block.xMax, block.yMin + 20f);

        /// <summary>Places the output pin on the Start marker.</summary>
        /// <param name="start">Start marker rectangle.</param>
        /// <returns>Pin center in graph coordinates.</returns>
        internal static Vector2 StartOutput(Rect start) => new Vector2(start.xMax, start.center.y);

        /// <summary>Places the output for an entry or a return on an interruption.</summary>
        /// <param name="block">Block rectangle.</param>
        /// <param name="index">Index of the entry.</param>
        /// <returns>Pin center in graph coordinates.</returns>
        internal static Vector2 Output(Rect block, int index) => new Vector2(block.xMax, Row(block, index).center.y);

        /// <summary>Places a row inside its block before zoom is applied.</summary>
        /// <param name="block">Parent block rectangle.</param>
        /// <param name="index">Zero-based entry position.</param>
        /// <returns>Row bounds in graph coordinates.</returns>
        internal static Rect Row(Rect block, int index)
        {
            return new Rect(block.x + 24f, block.y + 50f + index * RowHeight, block.width - 36f, RowHeight - 8f);
        }

        #endregion

        #endregion
    }
}

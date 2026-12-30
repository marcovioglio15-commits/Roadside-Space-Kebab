using System;
using System.Collections.Generic;
using CatOnASkateboard.StudioColors.Editor;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.TweeningStudio.Editor
{
    /// <summary>Draws the track selector and browsing menus for the preview hierarchy.</summary>
    internal static class TweenTrackControls
    {
        #region Methods

        /// <summary>Lists one item per animated target, using its position track when one exists.</summary>
        /// <param name="window">Open tween editor receiving the selection.</param>
        /// <param name="trackIndex">Current selection.</param>
        internal static void Draw(TweenStudioWindow window, int trackIndex)
        {
            TweenTrack[] tracks = window.Draft.Tracks;
            if (tracks == null)
                return;
            List<int> targets = new List<int>();
            Dictionary<string, int> bySlot = new Dictionary<string, int>(StringComparer.Ordinal);
            for (int index = 0; index < tracks.Length; index++)
            {
                TweenTrack track = tracks[index];
                if (track == null)
                    continue;
                string slot = track.Slot ?? string.Empty;
                if (bySlot.TryGetValue(slot, out int item))
                {
                    if (tracks[targets[item]].Channel != TweenChannel.Position && track.Channel == TweenChannel.Position)
                        targets[item] = index;
                    continue;
                }
                bySlot.Add(slot, targets.Count);
                targets.Add(index);
            }
            if (targets.Count == 0)
                return;
            int current = targets.IndexOf(trackIndex);
            if (current < 0)
            {
                window.SelectTrack(targets[0]);
                current = 0;
            }
            string[] names = new string[targets.Count];
            for (int index = 0; index < names.Length; index++)
                names[index] = TargetName(TargetLabel(tracks[targets[index]].Slot));
            int picked = StudioFieldGUI.Popup(new GUIContent("Track", TargetLabel(tracks[targets[current]].Slot)), current, names);
            if (picked >= 0 && picked != current)
                window.SelectTrack(targets[picked]);
        }

        /// <summary>Opens the hierarchy pickers for adding a track or changing its binding.</summary>
        /// <param name="window">Open tween editor receiving the action.</param>
        /// <param name="root">Animated preview hierarchy.</param>
        /// <param name="trackIndex">Index of the current target.</param>
        internal static void DrawActions(TweenStudioWindow window, Transform root, int trackIndex)
        {
            using EditorGUILayout.HorizontalScope row = new EditorGUILayout.HorizontalScope();
            if (EditorGUILayout.DropdownButton(new GUIContent("Add Track", "Animate another object in the preview hierarchy."), FocusType.Passive))
                ShowTrackTargets(window, root, null, trackIndex);
            if (window.Track != null && EditorGUILayout.DropdownButton(new GUIContent("Change Binding",
                "Choose a different object for the selected track."), FocusType.Passive))
                ShowTrackTargets(window, root, window.Track, trackIndex);
        }

        /// <summary>Lets a track choose its target from the same hierarchical menu used by Objects Logic Studio.</summary>
        /// <param name="window">Open tween editor receiving the selection.</param>
        /// <param name="root">Animated preview hierarchy.</param>
        /// <param name="track">Track to retarget, or null to create one.</param>
        /// <param name="index">Current selection when the menu opened.</param>
        private static void ShowTrackTargets(TweenStudioWindow window, Transform root, TweenTrack track, int index)
        {
            TweenPreset expected = window.Draft;
            GenericMenu menu = new GenericMenu();
            string selected = track != null ? TweenPreset.HierarchyPath(track.Slot) : null;
            if (root != null)
                StudioHierarchyMenu.AddPaths(menu, root, string.Empty, selected,
                    relative => Choose(TweenPreset.HierarchySlot(relative)),
                    target => Available(TweenPreset.HierarchySlot(AnimationUtility.CalculateTransformPath(target, root))));
            else if (Available(TweenPreset.Root))
                menu.AddItem(new GUIContent("Root"), selected == string.Empty, () => Choose(TweenPreset.Root));
            if (menu.GetItemCount() == 0)
                menu.AddDisabledItem(new GUIContent("All hierarchy targets have a track"));
            menu.ShowAsContext();

            bool Available(string slot) => track?.Slot == slot || !Array.Exists(expected.Tracks, other => other?.Slot == slot);

            void Choose(string slot)
            {
                if (window == null || window.Draft != expected)
                    return;
                if (track == null)
                    window.AddTrack(slot);
                else
                    window.SetTrackTarget(index, slot);
            }
        }

        /// <summary>Formats a binding for the editor using its relative path.</summary>
        /// <param name="slot">Saved track binding.</param>
        /// <returns>Caption for the track selector.</returns>
        private static string TargetLabel(string slot) => string.IsNullOrEmpty(slot) ? "Unbound" : TweenPreset.HierarchyPath(slot) is { Length: > 0 } path
            ? path : slot;

        /// <summary>Shows the target name in narrow controls and leaves the full path for the tooltip.</summary>
        /// <param name="path">Binding caption or relative hierarchy path.</param>
        /// <returns>Last part of the path.</returns>
        private static string TargetName(string path) => path.Substring(path.LastIndexOf('/') + 1);

        #endregion
    }
}

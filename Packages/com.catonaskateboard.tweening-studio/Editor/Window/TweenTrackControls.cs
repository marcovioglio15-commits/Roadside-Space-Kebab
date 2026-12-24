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

        /// <summary>Shows track selection and target assignment next to the primary spline controls.</summary>
        /// <param name="window">Open tween editor receiving the selection.</param>
        /// <param name="root">Animated preview hierarchy.</param>
        /// <param name="trackIndex">Current selection.</param>
        internal static void Draw(TweenStudioWindow window, Transform root, int trackIndex)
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
            foreach (int index in targets)
            {
                string path = TargetLabel(tracks[index].Slot);
                Rect row = EditorGUILayout.GetControlRect(false);
                if (GUI.Toggle(row, index == trackIndex, new GUIContent(TargetName(path), path), EditorStyles.miniButton) && index != trackIndex)
                    window.SelectTrack(trackIndex = index);
            }
            if (targets.Count > 0 && !targets.Contains(trackIndex))
                window.SelectTrack(trackIndex = targets[0]);
            if (EditorGUILayout.DropdownButton(new GUIContent("Add Track", "Choose another object in the animated hierarchy."), FocusType.Passive))
                ShowTrackTargets(window, root, null, trackIndex);
            if (window.Track != null)
            {
                string path = TargetLabel(window.Track.Slot);
                Rect row = EditorGUILayout.GetControlRect(false);
                if (EditorGUI.DropdownButton(row, new GUIContent("Target   " + TargetName(path), path
                    + "\nChoose Root or a descendant of the animated prefab."), FocusType.Passive))
                    ShowTrackTargets(window, root, window.Track, trackIndex);
            }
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

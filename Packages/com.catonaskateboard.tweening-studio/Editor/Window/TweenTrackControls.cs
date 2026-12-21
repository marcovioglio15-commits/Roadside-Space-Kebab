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
            using (new EditorGUILayout.HorizontalScope())
            {
                if (targets.Count > 0)
                {
                    GUIContent[] labels = new GUIContent[targets.Count];
                    for (int index = 0; index < labels.Length; index++)
                        labels[index] = new GUIContent(TargetLabel(tracks[targets[index]].Slot));
                    int selected = Mathf.Max(0, targets.IndexOf(trackIndex));
                    int next = targets[EditorGUILayout.Popup(selected, labels)];
                    if (next != trackIndex)
                        window.SelectTrack(trackIndex = next);
                }
                if (EditorGUILayout.DropdownButton(new GUIContent("Add Track", "Choose another object in the animated hierarchy."),
                    FocusType.Passive, GUILayout.Width(84f)))
                    ShowTrackTargets(window, root, null, trackIndex);
            }
            if (window.Track != null && EditorGUILayout.DropdownButton(new GUIContent("Target   " + TargetLabel(window.Track.Slot),
                "Choose Root or a descendant of the animated prefab."), FocusType.Passive))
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

        #endregion
    }
}

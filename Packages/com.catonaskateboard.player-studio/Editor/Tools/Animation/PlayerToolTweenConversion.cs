using System.Collections.Generic;
using CatOnASkateboard.TweeningStudio;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.PlayerStudio.Editor
{
    /// <summary>Copies compatible tool tracks to a Tween Studio asset for review.</summary>
    internal static class PlayerToolTweenConversion
    {
        #region Methods

        /// <summary>Creates a separate Tween Preset after verifying that it can match the old track.</summary>
        /// <param name="source">Tool animation to copy.</param>
        internal static void Create(PlayerToolAnimationPreset source)
        {
            if (!TryCopy(source, out TweenTrack[] tracks, out string warning))
            {
                EditorUtility.DisplayDialog("Create Tween Preset", warning, "OK");
                return;
            }
            string path = EditorUtility.SaveFilePanelInProject("Create Tween Preset", source.name + " Tween", "asset", "Choose where to save the converted tween.");
            if (string.IsNullOrEmpty(path))
                return;
            TweenPreset tween = ScriptableObject.CreateInstance<TweenPreset>();
            tween.Duration = source.Duration;
            tween.Tracks = tracks;
            if (!tween.TryValidate(out warning))
            {
                Object.DestroyImmediate(tween);
                EditorUtility.DisplayDialog("Create Tween Preset", warning, "OK");
                return;
            }
            AssetDatabase.CreateAsset(tween, AssetDatabase.GenerateUniqueAssetPath(path));
            AssetDatabase.SaveAssetIfDirty(tween);
            Selection.activeObject = tween;
            EditorGUIUtility.PingObject(tween);
        }

        /// <summary>Splits each compatible tool track into position, rotation and scale.</summary>
        /// <param name="source">Legacy tool animation.</param>
        /// <param name="tracks">Tracks reproducing the source's smooth interpolation.</param>
        /// <param name="warning">Reason the original animation needs manual conversion.</param>
        /// <returns>True when the preset can preserve the original samples.</returns>
        internal static bool TryCopy(PlayerToolAnimationPreset source, out TweenTrack[] tracks, out string warning)
        {
            tracks = System.Array.Empty<TweenTrack>();
            if (!source.TryValidate(out warning))
                return false;
            List<TweenTrack> results = new List<TweenTrack>();
            foreach (PlayerToolTrack track in source.Tracks)
            {
                if (track.Keys.Length == 0)
                    continue;
                if (!track.RelativeToStart && track.Keys[0].Time > 0f)
                {
                    warning = "This clip blends from a pose captured at playback time. Add a time-zero key if you can use a fixed start pose.";
                    return false;
                }
                bool authored = false;
                bool shortest = false;
                foreach (PlayerToolKey key in track.Keys)
                {
                    if (key.Time == 0f)
                        continue;
                    switch (key.RotationDirection)
                    {
                        case TransformRotationDirection.AsAuthored:
                            authored = true;
                            break;
                        case TransformRotationDirection.Shortest:
                            shortest = true;
                            break;
                        default:
                            warning = "This clip contains a forced turn. Set the direction and angles in an Euler tween to preserve it.";
                            return false;
                    }
                }
                if (authored && (shortest || track.RelativeToStart))
                {
                    warning = "This track mixes rotation rules or composes an authored turn with a captured pose.";
                    return false;
                }
                foreach (TweenChannel channel in new[] { TweenChannel.Position, TweenChannel.Rotation, TweenChannel.Scale })
                {
                    List<TweenKey> keys = new List<TweenKey>();
                    if (track.Keys[0].Time > 0f)
                        keys.Add(Key(0f, PlayerToolPose.Identity, channel));
                    foreach (PlayerToolKey key in track.Keys)
                        keys.Add(Key(key.Time, key.Pose, channel));
                    results.Add(new TweenTrack
                    {
                        Slot = TweenPreset.HierarchySlot(track.Path),
                        Channel = channel,
                        Space = track.Space == PlayerToolSpace.World && channel != TweenChannel.Scale ? TweenSpace.World : TweenSpace.Local,
                        Relative = track.RelativeToStart,
                        Rotation = authored && channel == TweenChannel.Rotation ? TweenRotation.Euler : TweenRotation.Quaternion,
                        Keys = keys.ToArray()
                    });
                }
            }
            tracks = results.ToArray();
            warning = "The source has no keys to copy.";
            return tracks.Length > 0;
        }

        /// <summary>Converts one value to a smooth tween key.</summary>
        /// <param name="time">Time from the start of the clip.</param>
        /// <param name="pose">Legacy tool pose.</param>
        /// <param name="channel">Value extracted from the pose.</param>
        /// <returns>Key with zero endpoint tangents for the original smoothstep.</returns>
        private static TweenKey Key(float time, PlayerToolPose pose, TweenChannel channel)
        {
            return new TweenKey
            {
                Time = time,
                Value = channel == TweenChannel.Position ? pose.Position : channel == TweenChannel.Rotation ? pose.Rotation : pose.Scale,
                Interpolation = TweenInterpolation.Cubic
            };
        }

        #endregion
    }
}

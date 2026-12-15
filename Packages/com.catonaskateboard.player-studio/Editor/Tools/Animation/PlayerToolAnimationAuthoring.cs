using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.PlayerStudio.Editor
{
    /// <summary>Creates starter clips for horizontal or vertical arm sway while idle.</summary>
    internal static class PlayerToolAnimationAuthoring
    {
        #region Methods

        #region Creation

        /// <summary>Saves a two-second idle that sways around the arm's starting pose.</summary>
        /// <param name="horizontal">True to move side to side. False to move up and down.</param>
        /// <returns>Saved animation, or null when the save dialog is cancelled.</returns>
        internal static PlayerToolAnimationPreset CreateIdle(bool horizontal)
        {
            PlayerToolAnimationPreset animation = PlayerToolsAuthoring.Create<PlayerToolAnimationPreset>(horizontal ? "Arm Horizontal Idle" : "Arm Vertical Idle");
            if (animation == null)
                return null;
            Undo.RecordObject(animation, "Configure Arm Idle");
            animation.Duration = 2f;
            PlayerToolKey[] keys = new PlayerToolKey[5];
            // Start and end at zero offset so the clip can loop without a jump.
            for (int index = 0; index < keys.Length; index++)
            {
                PlayerToolPose pose = PlayerToolPose.Identity;
                pose.Position = (horizontal ? Vector3.right : Vector3.up) * (index switch { 1 => 0.015f, 3 => -0.015f, _ => 0f });
                keys[index] = new PlayerToolKey { Time = index * 0.5f, Pose = pose };
            }
            animation.Tracks = new[] { new PlayerToolTrack { RelativeToStart = true, Keys = keys } };
            EditorUtility.SetDirty(animation);
            AssetDatabase.SaveAssetIfDirty(animation);
            return animation;
        }

        #endregion

        #endregion
    }
}

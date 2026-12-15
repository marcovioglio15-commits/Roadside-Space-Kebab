using System.Collections.Generic;
using UnityEngine;

namespace CatOnASkateboard.PlayerStudio
{
    /// <summary>Loops idle arm motion and adds rotation lag to idle or action poses.</summary>
    internal sealed class PlayerToolIdleMotion
    {
        #region State

        private readonly Transform arm;
        private readonly PlayerToolAnimationRun idle;
        private readonly PlayerToolArmRotation rotation;
        private float elapsed;

        #endregion

        #region Methods

        #region Binding

        /// <summary>Finds the tool arm and binds the enabled idle and rotation follow settings.</summary>
        /// <param name="settings">Enabled arm configuration.</param>
        /// <param name="root">Tools hierarchy root.</param>
        internal PlayerToolIdleMotion(PlayerToolArmSettings settings, Transform root)
        {
            arm = PlayerHierarchy.Resolve(root, settings.Path);
            idle = new PlayerToolAnimationRun(settings.IdleEnabled ? settings.Idle : null, arm);
            rotation = settings.SmoothRotation ? new PlayerToolArmRotation(arm, settings) : null;
        }

        /// <summary>Checks which arm transforms can move and adds them to the restore list.</summary>
        /// <param name="moved">Transforms that will be restored when Tools stops.</param>
        /// <param name="player">Player root that Tools leaves in place.</param>
        /// <param name="view">Camera that must stay outside the smoothed arm.</param>
        /// <returns>True when the arm and all enabled idle targets exist.</returns>
        internal bool CollectTargets(HashSet<Transform> moved, Transform player, Transform view)
        {
            // Keep the camera outside the smoothed branch so arm lag cannot move the view.
            if (arm == null || arm == player || rotation != null && view != null && view.IsChildOf(arm)
                || !idle.CollectTargets(moved, player))
                return false;
            if (rotation != null)
                moved.Add(arm);
            return true;
        }

        #endregion

        #region Playback

        /// <summary>Restores the original pose before the next idle, action, or switch update.</summary>
        internal void Restore()
        {
            rotation?.Restore();
            idle.Restore();
        }

        /// <summary>Adds parent rotation lag after idle or action tracks set the pose.</summary>
        /// <param name="delta">Scaled frame duration.</param>
        internal void SampleRotation(float delta)
        {
            rotation?.Sample(delta);
        }

        /// <summary>Loops the idle tracks while the arm is available for idle motion.</summary>
        /// <param name="delta">Scaled seconds spent idle.</param>
        internal void Sample(float delta)
        {
            if (idle.Duration <= 0f)
                return;
            // Read the current base pose before applying the next relative idle offset.
            elapsed = Mathf.Repeat(elapsed + delta, idle.Duration);
            idle.Begin();
            idle.Sample(elapsed);
        }

        #endregion

        #endregion
    }
}

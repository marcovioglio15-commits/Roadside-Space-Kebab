using System;
using System.Collections.Generic;
using UnityEngine;

namespace CatOnASkateboard.PlayerStudio
{
    /// <summary>Plays a tool use animation or a sequence of reload clips.</summary>
    internal sealed class PlayerToolActionRun
    {
        #region State

        private readonly PlayerToolAnimationRun use;
        private readonly PlayerToolAnimationRun[] reload;
        private int step = -1;
        private float elapsed;
        private bool reloading;

        #endregion

        #region Properties

        /// <summary>Whether use or reload is still playing.</summary>
        internal bool IsBusy => step >= 0;
        /// <summary>Whether the active playback is the reload combo.</summary>
        internal bool IsReloading => IsBusy && reloading;

        #endregion

        #region Methods

        #region Binding

        /// <summary>Prepares the use clip and the enabled reload clips for the tool.</summary>
        /// <param name="tool">Tool supplying use and reload presets.</param>
        /// <param name="root">Hierarchy root selected by Tools.</param>
        internal PlayerToolActionRun(PlayerTool tool, Transform root)
        {
            use = new PlayerToolAnimationRun(tool.UseAnimation, root);
            reload = tool.ReloadEnabled ? new PlayerToolAnimationRun[tool.ReloadCombo.Length] : Array.Empty<PlayerToolAnimationRun>();
            for (int index = 0; index < reload.Length; index++)
                reload[index] = new PlayerToolAnimationRun(tool.ReloadCombo[index], root);
        }

        /// <summary>Checks that every use and reload track has a valid target to move and restore.</summary>
        /// <param name="moved">Unique moved transforms shared with the switch and arm modules.</param>
        /// <param name="player">Protected player root.</param>
        /// <returns>True when all action targets exist and are visual children.</returns>
        internal bool CollectTargets(HashSet<Transform> moved, Transform player)
        {
            if (!use.CollectTargets(moved, player))
                return false;
            foreach (PlayerToolAnimationRun animation in reload)
                if (!animation.CollectTargets(moved, player))
                    return false;
            return true;
        }

        #endregion

        #region Playback

        /// <summary>Starts use or the first reload clip from the current clean pose.</summary>
        /// <param name="reloadRequested">True for the ordered reload combo, false for use.</param>
        internal void Begin(bool reloadRequested)
        {
            reloading = reloadRequested;
            step = 0;
            elapsed = 0f;
            Current().Begin();
            Advance(0f);
        }

        /// <summary>Advances the active clip and uses any leftover frame time for the next reload clip.</summary>
        /// <param name="delta">Scaled seconds available this frame.</param>
        internal void Advance(float delta)
        {
            // Finish completed clips in order, even when several end in the same frame.
            while (IsBusy)
            {
                PlayerToolAnimationRun animation = Current();
                float consumed = Mathf.Min(delta, Mathf.Max(0f, animation.Duration - elapsed));
                elapsed += consumed;
                delta -= consumed;
                animation.Sample(elapsed);
                if (elapsed < animation.Duration)
                    return;
                if (!reloading || step + 1 == reload.Length)
                {
                    Stop();
                    return;
                }
                step++;
                elapsed = 0f;
                Current().Begin();
            }
        }

        /// <summary>Restores the tool pose from before use or reload.</summary>
        internal void Stop()
        {
            // Restore later clips first because they can share targets with earlier clips.
            if (reloading)
                for (int index = step; index >= 0; index--)
                    reload[index].Restore();
            else
                use.Restore();
            step = -1;
        }

        /// <summary>Gets the use clip or current reload clip.</summary>
        /// <returns>The active use or reload step.</returns>
        private PlayerToolAnimationRun Current()
        {
            return reloading ? reload[step] : use;
        }

        #endregion

        #endregion
    }
}

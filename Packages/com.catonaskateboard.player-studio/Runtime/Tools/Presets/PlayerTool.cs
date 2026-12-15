using System;
using UnityEngine;

namespace CatOnASkateboard.PlayerStudio
{
    /// <summary>Identifies a tool and stores its animations, use timing, and optional firing and reload settings.</summary>
    [CreateAssetMenu(fileName = "Player Tool", menuName = "Player Studio/Tool")]
    public sealed class PlayerTool : ScriptableObject
    {
        #region Fields

        [Header("Tool")]
        [Tooltip("Tool name shown in Player Studio and tool pickers.")]
        public string DisplayName = "Tool";
        [Tooltip("Optional animation played after this tool reaches its active slot.")]
        public PlayerToolAnimationPreset SwitchIn;
        [Tooltip("Optional animation played before this tool leaves its active slot.")]
        public PlayerToolAnimationPreset SwitchOut;

        [Header("Use")]
        [Tooltip("Optional animation played when the active tool is used.")]
        public PlayerToolAnimationPreset UseAnimation;
        [Tooltip("Minimum scaled time between accepted uses.")]
        [Range(0f, 5f)]
        public float UseInterval = 0.15f;

        [Header("Weapon")]
        [Tooltip("Enable weapon settings and firing for this tool.")]
        public bool IsWeapon;
        [Tooltip("Let projectile hits activate interactions that accept this tool.")]
        public bool InteractOnBulletImpact;
        [Tooltip("Choose how this weapon fires, aims and shows effects.")]
        public PlayerToolWeaponSettings Weapon = new PlayerToolWeaponSettings();

        [Header("Reload")]
        [Tooltip("Enable the reload sequence. The magazine refills when it finishes.")]
        public bool ReloadEnabled;
        [Tooltip("Reload after each use. With a limited magazine, wait until it is empty.")]
        public bool AutoReload;
        [Tooltip("Use a separate, limited magazine for each player.")]
        public bool LimitedMagazine;
        [Tooltip("Ammo in a full magazine. Each fired shot uses one round.")]
        [Range(1, 999)]
        public int MagazineSize = 6;
        [Tooltip("Reload clips in playback order. Targets use paths below Hierarchy Root.")]
        public PlayerToolAnimationPreset[] ReloadCombo = Array.Empty<PlayerToolAnimationPreset>();

        #endregion

        #region Properties

        /// <summary>Whether the shot sends interaction input on a cursor hit or projectile impact.</summary>
        public bool UsesImpactInteractions => IsWeapon && (InteractOnBulletImpact || Weapon?.Mode == PlayerToolWeaponMode.CursorInteraction);

        #endregion

        #region Methods

        #region Validation

        /// <summary>Checks the active tool, switch, shot, and reload settings.</summary>
        /// <param name="switching">Whether this player allows switch animations.</param>
        /// <param name="warning">Receives the first invalid behavior.</param>
        /// <returns>True when this tool can be bound for the selected player mode.</returns>
        public bool TryValidate(bool switching, out string warning)
        {
            if (!TryValidateAdditional(out warning))
                return false;
            warning = "Use a finite, non-negative use interval.";
            if (!float.IsFinite(UseInterval) || UseInterval < 0f)
                return false;
            if (switching && (SwitchIn != null && !SwitchIn.TryValidate(out warning)
                || SwitchOut != null && !SwitchOut.TryValidate(out warning))
                || IsWeapon && (Weapon == null || !Weapon.TryValidate(out warning)))
                return false;
            warning = "A limited weapon magazine requires Reload Enabled and a size from 1 to 999.";
            if (IsWeapon && LimitedMagazine && (!ReloadEnabled || MagazineSize < 1 || MagazineSize > 999))
                return false;
            if (ReloadEnabled)
            {
                // An enabled reload needs a complete sequence before it can refill ammunition.
                warning = "An enabled reload combo requires at least one assigned animation step.";
                if (ReloadCombo == null || ReloadCombo.Length == 0)
                    return false;
                foreach (PlayerToolAnimationPreset step in ReloadCombo)
                    if (step == null || !step.TryValidate(out warning))
                        return false;
            }
            warning = string.Empty;
            return true;
        }

        /// <summary>Checks the tool name and use clip shared by additional tools.</summary>
        /// <param name="warning">Explains a missing name or invalid clip.</param>
        /// <returns>True when the name and optional use clip are usable.</returns>
        public bool TryValidateAdditional(out string warning)
        {
            warning = string.Empty;
            if (string.IsNullOrWhiteSpace(DisplayName))
            {
                warning = "Enter a tool name.";
                return false;
            }
            return UseAnimation == null || UseAnimation.TryValidate(out warning);
        }

        /// <summary>Reports tool setup problems after an Inspector edit.</summary>
        private void OnValidate()
        {
            if (!TryValidate(false, out string warning))
                Debug.LogWarning(warning, this);
        }

        #endregion

        #endregion
    }
}

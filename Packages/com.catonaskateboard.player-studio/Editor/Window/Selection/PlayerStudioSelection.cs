using System;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.PlayerStudio.Editor
{
    /// <summary>Keeps the master and Body drafts tied to the presets that opened them.</summary>
    [Serializable]
    internal sealed class PlayerStudioSelection
    {
        #region Serialized State

        [Header("Source")]
        [Tooltip("Chooses a Body directly or reads it from a master preset.")]
        [SerializeField]
        private PlayerStudioSourceMode mode = PlayerStudioSourceMode.Master;

        [Tooltip("Master that opened the Body draft. Apply checks that its Body slot still matches.")]
        [SerializeField]
        private PlayerMasterPreset master;

        [Tooltip("Pending module slot assignments for the selected master.")]
        [SerializeField]
        private PlayerMasterEditSession masterSession = new PlayerMasterEditSession();

        #endregion

        #region Properties

        /// <summary>How the Body was selected.</summary>
        public PlayerStudioSourceMode Mode => mode;

        /// <summary>Selected master, or null when editing a Body directly.</summary>
        public PlayerMasterPreset Master => master;

        /// <summary>Draft for the master's module slots.</summary>
        public PlayerMasterEditSession MasterSession => masterSession;

        #endregion

        #region Methods

        #region Selection

        /// <summary>Switches sources after the Body draft accepts the new preset.</summary>
        /// <param name="newMode">Whether to open a Body or a master.</param>
        /// <param name="newMaster">Master to open in Master mode.</param>
        /// <param name="newBody">Body to open in Body mode.</param>
        /// <param name="session">Body draft that must accept the new source.</param>
        /// <param name="warning">Receives the reason the source could not change.</param>
        /// <returns>True when the selected presets have been loaded.</returns>
        public bool TrySelect(PlayerStudioSourceMode newMode, PlayerMasterPreset newMaster, PlayerBodyPreset newBody, PlayerBodyEditSession session, out string warning)
        {
            // Require Apply or Discard when either draft has edits.
            warning = string.Empty;
            if (HasChanges(session))
            {
                warning = "Apply or discard the current draft before changing the source.";
                return false;
            }

            // Find the Body preset. Keep its saved dimensions available to edit even if invalid.
            switch (newMode)
            {
                case PlayerStudioSourceMode.Body:
                    newMaster = null;
                    break;
                case PlayerStudioSourceMode.Master:
                    if (newMaster != null && !EditorUtility.IsPersistent(newMaster))
                    {
                        warning = "Select a master saved in the Project window.";
                        return false;
                    }

                    newBody = newMaster != null ? newMaster.BodyPreset : null;
                    break;
                default:
                    warning = "Select a supported editing source.";
                    return false;
            }

            // Let the Body session check its new source before changing the selection.
            if (!session.TryOpen(newBody, out warning))
                return false;

            mode = newMode;
            master = newMaster;
            masterSession.Open(master);
            return true;
        }

        /// <summary>Checks for pending Body dimensions or master slot assignments.</summary>
        /// <param name="session">Body draft for this selection.</param>
        /// <returns>True when either draft has edits.</returns>
        public bool HasChanges(PlayerBodyEditSession session)
        {
            return session.HasChanges || masterSession.HasChanges;
        }

        /// <summary>Checks that the Body draft still points to the selected source.</summary>
        /// <param name="session">Body draft to compare with the current master slot.</param>
        /// <param name="warning">Receives a missing-source or changed-slot warning.</param>
        /// <returns>True when the Body exists and still matches its source.</returns>
        public bool TryValidateTarget(PlayerBodyEditSession session, out string warning)
        {
            // Compare the asset itself. Two Body presets can have the same dimensions.
            warning = string.Empty;
            if (mode == PlayerStudioSourceMode.Master)
            {
                if (master == null)
                    warning = "The master is unavailable. Discard the draft before choosing another source.";
                else if (master.BodyPreset != session.Source)
                    warning = "The master's Body slot changed. Discard to load the Body now assigned.";
            }

            // A deleted or empty preset has no destination for Apply.
            if (warning.Length == 0 && session.Source == null)
                warning = "No Body is available. Assign one in the master Inspector, or select a Body directly.";

            return warning.Length == 0;
        }

        #endregion

        #region Refresh

        /// <summary>Reloads the current preset selection when both drafts are clean.</summary>
        /// <param name="session">Body draft paired with this selection.</param>
        /// <param name="warning">Receives the reason the source could not reload, if any.</param>
        public void Refresh(PlayerBodyEditSession session, out string warning)
        {
            // Keep drafts across changes from focus, Project edits and Undo.
            warning = string.Empty;
            if (!masterSession.HasChanges && masterSession.Source != master)
                masterSession.Open(master);

            if (!HasChanges(session))
                TrySelect(mode, master, session.Source, session, out warning);
        }

        /// <summary>Drops Body and slot edits and reloads the current preset selection.</summary>
        /// <param name="session">Body draft to discard.</param>
        /// <param name="warning">Receives the reason the source could not reload, if any.</param>
        public void Discard(PlayerBodyEditSession session, out string warning)
        {
            // Clear pending edits before following a slot changed outside the window.
            session.Discard();
            masterSession.Discard();
            Refresh(session, out warning);
        }

        #endregion

        #endregion
    }
}

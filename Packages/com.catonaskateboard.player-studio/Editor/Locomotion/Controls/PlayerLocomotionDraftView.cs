using StudioGUI = CatOnASkateboard.StudioColors.Editor.StudioFieldGUI;
using CatOnASkateboard.StudioColors.Editor;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.PlayerStudio.Editor
{
    /// <summary>Edits movement, jump, crouch, and audio in the Player Studio draft.</summary>
    internal static class PlayerLocomotionDraftView
    {
        #region Labels

        private static readonly GUIContent speedLabel = new GUIContent("Speed (m/s)", "Top movement speed at full input.");
        private static readonly GUIContent accelerationLabel = new GUIContent("Acceleration (m/s²)", "How quickly speed and direction follow input.");
        private static readonly GUIContent decelerationLabel = new GUIContent("Deceleration (m/s²)", "How quickly the player slows after releasing input.");

        #endregion

        #region Methods

        #region Drawing

        /// <summary>Draws the locomotion draft and records changes for Unity Undo.</summary>
        /// <param name="session">Draft opened through the current master's Locomotion slot.</param>
        /// <param name="owner">Window that owns the draft and Undo records.</param>
        /// <param name="sections">Saved foldouts for the locomotion groups.</param>
        /// <returns>True when movement, crouch, or audio settings changed.</returns>
        public static bool Draw(PlayerLocomotionEditSession session, Object owner, PlayerStudioSections sections)
        {
            EditorGUI.BeginChangeCheck();
            float speed = session.Speed;
            float acceleration = session.Acceleration;
            float deceleration = session.Deceleration;
            if (sections.Draw("Locomotion.Movement", "Movement"))
                using (new StudioFieldLayout.SectionScope(1))
                {
                    speed = StudioGUI.FloatField<PlayerLocomotionPreset>(speedLabel, speed, "speed");
                    acceleration = StudioGUI.FloatField<PlayerLocomotionPreset>(accelerationLabel, acceleration, "acceleration");
                    deceleration = StudioGUI.FloatField<PlayerLocomotionPreset>(decelerationLabel, deceleration, "deceleration");
                }
            bool useGravity = session.UseGravity;
            float gravityAcceleration = session.GravityAcceleration;
            float terminalSpeed = session.TerminalSpeed;
            float groundSpeed = session.GroundSpeed;
            if (sections.Draw("Locomotion.Gravity", "Gravity"))
                using (new StudioFieldLayout.SectionScope(1))
                    PlayerGravityControls.Draw(ref useGravity, ref gravityAcceleration, ref terminalSpeed, ref groundSpeed);
            bool useJump = session.UseJump;
            float height = session.JumpHeight;
            float bufferTime = session.JumpBufferTime;
            float coyoteTime = session.CoyoteTime;
            if ((useGravity || useJump) && sections.Draw("Locomotion.Jump", "Jump"))
                using (new StudioFieldLayout.SectionScope(1))
                    PlayerJumpControls.Draw(useGravity, ref useJump, ref height, ref bufferTime, ref coyoteTime);
            bool changed = EditorGUI.EndChangeCheck();
            if (changed)
            {
                // Save these fields together so one Undo restores the previous draft values.
                Undo.RecordObject(owner, "Edit Locomotion Draft");
                session.SetDraft(speed, acceleration, deceleration);
                session.SetGravityDraft(useGravity, gravityAcceleration, terminalSpeed, groundSpeed);
                session.SetJumpDraft(useJump, height, bufferTime, coyoteTime);
            }
            bool crouchChanged = PlayerCrouchControls.Draw(owner, sections);
            return PlayerAudioControls.Draw(owner, sections, session.HeadTilt) || crouchChanged || changed;
        }

        #endregion

        #endregion
    }
}

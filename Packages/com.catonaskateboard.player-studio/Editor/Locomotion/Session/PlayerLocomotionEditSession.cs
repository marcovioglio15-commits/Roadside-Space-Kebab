using System;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.PlayerStudio.Editor
{
    /// <summary>Keeps Locomotion edits in Player Studio until Apply writes them to the preset.</summary>
    [Serializable]
    internal sealed class PlayerLocomotionEditSession
    {
        #region Serialized State

        [Header("Source")]
        [Tooltip("Locomotion preset assigned to the selected master preset.")]
        [SerializeField]
        private PlayerLocomotionPreset source;

        [Header("Baseline")]
        [Tooltip("Speed last read from the asset, used to detect outside edits.")]
        [SerializeField]
        private float originalSpeed;

        [Tooltip("Movement acceleration saved when the draft was loaded.")]
        [SerializeField]
        private float originalAcceleration;

        [Tooltip("Movement braking saved when the draft was loaded.")]
        [SerializeField]
        private float originalDeceleration;

        [Header("Draft")]
        [Tooltip("Top movement speed in metres per second.")]
        [SerializeField]
        private float speed;

        [Tooltip("How quickly movement follows held input.")]
        [SerializeField]
        private float acceleration;

        [Tooltip("How quickly movement stops after you release input.")]
        [SerializeField]
        private float deceleration;

        [Header("Gravity Baseline and Draft")]
        [Tooltip("Gravity toggle saved when the draft was loaded.")]
        [SerializeField]
        private bool originalUseGravity;

        [Tooltip("Applies downward gravity through the Character Controller.")]
        [SerializeField]
        private bool useGravity;

        [Tooltip("Downward acceleration saved when the draft was loaded.")]
        [SerializeField]
        private float originalGravityAcceleration;

        [Tooltip("Downward acceleration in metres per second squared. Use a positive value when gravity is on.")]
        [SerializeField]
        private float gravityAcceleration;

        [Tooltip("Fall speed limit saved when the draft was loaded.")]
        [SerializeField]
        private float originalTerminalSpeed;

        [Tooltip("Fall speed limit in metres per second.")]
        [SerializeField]
        private float terminalSpeed;

        [Tooltip("Ground contact speed saved when the draft was loaded.")]
        [SerializeField]
        private float originalGroundSpeed;

        [Tooltip("Downward speed used to keep ground contact. Use a positive value up to Terminal Speed.")]
        [SerializeField]
        private float groundSpeed;

        [Header("Jump Baseline and Draft")]
        [Tooltip("Jump toggle saved when the draft was loaded.")]
        [SerializeField]
        private bool originalUseJump;

        [Tooltip("Enables jumping. Requires gravity and a Jump button action.")]
        [SerializeField]
        private bool useJump;

        [Tooltip("Jump height saved when the draft was loaded.")]
        [SerializeField]
        private float originalJumpHeight;

        [Tooltip("Jump height above takeoff in metres.")]
        [SerializeField]
        private float jumpHeight;

        [Tooltip("Jump buffer saved when the draft was loaded.")]
        [SerializeField]
        private float originalJumpBufferTime;

        [Tooltip("Seconds a jump press can wait for the player to land. Zero turns off the buffer.")]
        [SerializeField]
        private float jumpBufferTime;

        [Tooltip("Coyote time saved when the draft was loaded.")]
        [SerializeField]
        private float originalCoyoteTime;

        [Tooltip("Seconds the player can still jump after walking off an edge.")]
        [SerializeField]
        private float coyoteTime;

        [Header("Crouch Draft")]
        [Tooltip("Pending crouch settings for the selected preset.")]
        [SerializeField]
        private PlayerCrouchSettings crouch = new PlayerCrouchSettings();
        [Tooltip("Crouch settings saved when the draft was loaded.")]
        [SerializeField]
        private string originalCrouch = JsonUtility.ToJson(new PlayerCrouchSettings());

        [Header("Audio Draft")]
        [Tooltip("Pending footstep and collision sound settings.")]
        [SerializeField]
        private PlayerAudioSettings audio = new PlayerAudioSettings();
        [Tooltip("Sound settings saved when the draft was loaded.")]
        [SerializeField]
        private string originalAudio = JsonUtility.ToJson(new PlayerAudioSettings());
        private bool headTilt;

        #endregion

        #region Properties

        /// <summary>Locomotion preset to update on Apply.</summary>
        public PlayerLocomotionPreset Source => source;

        /// <summary>Pending top movement speed in metres per second.</summary>
        public float Speed => speed;

        /// <summary>Pending movement response while input is held.</summary>
        public float Acceleration => acceleration;

        /// <summary>Pending braking rate after input is released.</summary>
        public float Deceleration => deceleration;

        /// <summary>Whether the draft applies downward gravity.</summary>
        public bool UseGravity => useGravity;

        /// <summary>Pending downward acceleration in metres per second squared.</summary>
        public float GravityAcceleration => gravityAcceleration;

        /// <summary>Pending fall speed limit in metres per second.</summary>
        public float TerminalSpeed => terminalSpeed;

        /// <summary>Pending downward speed used to keep ground contact.</summary>
        public float GroundSpeed => groundSpeed;

        /// <summary>Whether the draft enables jumping.</summary>
        public bool UseJump => useJump;

        /// <summary>Pending jump height above takeoff in metres.</summary>
        public float JumpHeight => jumpHeight;

        /// <summary>Seconds a jump press can wait for landing.</summary>
        public float JumpBufferTime => jumpBufferTime;

        /// <summary>Seconds the player can still jump after walking off an edge.</summary>
        public float CoyoteTime => coyoteTime;

        /// <summary>Whether the selected first-person Camera preset uses head tilt.</summary>
        public bool HeadTilt => headTilt;

        /// <summary>Whether movement, crouch or sound differs from the values last loaded.</summary>
        public bool HasChanges => JsonUtility.ToJson(crouch) != originalCrouch || JsonUtility.ToJson(audio) != originalAudio || !speed.Equals(originalSpeed) || !acceleration.Equals(originalAcceleration)
            || !deceleration.Equals(originalDeceleration)
            || !useGravity.Equals(originalUseGravity)
            || !gravityAcceleration.Equals(originalGravityAcceleration)
            || !terminalSpeed.Equals(originalTerminalSpeed)
            || !groundSpeed.Equals(originalGroundSpeed)
            || !useJump.Equals(originalUseJump)
            || !jumpHeight.Equals(originalJumpHeight)
            || !jumpBufferTime.Equals(originalJumpBufferTime)
            || !coyoteTime.Equals(originalCoyoteTime);

        #endregion

        #region Methods

        #region Draft

        /// <summary>Loads the selected master's movement settings when no edits are pending.</summary>
        /// <param name="master">Selected master preset, or null when editing the body directly.</param>
        public void Refresh(PlayerMasterPreset master)
        {
            // Keep pending edits with their original preset when the slot changes.
            if (HasChanges)
                return;

            headTilt = master != null && master.CameraPreset != null && master.CameraPreset.TryGetSettings(out PlayerCameraSettings camera, out _)
                && camera.Mode == PlayerCameraMode.FirstPerson && camera.HeadTilt.Enabled;
            source = master != null ? master.LocomotionPreset : null;
            Discard();
        }

        /// <summary>Stores entered movement values for the Apply check.</summary>
        /// <param name="newSpeed">Top movement speed.</param>
        /// <param name="newAcceleration">Movement response while input is held.</param>
        /// <param name="newDeceleration">Braking rate after input is released.</param>
        public void SetDraft(float newSpeed, float newAcceleration, float newDeceleration)
        {
            speed = newSpeed;
            acceleration = newAcceleration;
            deceleration = newDeceleration;
        }

        /// <summary>Stores the gravity toggle and values, including fields hidden when gravity is off.</summary>
        /// <param name="enabled">Whether gravity should run.</param>
        /// <param name="newAcceleration">Downward acceleration.</param>
        /// <param name="newTerminalSpeed">Fall speed limit.</param>
        /// <param name="newGroundSpeed">Downward speed used to keep ground contact.</param>
        public void SetGravityDraft(bool enabled, float newAcceleration, float newTerminalSpeed, float newGroundSpeed)
        {
            useGravity = enabled;
            gravityAcceleration = newAcceleration;
            terminalSpeed = newTerminalSpeed;
            groundSpeed = newGroundSpeed;
        }

        /// <summary>Stores jump settings in the Locomotion draft.</summary>
        /// <param name="enabled">Whether jumping should run.</param>
        /// <param name="height">Jump height in open space.</param>
        /// <param name="bufferTime">Seconds a press can wait for landing.</param>
        /// <param name="graceTime">Seconds a jump stays available after leaving the ground.</param>
        public void SetJumpDraft(bool enabled, float height, float bufferTime, float graceTime)
        {
            useJump = enabled;
            jumpHeight = height;
            jumpBufferTime = bufferTime;
            coyoteTime = graceTime;
        }

        /// <summary>Checks the draft with the same settings checks used at runtime.</summary>
        /// <param name="warning">Receives the first setting to fix.</param>
        /// <returns>True when all movement, crouch and sound settings pass.</returns>
        public bool TryValidate(out string warning)
        {
            // Check sound and crouch first. Jump needs the checked gravity settings.
            if (!audio.TryValidate(out warning) || !crouch.TryValidate(out warning))
                return false;
            return PlayerGravitySettings.TryCreate(useGravity, gravityAcceleration, terminalSpeed, groundSpeed,
                out PlayerGravitySettings gravity, out warning)
                && PlayerJumpSettings.TryCreate(useJump, jumpHeight, jumpBufferTime, coyoteTime, gravity,
                    out PlayerJumpSettings jump, out warning)
                && PlayerLocomotionSettings.TryCreate(speed, acceleration, deceleration, gravity, jump, out _, out warning);
        }

        /// <summary>Replaces the draft with the preset's current values.</summary>
        public void Discard()
        {
            // Keep invalid saved values visible so they can be corrected in the editor.
            if (source != null)
            {
                using SerializedObject serialized = new SerializedObject(source);
                originalSpeed = serialized.FindProperty("speed").floatValue;
                originalAcceleration = serialized.FindProperty("acceleration").floatValue;
                originalDeceleration = serialized.FindProperty("deceleration").floatValue;
                originalUseGravity = serialized.FindProperty("useGravity").boolValue;
                originalGravityAcceleration = serialized.FindProperty("gravityAcceleration").floatValue;
                originalTerminalSpeed = serialized.FindProperty("terminalSpeed").floatValue;
                originalGroundSpeed = serialized.FindProperty("groundSpeed").floatValue;
                originalUseJump = serialized.FindProperty("useJump").boolValue;
                originalJumpHeight = serialized.FindProperty("jumpHeight").floatValue;
                originalJumpBufferTime = serialized.FindProperty("jumpBufferTime").floatValue;
                originalCoyoteTime = serialized.FindProperty("coyoteTime").floatValue;
            }
            else
            {
                originalSpeed = originalAcceleration = originalDeceleration = 0f;
                originalUseGravity = originalUseJump = false;
                originalJumpHeight = originalJumpBufferTime = originalCoyoteTime = 0f;
                originalGravityAcceleration = originalTerminalSpeed = originalGroundSpeed = 0f;
            }

            // Copy crouch and sound settings so draft edits stay in the window.
            originalCrouch = JsonUtility.ToJson(source != null ? source.Crouch : new PlayerCrouchSettings());
            crouch = JsonUtility.FromJson<PlayerCrouchSettings>(originalCrouch);
            originalAudio = JsonUtility.ToJson(source != null ? source.Audio : new PlayerAudioSettings());
            audio = JsonUtility.FromJson<PlayerAudioSettings>(originalAudio);
            SetDraft(originalSpeed, originalAcceleration, originalDeceleration);
            SetGravityDraft(originalUseGravity, originalGravityAcceleration, originalTerminalSpeed, originalGroundSpeed);
            SetJumpDraft(originalUseJump, originalJumpHeight, originalJumpBufferTime, originalCoyoteTime);
        }

        #endregion

        #region Confirmation

        /// <summary>Prepares Locomotion edits for the same Apply as scene edits.</summary>
        /// <param name="master">Master preset that opened this Locomotion draft.</param>
        /// <param name="changes">Receives pending properties to apply and dispose, if any.</param>
        /// <param name="warning">Receives the first problem with the values, source preset or slot.</param>
        /// <returns>True when the draft passes the checks, including when there are no edits.</returns>
        public bool TryPrepareApply(PlayerMasterPreset master, out SerializedObject changes, out string warning)
        {
            // Apply only in Edit Mode and only to the preset that opened this draft.
            changes = null;
            warning = string.Empty;
            if (EditorApplication.isPlayingOrWillChangePlaymode || master == null || source == null
                || master.LocomotionPreset != source || !EditorUtility.IsPersistent(source))
            {
                warning = "The Locomotion slot is unavailable or changed. Use Discard to reload the current master in Edit mode.";
                return false;
            }

            if (!TryValidate(out warning) || !HasChanges)
                return warning.Length == 0;

            // Check the saved values again before staging the draft for Apply.
            SerializedObject serialized = new SerializedObject(source);
            if (JsonUtility.ToJson(source.Crouch) != originalCrouch || JsonUtility.ToJson(source.Audio) != originalAudio
                || !serialized.FindProperty("speed").floatValue.Equals(originalSpeed)
                || !serialized.FindProperty("acceleration").floatValue.Equals(originalAcceleration)
                || !serialized.FindProperty("deceleration").floatValue.Equals(originalDeceleration)
                || !serialized.FindProperty("useGravity").boolValue.Equals(originalUseGravity)
                || !serialized.FindProperty("gravityAcceleration").floatValue.Equals(originalGravityAcceleration)
                || !serialized.FindProperty("terminalSpeed").floatValue.Equals(originalTerminalSpeed)
                || !serialized.FindProperty("groundSpeed").floatValue.Equals(originalGroundSpeed)
                || !serialized.FindProperty("useJump").boolValue.Equals(originalUseJump)
                || !serialized.FindProperty("jumpHeight").floatValue.Equals(originalJumpHeight)
                || !serialized.FindProperty("jumpBufferTime").floatValue.Equals(originalJumpBufferTime)
                || !serialized.FindProperty("coyoteTime").floatValue.Equals(originalCoyoteTime))
            {
                serialized.Dispose();
                warning = "The Locomotion preset changed outside this session. Discard to reload its current values.";
                return false;
            }

            changes = serialized;
            WriteDraft(changes);
            return true;
        }

        /// <summary>Copies the draft into the pending properties used by Apply or Excel Exchange.</summary>
        /// <param name="destination">Locomotion properties to fill.</param>
        internal void WriteDraft(SerializedObject destination)
        {
            destination.FindProperty("Crouch").boxedValue = JsonUtility.FromJson<PlayerCrouchSettings>(JsonUtility.ToJson(crouch));
            destination.FindProperty("Audio").boxedValue = JsonUtility.FromJson<PlayerAudioSettings>(JsonUtility.ToJson(audio));
            destination.FindProperty("speed").floatValue = speed;
            destination.FindProperty("acceleration").floatValue = acceleration;
            destination.FindProperty("deceleration").floatValue = deceleration;
            destination.FindProperty("useGravity").boolValue = useGravity;
            destination.FindProperty("gravityAcceleration").floatValue = gravityAcceleration;
            destination.FindProperty("terminalSpeed").floatValue = terminalSpeed;
            destination.FindProperty("groundSpeed").floatValue = groundSpeed;
            destination.FindProperty("useJump").boolValue = useJump;
            destination.FindProperty("jumpHeight").floatValue = jumpHeight;
            destination.FindProperty("jumpBufferTime").floatValue = jumpBufferTime;
            destination.FindProperty("coyoteTime").floatValue = coyoteTime;
        }

        /// <summary>Loads Excel Exchange values into the draft and keeps the original values for conflict checks.</summary>
        /// <param name="incoming">Imported Locomotion properties, including values that may need correction.</param>
        internal void ReadDraft(SerializedObject incoming)
        {
            SetDraft(incoming.FindProperty("speed").floatValue, incoming.FindProperty("acceleration").floatValue, incoming.FindProperty("deceleration").floatValue);
            SetGravityDraft(incoming.FindProperty("useGravity").boolValue, incoming.FindProperty("gravityAcceleration").floatValue,
                incoming.FindProperty("terminalSpeed").floatValue, incoming.FindProperty("groundSpeed").floatValue);
            SetJumpDraft(incoming.FindProperty("useJump").boolValue, incoming.FindProperty("jumpHeight").floatValue,
                incoming.FindProperty("jumpBufferTime").floatValue, incoming.FindProperty("coyoteTime").floatValue);
            crouch = (PlayerCrouchSettings)incoming.FindProperty("Crouch").boxedValue;
            audio = (PlayerAudioSettings)incoming.FindProperty("Audio").boxedValue;
        }

        #endregion

        #endregion
    }
}

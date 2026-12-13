using CatOnASkateboard.AudioStudio;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Throws a held object or one piece from a held slice group.</summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(ObjectGrab))]
    [AddComponentMenu("Objects Logic Studio/Object Throw")]
    public sealed class ObjectThrow : ObjectRelease
    {
        #region Serialized Fields

        [Header("Throw")]
        [Tooltip("Sets how hard the object is thrown, where it goes and how it spins.")]
        [SerializeField]
        private ThrowSettings trajectory = new ThrowSettings();

        #endregion

        #region Properties

        /// <summary>Identifies the Throw card in the interaction stack.</summary>
        public override SingleInteractionKind Kind => SingleInteractionKind.Throw;
        /// <summary>Launch settings used after Grab releases the body.</summary>
        public ThrowSettings Trajectory => trajectory;

        #endregion

        #region Methods

        #region Validation

        /// <summary>Checks Grab, release physics and the launch settings.</summary>
        /// <param name="warning">First missing component or invalid setting.</param>
        /// <returns>True if the object can be thrown.</returns>
        protected override bool TryValidateSettings(out string warning)
        {
            if (!base.TryValidateSettings(out warning))
                return false;
            warning = "Throw trajectory settings are missing.";
            return trajectory != null && trajectory.TryValidate(out warning);
        }

        #endregion

        #region Launch

        /// <summary>Releases the held body and applies one throw from the current camera aim.</summary>
        /// <param name="view">Camera that sets launch direction and spin axes.</param>
        internal override void Execute(Transform view)
        {
            Quaternion aim = view.rotation;
            Vector3 direction = trajectory.Direction(aim);
            SliceCarryGroup group = GetComponent<SliceCarryGroup>();
            // Throw one piece when the slice group can keep the others held.
            if (Grab.IsHeld && group != null && group.TryReleasePiece(direction, PhysicsSettings, out Rigidbody piece))
            {
                if (piece.TryGetComponent(out ObjectGrab output))
                    output.RecordThrow();
                Launch(piece, direction, aim, false);
                return;
            }

            // Launch only after the shared release removes the item from the player's hand.
            bool carried = Grab.IsHeld;
            base.Execute(view);
            if (!carried || Grab.IsHeld)
                return;
            Grab.RecordThrow();
            Launch(Grab.Body, direction, aim, group != null);
        }

        /// <summary>Applies the launch, spin and optional sound to the released body.</summary>
        /// <param name="body">Body after the release settings have set its mass and constraints.</param>
        /// <param name="direction">Normalized throw direction in world space.</param>
        /// <param name="aim">Camera rotation used to orient spin.</param>
        /// <param name="separatingGroup">True if the launch velocity must be available to pieces in this frame.</param>
        private void Launch(Rigidbody body, Vector3 direction, Quaternion aim, bool separatingGroup)
        {
            Vector3 launch = direction * trajectory.Strength;
            bool impulse = trajectory.Mode == ThrowStrengthMode.Impulse;
            // A slice group can split before the next physics step applies queued force.
            if (separatingGroup)
                body.linearVelocity = launch / (impulse ? body.mass : 1f);
            else
                body.AddForce(launch, impulse ? ForceMode.Impulse : ForceMode.VelocityChange);
            body.angularVelocity = aim * trajectory.Spin;
            if (trajectory.Sound)
                StudioAudio.Play("sfx_throw", body.transform);
        }

        #endregion

        #endregion
    }
}

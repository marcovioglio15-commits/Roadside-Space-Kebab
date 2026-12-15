using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Stores the pending settings for one single-interaction card.</summary>
    [Serializable]
    internal sealed class SingleInteractionDraft
    {
        #region Fields

        [Header("Binding")]
        [Tooltip("Name shown on this card.")]
        public string Name = string.Empty;
        [Tooltip("Allow the card to run during Play.")]
        public bool Enabled = true;
        [Tooltip("Button from the player's Input Actions asset. PlayerInput manages its action map.")]
        public InputActionReference Action;
        [Tooltip("Show grab targeting and throw trajectory guides when this object is selected.")]
        public bool DrawGizmos = true;
        [Header("Configuration")]
        [Tooltip("Grab targeting, carry pose and collision settings.")]
        public GrabSettings Grab = new GrabSettings();
        [Tooltip("Rigidbody and surface settings used by Drop or Throw.")]
        public ReleaseSettings Release = new ReleaseSettings();
        [Tooltip("Launch strength, direction and spin for Throw.")]
        public ThrowSettings Throw = new ThrowSettings();

        [Tooltip("Supply, outlets and optional linked container.")]
        public DispenserSettings Dispenser = new DispenserSettings();
        [Tooltip("Accepted items, capacity and how the contents are shown.")]
        public ContainerSettings Container = new ContainerSettings();
        [Tooltip("Start and end poses for Trigger Animation.")]
        public TriggerAnimationSettings TriggerAnimation = new TriggerAnimationSettings();
        [Tooltip("Target filters, launch or pull settings and optional lifetime after ejection.")]
        public EjectSettings Eject = new EjectSettings();

        [Tooltip("Effect prefab and timing for this card's start.")]
        public InteractionVfxSettings VisualEffect = new InteractionVfxSettings();

        [Tooltip("Optional flag change saved on this card.")]
        public InteractionFlagChange FlagChange = new InteractionFlagChange();

        [Tooltip("Tools that can use this card.")]
        public InteractionToolRequirement ToolRequirement = new InteractionToolRequirement();

        #endregion

        #region Methods

        #region Snapshot

        /// <summary>Checks if the card's selected mode needs a button.</summary>
        /// <param name="kind">Type of card being edited.</param>
        /// <returns>True if the tool should show and validate the button.</returns>
        internal bool UsesInput(SingleInteractionKind kind)
        {
            return kind switch
            {
                SingleInteractionKind.Dispenser => Dispenser == null || !Dispenser.ScoopOnly,
                SingleInteractionKind.TriggerAnimation => TriggerAnimation == null || TriggerAnimation.UsesInput,
                _ => true
            };
        }

        /// <summary>Copies the saved card settings so the workspace can edit them before Apply.</summary>
        /// <param name="feature">Card to copy, or null for an empty selection.</param>
        /// <returns>New draft with the relevant settings and asset references.</returns>
        internal static SingleInteractionDraft Capture(ObjectSingleInteraction feature)
        {
            SingleInteractionDraft draft = new SingleInteractionDraft();
            if (feature == null)
                return draft;
            draft.ToolRequirement = ObjectWorkspace.Copy(feature.ToolRequirement);
            draft.FlagChange = ObjectWorkspace.Copy(feature.FlagChange);
            draft.VisualEffect = ObjectWorkspace.Copy(feature.VisualEffect);
            draft.Name = feature.InteractionName;
            draft.Enabled = feature.enabled;
            draft.Action = feature.Action;
            // Copy only the settings used by the selected card.
            switch (feature)
            {
                case ObjectTriggerAnimation animation:
                    draft.TriggerAnimation = ObjectWorkspace.Copy(animation.Settings);
                    break;
                case ObjectEject eject:
                    draft.Eject = ObjectWorkspace.Copy(eject.Settings);
                    break;
                case ObjectDispenser dispenser:
                    draft.Dispenser = ObjectWorkspace.Copy(dispenser.Settings);
                    break;
                case ObjectContainer container:
                    draft.Container = ObjectWorkspace.Copy(container.Settings);
                    break;
                case ObjectGrab grab:
                    draft.Grab = ObjectWorkspace.Copy(grab.Settings);
                    draft.DrawGizmos = grab.DrawGizmos;
                    break;
                case ObjectRelease release:
                    draft.Release = ObjectWorkspace.Copy(release.PhysicsSettings);
                    if (release is ObjectThrow launch)
                        draft.Throw = ObjectWorkspace.Copy(launch.Trajectory);
                    break;
            }
            return draft;
        }

        #endregion

        #region Validation

        /// <summary>Gets the card duration that its visual effect can follow.</summary>
        /// <param name="kind">Type of card being edited.</param>
        /// <returns>Grab transition or animation time, or zero when the effect needs its own time.</returns>
        internal float VfxDuration(SingleInteractionKind kind)
        {
            return kind switch
            {
                SingleInteractionKind.Grab when Grab != null && !Grab.Instant => Grab.TransitionDuration,
                SingleInteractionKind.TriggerAnimation when TriggerAnimation != null => TriggerAnimation.Duration,
                _ => 0f
            };
        }

        /// <summary>Checks the draft settings against the dependencies on the saved object.</summary>
        /// <param name="feature">Applied component that will receive this proposal.</param>
        /// <param name="warning">First dependency, button or setting to fix.</param>
        /// <returns>True if Apply can save the card.</returns>
        internal bool TryValidate(ObjectSingleInteraction feature, out string warning)
        {
            // Drop and Throw still need Grab when their own cards are enabled.
            warning = string.Empty;
            if (!Enabled)
            {
                if (feature is ObjectGrab)
                    foreach (ObjectRelease release in feature.GetComponents<ObjectRelease>())
                        if (release.enabled)
                        {
                            warning = "Disable Drop and Throw before disabling their Grab.";
                            return false;
                        }
                return true;
            }
            warning = "Configure the card's tool requirement, visual effect and flag change.";
            if (ToolRequirement == null || VisualEffect == null || FlagChange == null
                || !ToolRequirement.TryValidate(out warning) || !VisualEffect.TryValidate(VfxDuration(feature.Kind) > 0f, out warning)
                || !FlagChange.TryValidate(feature.gameObject, out warning))
                return false;
            if (UsesInput(feature.Kind) && (Action == null || Action.action is not { type: InputActionType.Button }))
            {
                warning = "Choose a Button action from the player's Input Actions asset.";
                return false;
            }
            switch (feature)
            {
                case ObjectGrab:
                    warning = "Configure Grab settings for this card.";
                    return Grab != null && Grab.TryValidate(out warning) && ObjectGrab.ValidateBody(feature.gameObject, out warning);
                case ObjectTriggerAnimation animation:
                    return animation.TryValidate(TriggerAnimation, out warning);
                case ObjectEject eject:
                    return eject.TryValidate(Eject, out warning, EjectAnimationControls.Resolve(Eject?.AnimationIdentity));
                case ObjectDispenser dispenser:
                    return dispenser.TryValidate(Dispenser, out warning, ToolRequirement);
                case ObjectContainer container:
                    return container.TryValidate(Container, out warning);
            }
            // Release cards share Grab, but they must use different buttons on the same object.
            if (feature.GetComponent<ObjectGrab>() is not ObjectGrab owner || !owner.enabled)
                warning = "Drop and Throw require an enabled Grab on the same object.";
            else if (Release == null || !Release.TryValidate(out warning))
                return false;
            else if (feature is ObjectThrow && (Throw == null || !Throw.TryValidate(out warning)))
                return false;
            else
                foreach (ObjectRelease other in feature.GetComponents<ObjectRelease>())
                    if (other != feature && other.enabled && other.Action != null && other.Action.action != null
                        && other.Action.asset == Action.asset && other.Action.action.id == Action.action.id)
                    {
                        warning = "Assign different actions to Drop and Throw on the same object.";
                        break;
                    }
            return warning.Length == 0;
        }

        #endregion

        #endregion
    }
}

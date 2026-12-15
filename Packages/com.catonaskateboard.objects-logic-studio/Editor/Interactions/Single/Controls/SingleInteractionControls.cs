using StudioGUI = CatOnASkateboard.StudioColors.Editor.StudioFieldGUI;
using CatOnASkateboard.StudioColors.Editor;
using CatOnASkateboard.StudioInput.Editor;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Draws the selected single-interaction card and the settings its mode uses.</summary>
    internal static class SingleInteractionControls
    {
        #region Methods

        #region Form

        /// <summary>Edits the selected card in the workspace draft.</summary>
        /// <param name="data">Serialized workspace containing the card fields.</param>
        /// <param name="state">Workspace that owns the draft and foldouts.</param>
        /// <returns>True if the draw changed a saved draft field.</returns>
        internal static bool Draw(SerializedObject data, ObjectWorkspace state)
        {
            data.Update();
            SerializedProperty draft = data.FindProperty("Single.Draft");
            SerializedProperty requirement = draft.FindPropertyRelative("ToolRequirement");
            if (state.Sections.Draw("Interaction", "Name, enabled state and button for this card.", draft, "Name", "Enabled", "Action"))
            {
                using StudioIndentScope indent = new StudioIndentScope();
                Field(draft, "Name");
                Field(draft, "Enabled");
                if (state.Single.Draft.UsesInput(state.Single.Kind))
                    StudioInputActionMenu.Draw(data, "Single.Draft.Action", "ObjectsLogicStudio.Button", Button);
            }
            if (state.Sections.Draw("Player tool", "Choose which tools can use this interaction.", draft, "ToolRequirement"))
                using (new StudioIndentScope())
                    InteractionToolControls.Draw(requirement);
            switch (state.Single.Kind)
            {
                case SingleInteractionKind.TriggerAnimation:
                    CommandInteractionControls.Animation(draft.FindPropertyRelative("TriggerAnimation"), state.Sections);
                    break;
                case SingleInteractionKind.Eject:
                    CommandInteractionControls.Eject(draft.FindPropertyRelative("Eject"), state.Sections);
                    break;
                case SingleInteractionKind.Dispenser:
                    TransferInteractionControls.Dispenser(draft.FindPropertyRelative("Dispenser"), requirement,
                        draft.FindPropertyRelative("Action").objectReferenceValue as InputActionReference, state.Sections);
                    break;
                case SingleInteractionKind.Container:
                    TransferInteractionControls.Container(draft.FindPropertyRelative("Container"), state.Sections);
                    break;
                case SingleInteractionKind.Grab:
                    DrawGrab(draft.FindPropertyRelative("Grab"), state.Sections);
                    if (state.Sections.Draw("Grab Debug", "Show grab and carry guides in the Scene view.", draft, "DrawGizmos"))
                        using (new StudioIndentScope())
                            Field(draft, "DrawGizmos");
                    break;
                case SingleInteractionKind.Drop:
                case SingleInteractionKind.Throw:
                    DrawRelease(draft.FindPropertyRelative("Release"), state.Sections);
                    if (state.Single.Kind == SingleInteractionKind.Throw)
                        DrawTrajectory(draft.FindPropertyRelative("Throw"), state.Sections);
                    break;
            }
            InteractionFlagControls.Draw(draft.FindPropertyRelative("FlagChange"), state.Sections);
            InteractionVfxControls.Draw(draft.FindPropertyRelative("VisualEffect"), state.Sections, state.Single.Draft.VfxDuration(state.Single.Kind));
            bool changed = data.ApplyModifiedProperties();
            if (changed)
                state.Persist();
            return changed;
        }

        /// <summary>Filters the action menu for Button actions.</summary>
        /// <param name="action">Action from the player's input asset.</param>
        /// <returns>True if the action is a Button.</returns>
        private static bool Button(InputAction action)
        {
            return action.type == InputActionType.Button;
        }

        /// <summary>Draws grab reach, pickup, item sound and carry settings.</summary>
        /// <param name="grab">Grab settings in the draft.</param>
        /// <param name="sections">Foldouts in the current editor.</param>
        internal static void DrawGrab(SerializedProperty grab, ObjectStudioSections sections)
        {
            if (sections.Draw("Grab Detection", "How far away and where the player can aim to grab this item.", grab, "Distance", "TargetMode", "SolidHitOnly", "CenterRadius", "TargetOffset", "ObstacleMask"))
                using (new StudioIndentScope())
                {
                    Field(grab, "Distance");
                    Field(grab, "TargetMode");
                    TransferInteractionControls.Aim(grab, "TargetMode", "TargetOffset");
                    Field(grab, "ObstacleMask");
                }
            if (sections.Draw("Item Value", "How many units this item adds to a recipe or delivery.", grab, "Units"))
                using (new StudioIndentScope())
                    Field(grab, "Units");
            if (sections.Draw("Item Audio", "Pickup and collision sounds after the first grab.", grab, "PickupSound", "CollisionAudio", "CollisionIngredient"))
                using (new StudioIndentScope())
                {
                    Field(grab, "PickupSound");
                    SerializedProperty audio = grab.FindPropertyRelative("CollisionAudio");
                    Field(audio, "Enabled");
                    if (audio.FindPropertyRelative("Enabled").boolValue)
                    {
                        Field(grab, "CollisionIngredient");
                        Field(audio, "MinimumSpeed");
                        Field(audio, "Cooldown");
                    }
                }
            if (!sections.Draw("Carry", "Held pose, pickup movement, collisions and hover while carried.", grab, "Space", "Offset", "Rotation", "Instant", "TransitionDuration", "PhysicalPickup", "PickupTimeMargin", "PickupSpeed", "PickupPush", "WorldCollisions", "FollowSpeed", "RecoveryResponse", "RotationSpeed", "CollisionPadding", "ContactRotation", "ContactAngle", "ContactResponse", "ShowHover"))
                return;
            using StudioIndentScope sectionIndent = new StudioIndentScope();
            Field(grab, "Space");
            Field(grab, "Offset");
            Field(grab, "Rotation");
            Field(grab, "Instant");
            // Only a pickup that moves into the carry pose uses transition settings.
            if (!grab.FindPropertyRelative("Instant").boolValue)
            {
                Field(grab, "TransitionDuration");
                Field(grab, "PhysicalPickup");
                if (grab.FindPropertyRelative("PhysicalPickup").boolValue)
                {
                    Field(grab, "PickupTimeMargin");
                    Field(grab, "PickupSpeed");
                    Field(grab, "PickupPush");
                }
            }
            Field(grab, "WorldCollisions");
            if (grab.FindPropertyRelative("WorldCollisions").boolValue)
            {
                Field(grab, "FollowSpeed");
                Field(grab, "RecoveryResponse");
                Field(grab, "RotationSpeed");
                Field(grab, "CollisionPadding");
                Field(grab, "ContactRotation");
                if (grab.FindPropertyRelative("ContactRotation").boolValue)
                {
                    Field(grab, "ContactAngle");
                    Field(grab, "ContactResponse");
                }
            }
            Field(grab, "ShowHover");
        }

        /// <summary>Draws Rigidbody and surface overrides used by Drop and Throw.</summary>
        /// <param name="release">Release physics settings in the draft.</param>
        /// <param name="sections">Foldouts in the current editor.</param>
        internal static void DrawRelease(SerializedProperty release, ObjectStudioSections sections)
        {
            if (sections.Draw("Release Body", "Rigidbody settings to use when the item leaves the hand.", release, "OverrideBody", "Mass", "LinearDamping", "AngularDamping", "Gravity", "Constraints", "CollisionDetection", "MaxAngularSpeed"))
                using (new StudioIndentScope())
                {
                    Field(release, "OverrideBody");
                    if (release.FindPropertyRelative("OverrideBody").boolValue)
                    {
                        Field(release, "Mass");
                        Field(release, "LinearDamping");
                        Field(release, "AngularDamping");
                        Field(release, "Gravity");
                        Field(release, "Constraints");
                        Field(release, "CollisionDetection");
                        Field(release, "MaxAngularSpeed");
                    }
                }
            if (!sections.Draw("Release Surface", "Friction and bounce to use after release.", release, "OverrideSurface", "StaticFriction", "DynamicFriction", "Bounciness", "FrictionCombine", "BounceCombine"))
                return;
            using StudioIndentScope sectionIndent = new StudioIndentScope();
            Field(release, "OverrideSurface");
            if (!release.FindPropertyRelative("OverrideSurface").boolValue)
                return;
            Field(release, "StaticFriction");
            Field(release, "DynamicFriction");
            Field(release, "Bounciness");
            Field(release, "FrictionCombine");
            Field(release, "BounceCombine");
        }

        /// <summary>Draws direction, strength, spin and sound for the Throw card and preset.</summary>
        /// <param name="trajectory">Serialized launch settings.</param>
        /// <param name="sections">Foldouts in the current editor.</param>
        internal static void DrawTrajectory(SerializedProperty trajectory, ObjectStudioSections sections)
        {
            if (!sections.Draw("Trajectory", "Throw strength, direction and spin from the player's view.", trajectory))
                return;
            using StudioIndentScope sectionIndent = new StudioIndentScope();
            HoverControls.Field(trajectory, "Mode", "Trajectory Mode");
            Field(trajectory, "Strength");
            Field(trajectory, "Yaw");
            Field(trajectory, "Elevation");
            Field(trajectory, "Spin");
            Field(trajectory, "Sound");
        }

        /// <summary>Draws a setting with the shared field controls and its saved tooltip.</summary>
        /// <param name="owner">Draft settings containing this field.</param>
        /// <param name="name">Field name within those settings.</param>
        private static void Field(SerializedProperty owner, string name)
        {
            HoverControls.Field(owner, name);
        }

        #endregion

        #endregion
    }
}

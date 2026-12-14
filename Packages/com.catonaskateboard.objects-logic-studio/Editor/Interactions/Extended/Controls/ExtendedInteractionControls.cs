using StudioGUI = CatOnASkateboard.StudioColors.Editor.StudioFieldGUI;
using CatOnASkateboard.StudioColors.Editor;
using CatOnASkateboard.StudioIdentity.Editor;
using CatOnASkateboard.StudioIdentity;
using CatOnASkateboard.StudioInput.Editor;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Draws extended interaction settings in the workspace and in presets.</summary>
    internal static class ExtendedInteractionControls
    {
        #region Methods

        #region Workspace

        /// <summary>Draws the selected card and saves edits to its workspace draft.</summary>
        /// <param name="data">Serialized workspace containing the card fields.</param>
        /// <param name="state">Workspace that owns the draft and foldouts.</param>
        /// <returns>True if the draw changed a saved draft field.</returns>
        internal static bool Draw(SerializedObject data, ObjectWorkspace state)
        {
            data.Update();
            SerializedProperty draft = data.FindProperty("Extended.Draft");
            if (state.Sections.Draw("Interaction", "Name, enabled state and controls for this card.", draft, "Name", "Enabled", "StartAction", "AdvanceAction"))
            {
                using StudioIndentScope indent = new StudioIndentScope();
                Field(draft, "Name");
                Field(draft, "Enabled");
                ObjectInteractionBindings.Draw(data, state);
            }
            if (state.Sections.Draw("Player tool", "Choose which tools can use this interaction.", draft, "ToolRequirement"))
                using (new StudioIndentScope())
                    InteractionToolControls.Draw(draft.FindPropertyRelative("ToolRequirement"));
            switch (state.Extended.Kind)
            {
                case ExtendedInteractionKind.Deathbox:
                    if (state.Sections.Draw("Deathbox contacts", "Choose what this volume affects.", draft.FindPropertyRelative("Deathbox")))
                        using (new StudioIndentScope())
                            LifetimeControls.Deathbox(draft.FindPropertyRelative("Deathbox"));
                    break;
                case ExtendedInteractionKind.PresenceCap:
                    if (state.Sections.Draw("Population limit", "Limit objects that stay out of view.", draft.FindPropertyRelative("PresenceCap")))
                        using (new StudioIndentScope())
                            LifetimeControls.PresenceCap(draft.FindPropertyRelative("PresenceCap"));
                    break;
                case ExtendedInteractionKind.ElasticDeformation:
                    SurfaceInteractionControls.ElasticDeformation(draft.FindPropertyRelative("ElasticDeformation"), state.Sections);
                    break;
                case ExtendedInteractionKind.DirtTrail:
                    SurfaceInteractionControls.DirtTrail(draft.FindPropertyRelative("DirtTrail"), state.Sections);
                    break;
                case ExtendedInteractionKind.TemporaryWeapon:
                    TemporaryWeaponControls.Draw(draft.FindPropertyRelative("TemporaryWeapon"), state.Sections);
                    break;
                case ExtendedInteractionKind.SpraySauce:
                    SurfaceInteractionControls.SpraySauce(draft.FindPropertyRelative("SpraySauce"), state.Sections);
                    break;
                case ExtendedInteractionKind.ObjectDegradation:
                    DegradationControls.Draw(draft.FindPropertyRelative("ObjectDegradation"), state.Sections);
                    break;
                case ExtendedInteractionKind.Knockback:
                    KnockbackControls.Draw(draft.FindPropertyRelative("Knockback"), state.Sections);
                    break;
                case ExtendedInteractionKind.GravityGenerator:
                    GravityControls.Draw(draft.FindPropertyRelative("GravityGenerator"), state.Sections);
                    break;
                case ExtendedInteractionKind.AvailableOrders:
                    OrderControls.Draw(draft.FindPropertyRelative("Orders"), state.Target.Resolve(), state.Sections);
                    break;
                case ExtendedInteractionKind.PlayAmbient:
                    AmbientControls.Draw(draft.FindPropertyRelative("Ambient"), state.Sections);
                    break;
                case ExtendedInteractionKind.Slice:
                    SliceControls.Draw(draft.FindPropertyRelative("Slice"), state.Sections);
                    break;
                case ExtendedInteractionKind.SpawnManagement:
                    SpawnManagementControls.Draw(draft.FindPropertyRelative("SpawnManagement"), state.Sections);
                    break;
                case ExtendedInteractionKind.AssemblyProduct:
                    AssemblyControls.DrawProduct(draft.FindPropertyRelative("AssemblyProduct"), state.Sections, state);
                    break;
                case ExtendedInteractionKind.AssemblyStation:
                    AssemblyControls.DrawStation(draft.FindPropertyRelative("AssemblyStation"), state.Sections);
                    break;
                case ExtendedInteractionKind.Outline:
                    DrawOutline(draft.FindPropertyRelative("Outline"), state.Sections, state.Target.Resolve()?.GetComponent<ObjectHover>() != null);
                    break;
                case ExtendedInteractionKind.Unlock:
                    UnlockInteractionControls.Draw(draft.FindPropertyRelative("Unlock"), state.Sections);
                    break;
                case ExtendedInteractionKind.ModifyByContact:
                    DrawContact(draft.FindPropertyRelative("Contact"), state.Sections);
                    ContactMagnetControls.Draw(draft.FindPropertyRelative("Contact.MagnetLock"), state);
                    if (state.Target.Resolve() is GameObject contactOwner
                        && System.Array.Exists(contactOwner.GetComponents<ObjectDispenser>(), source => source.Settings is { ScoopOnly: true }))
                        ContactPreparationControls.DrawScoop(draft.FindPropertyRelative("Contact.ScoopAnimation"), state.Sections);
                    break;
                case ExtendedInteractionKind.Dialogue:
                    DrawDialogue(draft.FindPropertyRelative("Dialogue"), state.Sections);
                    break;
            }
            if (state.Sections.Draw("Interaction Debug", "Show this card's guides in the Scene view.", draft, "DrawGizmos"))
                using (new StudioIndentScope())
                    Field(draft, "DrawGizmos");
            InteractionFlagControls.Draw(draft.FindPropertyRelative("FlagChange"), state.Sections);
            InteractionVfxControls.Draw(draft.FindPropertyRelative("VisualEffect"), state.Sections, state.Extended.Draft.VfxDuration(state.Extended.Kind),
                state.Extended.Kind == ExtendedInteractionKind.ModifyByContact);
            bool changed = data.ApplyModifiedProperties();
            if (changed)
                state.Persist();
            return changed;
        }

        /// <summary>Filters the command picker for Button actions.</summary>
        /// <param name="action">Action from the player's input asset.</param>
        /// <returns>True if the action is a Button.</returns>
        internal static bool Button(InputAction action)
        {
            return action.type == InputActionType.Button;
        }

        #endregion

        #region Outline

        /// <summary>Draws the outline's width and color and any Hover condition.</summary>
        /// <param name="settings">Outline settings in the draft.</param>
        /// <param name="sections">Foldouts in the current editor.</param>
        /// <param name="hasHover">Whether the edited object supplies Hover targeting.</param>
        internal static void DrawOutline(SerializedProperty settings, ObjectStudioSections sections, bool hasHover = false)
        {
            if (sections.Draw("Outline Appearance", "Set the outline width in pixels and its color and intensity.", settings))
                using (new StudioIndentScope())
                {
                    if (hasHover)
                        Field(settings, "HoverOnly");
                    Field(settings, "Thickness");
                    if (settings.FindPropertyRelative("Thickness").floatValue > 0f)
                    {
                        Field(settings, "Color");
                        Field(settings, "Intensity");
                    }
                }
        }

        #endregion

        #region Contact

        /// <summary>Draws the card's rules and any sound, payment or input settings they use.</summary>
        /// <param name="settings">Contact card settings in the draft.</param>
        /// <param name="sections">Foldouts in the current editor.</param>
        internal static void DrawContact(SerializedProperty settings, ObjectStudioSections sections)
        {
            ContactModificationSettings draft = settings.boxedValue as ContactModificationSettings;
            if (draft is { SupportsFrying: true })
                HoverControls.Field(settings, "FryingSound");
            if (draft is { SupportsOven: true })
                HoverControls.Field(settings, "OvenSound");
            if (draft is { ConsumesAny: true })
            {
                if (sections.Draw("Consumption", "Choose when contact items are consumed.", settings, "ConsumeOn"))
                    using (new StudioIndentScope())
                        ContactDialogueGateControls.Draw(settings.FindPropertyRelative("ConsumeOn"));
                if (sections.Draw("Payment", "Set the payment for consumed items.", settings, "Price"))
                    using (new StudioIndentScope())
                        ContactPriceControls.Draw(settings.FindPropertyRelative("Price"));
            }
            if (sections.Draw("Contact modifications", "Choose what happens on contact.", settings, "Modifications"))
                using (new StudioIndentScope())
                    ContactModificationControls.Draw(settings);
            if (ContactPreparationControls.RequiresInput(settings))
                TransferInteractionControls.Target(settings.FindPropertyRelative("Target"), sections);
        }

        /// <summary>Draws detectors, timing and participant effects for one contact rule.</summary>
        /// <param name="settings">Contact rule in the definition draft.</param>
        /// <param name="sections">Foldouts in the definition window.</param>
        internal static void DrawContactRule(SerializedProperty settings, ObjectStudioSections sections)
        {
            Field(settings, "Name");
            Field(settings, "CookedSound");
            if (sections.Draw("Contact Detection", "Set which items and contacts can start this rule.", settings,
                "Flags", "ContactDuration", "ContactTolerance", "QueryInterval", "IncludeTriggers", "IgnoreBlackHole", "IgnoreGravityGenerator", "GravityReleaseGrace"))
                using (new StudioIndentScope())
                {
                    ObjectFlagSelector.Draw(settings.FindPropertyRelative("Flags"));
                    Field(settings, "ContactDuration");
                    Field(settings, "ContactTolerance");
                    Field(settings, "QueryInterval");
                    Field(settings, "IncludeTriggers");
                    Field(settings, "IgnoreBlackHole");
                    Field(settings, "IgnoreGravityGenerator");
                    SerializedProperty gravity = settings.FindPropertyRelative("IgnoreGravityGenerator");
                    if (gravity.boolValue || gravity.hasMultipleDifferentValues)
                        using (new StudioIndentScope())
                            Field(settings, "GravityReleaseGrace");
                }
            if (sections.Draw("Carried Items", "Choose whether either item can take part while held.", settings, "AllowCarriedSelf", "AllowCarriedOther"))
                using (new StudioIndentScope())
                {
                    ExcludeCarried(settings, "AllowCarriedSelf", "Exclude Carried Self");
                    ExcludeCarried(settings, "AllowCarriedOther", "Exclude Carried Contact Item");
                }
            bool parallel = UsesParallelControls(settings);
            if (sections.Draw("Modification", "Set effect timing and what happens when contact breaks.", settings, "ParallelOther", "Duration", "WhileContact", "RevertDelay", "CompleteAfterSeparation", "ResumeAfterInterruption", "RepeatAfterSeparation"))
                using (new StudioIndentScope())
                {
                    Field(settings, "ParallelOther");
                    parallel = UsesParallelControls(settings);
                    Field(settings, "Duration");
                    if (!parallel)
                        Field(settings, "WhileContact");
                    if (!parallel && settings.FindPropertyRelative("WhileContact").boolValue)
                        Field(settings, "RevertDelay");
                    if (!settings.FindPropertyRelative("WhileContact").boolValue && settings.FindPropertyRelative("Duration").floatValue > 0f)
                    {
                        if (!settings.FindPropertyRelative("Preparation.Snap").boolValue)
                            Field(settings, "CompleteAfterSeparation");
                        if (!parallel && !settings.FindPropertyRelative("Preparation.Snap").boolValue && (!settings.FindPropertyRelative("CompleteAfterSeparation").boolValue
                            || !settings.FindPropertyRelative("AllowCarriedSelf").boolValue
                            || !settings.FindPropertyRelative("AllowCarriedOther").boolValue))
                            Field(settings, "ResumeAfterInterruption");
                    }
                    if (!settings.FindPropertyRelative("WhileContact").boolValue
                        && !settings.FindPropertyRelative("Self.Consume").boolValue && !settings.FindPropertyRelative("Other.Consume").boolValue)
                        Field(settings, "RepeatAfterSeparation");
                }
            if (!parallel)
                ContactPreparationControls.Draw(settings.FindPropertyRelative("Preparation"), sections);
            if (!parallel && sections.Draw("Self Effects", "Effects on the object that owns this card.", settings, "Self"))
                using (new StudioIndentScope())
                    DrawEffects(settings.FindPropertyRelative("Self"), false, !settings.FindPropertyRelative("WhileContact").boolValue);
            if (sections.Draw("Contact Item Effects", "Effects on the item that touches this object.", settings, "Other", "ChangeContactFlag", "ContactFlagOperation", "ContactFlag"))
                using (new StudioIndentScope())
                {
                    SerializedProperty other = settings.FindPropertyRelative("Other");
                    if (parallel)
                        MaterialTintControls.Draw(other, true, HierarchyPathMenu.Source(other, true), selectSource: false);
                    else
                        DrawEffects(other, true, !settings.FindPropertyRelative("WhileContact").boolValue);
                    Field(settings, "ChangeContactFlag");
                    if (settings.FindPropertyRelative("ChangeContactFlag").boolValue)
                    {
                        Field(settings, "ContactFlagOperation");
                        if (settings.FindPropertyRelative("ContactFlagOperation").enumValueIndex != (int)ObjectFlagOperation.Clear)
                            Flag(settings.FindPropertyRelative("ContactFlag"));
                    }
                }
            if (sections.Draw("Temporary Restrictions", "Block chosen actions while effects run. Pausing an effect lifts its blocks.", settings, "BlockSelf", "BlockOther"))
                using (new StudioIndentScope())
                {
                    if (!parallel)
                        Field(settings, "BlockSelf");
                    Field(settings, "BlockOther");
                }
        }

        /// <summary>Checks if the rule can use the simplified controls for parallel effects.</summary>
        /// <param name="settings">Current contact rule draft.</param>
        /// <returns>True when Parallel Other is on and the rule supports it.</returns>
        private static bool UsesParallelControls(SerializedProperty settings)
        {
            return settings.FindPropertyRelative("ParallelOther").boolValue
                && settings.boxedValue is ContactModificationRule { SupportsParallelEffects: true };
        }

        /// <summary>Draws material, mesh, consumption and interaction effects for one item.</summary>
        /// <param name="effects">Effects on this side of the contact.</param>
        /// <param name="other">True to use the other item's sample prefab for paths.</param>
        /// <param name="consumption">True when this rule can consume the item.</param>
        private static void DrawEffects(SerializedProperty effects, bool other, bool consumption)
        {
            GameObject source = HierarchyPathMenu.Source(effects, other);
            MaterialTintControls.Draw(effects, other, source, selectSource: false);
            ItemAppearanceControls.DrawList(effects.FindPropertyRelative("Meshes"), source, true);
            if (consumption || effects.FindPropertyRelative("Consume").boolValue)
                Field(effects, "Consume");
            if (!effects.FindPropertyRelative("Consume").boolValue)
                InteractionChangeControls.Draw(effects.FindPropertyRelative("Interactions"), source);
        }

        /// <summary>Draws an exclusion checkbox for a saved allow-carried field.</summary>
        /// <param name="settings">Rule settings that hold the carry flags.</param>
        /// <param name="field">Allow-carried field to edit.</param>
        /// <param name="label">Participant-specific exclusion label.</param>
        private static void ExcludeCarried(SerializedProperty settings, string field, string label)
        {
            SerializedProperty property = settings.FindPropertyRelative(field);
            EditorGUI.BeginChangeCheck();
            bool excluded = StudioGUI.Toggle(StudioFieldMenu.Value(property, new GUIContent(label,
                "Block this rule while the item is held. Picking it up interrupts the running effect.")), !property.boolValue);
            if (EditorGUI.EndChangeCheck())
                property.boolValue = !excluded;
        }

        #endregion

        #region Dialogue

        /// <summary>Draws dialogue settings for the card or for blocks that override its defaults.</summary>
        /// <param name="settings">Serialized dialogue settings.</param>
        /// <param name="sections">Foldouts in the current editor.</param>
        /// <param name="includeTree">Whether to include the interaction's tree and spawn selection.</param>
        /// <param name="overrides">Groups a block overrides. Null when editing the card defaults.</param>
        /// <param name="interruptionBlock">Whether to show settings used by interruption blocks.</param>
        internal static void DrawDialogue(SerializedProperty settings, ObjectStudioSections sections, bool includeTree = true,
            SerializedProperty overrides = null, bool interruptionBlock = false)
        {
            if (includeTree && sections.Draw("Dialogue Tree", "Default graph and graphs for specific spawn counts.", settings, "Tree", "UseSpawnTrees", "SpawnTrees"))
                using (new StudioIndentScope())
                    DialogueTreeControls.Draw(settings);
            if (DialoguePolicyControls.Section(settings, sections, overrides, DialoguePolicySection.Range,
                "Dialogue Range", "Start and exit distances and who gets shared buttons first.", "RangeMode", "Distance",
                "ExitDistance", "Priority", "PreferSingleActions", "PreferredActions"))
                using (new StudioIndentScope())
                {
                    Field(settings, "RangeMode");
                    if (settings.FindPropertyRelative("RangeMode").intValue == (int)DialogueRangeMode.Limited)
                    {
                        Field(settings, "Distance");
                        Field(settings, "ExitDistance");
                    }
                    Field(settings, "Priority");
                    Field(settings, "PreferSingleActions");
                    if (settings.FindPropertyRelative("PreferSingleActions").boolValue)
                        Field(settings, "PreferredActions");
                }
            if (DialoguePolicyControls.Section(settings, sections, overrides, DialoguePolicySection.Cursor,
                "Dialogue Cursor", "When to require a clear view of the object under the cursor.", "RequireSightToStart", "RequireSightToContinue", "HideWhenSightLost", "ObstacleMask"))
                using (new StudioIndentScope())
                {
                    Field(settings, "RequireSightToStart");
                    Field(settings, "RequireSightToContinue");
                    Field(settings, "HideWhenSightLost");
                    if (settings.FindPropertyRelative("RequireSightToStart").boolValue || settings.FindPropertyRelative("RequireSightToContinue").boolValue
                        || settings.FindPropertyRelative("HideWhenSightLost").boolValue)
                        Field(settings, "ObstacleMask");
                }
            if (DialoguePolicyControls.Section(settings, sections, overrides, DialoguePolicySection.Replay,
                "Dialogue Replay", "Where to resume and when the conversation can start again.", "Interruption", "ReplayOnReturn", "ReplayOnInput"))
                using (new StudioIndentScope())
                {
                    Field(settings, "Interruption");
                    Field(settings, "ReplayOnReturn");
                    Field(settings, "ReplayOnInput");
                }
            if ((overrides == null || interruptionBlock) && DialoguePolicyControls.Section(settings, sections, overrides,
                DialoguePolicySection.InterruptionBlock, "Interruption Blocks",
                "Controls repeated activation of an interruption block.", "AllowSelfInterruption", "InterruptionCooldown"))
                using (new StudioIndentScope())
                {
                    Field(settings, "AllowSelfInterruption");
                    Field(settings, "InterruptionCooldown");
                }
            if (DialoguePolicyControls.Section(settings, sections, overrides, DialoguePolicySection.Box,
                "Dialogue Box", "Fade times and speaker label position.", "Box"))
                using (new StudioIndentScope())
                {
                    Field(settings.FindPropertyRelative("Box"), "FadeIn");
                    Field(settings.FindPropertyRelative("Box"), "FadeOut");
                    Field(settings.FindPropertyRelative("Box"), "SpeakerPosition");
                }
            if (DialoguePolicyControls.Section(settings, sections, overrides, DialoguePolicySection.Audio,
                "Dialogue Audio", "Voice, Talk timing and sound after the last page.", "Audio"))
                using (new StudioIndentScope())
                {
                    SerializedProperty audio = settings.FindPropertyRelative("Audio");
                    Field(audio, "Voice");
                    // The mode also controls the Talk animation when Voice is None.
                    Field(audio, "Mode");
                    if (audio.FindPropertyRelative("Voice").enumValueIndex != 0)
                    {
                        Field(audio, "PreventVoiceOverlap");
                        switch ((DialogueAudioMode)audio.FindPropertyRelative("Mode").enumValueIndex)
                        {
                            case DialogueAudioMode.Interval:
                                Field(audio, "Interval");
                                break;
                            case DialogueAudioMode.Characters:
                                Field(audio, "CharactersPerVoice");
                                break;
                        }
                    }
                    Field(audio, "Completion");
                }
        }

        #endregion

        #region Fields

        /// <summary>Shows the shared Studio Identity picker for a flag.</summary>
        /// <param name="property">Serialized flag string.</param>
        internal static void Flag(SerializedProperty property)
        {
            ObjectFlagSelector.Draw(property);
        }

        /// <summary>Draws a setting and uses a multi-select menu for action masks.</summary>
        /// <param name="owner">Draft settings containing the field.</param>
        /// <param name="name">Field name within those settings.</param>
        private static void Field(SerializedProperty owner, string name)
        {
            // Keep the full bit mask when more than one action is selected.
            if (name is not ("BlockSelf" or "BlockOther" or "PreferredActions"))
            {
                HoverControls.Field(owner, name);
                return;
            }
            SerializedProperty property = owner.FindPropertyRelative(name);
            if (!ObjectGroupScope.Allows(property))
                return;
            System.Enum value = name switch
            {
                "PreferredActions" => (DialogueActionPriority)property.intValue,
                _ => (InteractionChannels)property.intValue
            };
            property.intValue = System.Convert.ToInt32(StudioGUI.EnumFlagsField(StudioFieldMenu.Value(property,
                new GUIContent(property.displayName, property.tooltip)), value));
        }

        #endregion

        #endregion
    }
}

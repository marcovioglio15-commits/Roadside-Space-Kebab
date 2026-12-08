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
    /// <summary>Draws conditional settings shared by feature drafts and reusable presets.</summary>
    internal static class ExtendedInteractionControls
    {
        #region Methods

        #region Workspace

        /// <summary>Edits the retained feature without modifying its prefab before Apply.</summary>
        /// <param name="data">Serialized persistent workspace.</param>
        /// <param name="state">Workspace owning the feature and foldouts.</param>
        /// <returns>True when proposal data changed.</returns>
        internal static bool Draw(SerializedObject data, ObjectWorkspace state)
        {
            // Navigation remains independent of configuration changes.
            data.Update();
            SerializedProperty draft = data.FindProperty("Extended.Draft");
            if (state.Sections.Draw("Interaction", "Name, switch and input.", draft, "Name", "Enabled", "StartAction", "AdvanceAction"))
            {
                using StudioIndentScope sectionContent1 = new StudioIndentScope();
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
                    if (state.Target.Resolve() is GameObject contactOwner && System.Array.Exists(contactOwner.GetComponents<ObjectDispenser>(), source => source.Settings.ScoopOnly))
                        ContactPreparationControls.DrawScoop(draft.FindPropertyRelative("Contact.ScoopAnimation"), state.Sections);
                    break;
                case ExtendedInteractionKind.Dialogue:
                    DrawDialogue(draft.FindPropertyRelative("Dialogue"), state.Sections);
                    break;
            }
            if (state.Sections.Draw("Interaction Debug", "Show selected-object contact or range guides.", draft, "DrawGizmos"))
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

        /// <summary>Restricts command pickers to performed Button actions.</summary>
        /// <param name="action">Action offered by the shared map selector.</param>
        /// <returns>True when the action represents a discrete command.</returns>
        internal static bool Button(InputAction action)
        {
            // Continuous movement axes cannot advance dialogue or unlock a feature.
            return action.type == InputActionType.Button;
        }

        #endregion

        #region Outline

        /// <summary>Edits silhouette appearance and shows Hover activation only when available.</summary>
        /// <param name="settings">Serialized outline shader configuration.</param>
        /// <param name="sections">Retained foldout visibility.</param>
        /// <param name="hasHover">Whether the edited object supplies Hover targeting.</param>
        internal static void DrawOutline(SerializedProperty settings, ObjectStudioSections sections, bool hasHover = false)
        {
            // The shared render pass uses the original visible surfaces.
            if (sections.Draw("Outline Appearance", "Set silhouette width in pixels, color and intensity.", settings))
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

        /// <summary>Shows contact timing and independent participant effects.</summary>
        /// <param name="settings">Serialized contact settings.</param>
        /// <param name="sections">Retained foldout visibility.</param>
        internal static void DrawContact(SerializedProperty settings, ObjectStudioSections sections)
        {
            if (settings.boxedValue is ContactModificationSettings { SupportsFrying: true })
                HoverControls.Field(settings, "FryingSound");
            if (settings.boxedValue is ContactModificationSettings { SupportsOven: true })
                HoverControls.Field(settings, "OvenSound");
            if (settings.boxedValue is ContactModificationSettings { ConsumesAny: true })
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

        /// <summary>Edits the flags and effects of one reusable contact modification.</summary>
        /// <param name="settings">Detached definition receiving pending edits.</param>
        /// <param name="sections">Retained foldout visibility for the definition window.</param>
        internal static void DrawContactRule(SerializedProperty settings, ObjectStudioSections sections)
        {
            Field(settings, "Name");
            Field(settings, "CookedSound");
            // Flag selection follows the project's current catalog.
            if (sections.Draw("Contact Detection", "Require continuous contact with another flagged Object Item.", settings,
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
            if (sections.Draw("Carried Items", "Exclude carried participants from both contact activation and ongoing modification.", settings, "AllowCarriedSelf", "AllowCarriedOther"))
                using (new StudioIndentScope())
                {
                    ExcludeCarried(settings, "AllowCarriedSelf", "Exclude Carried Self");
                    ExcludeCarried(settings, "AllowCarriedOther", "Exclude Carried Contact Item");
                }
            bool parallel = UsesParallelControls(settings);
            if (sections.Draw("Modification", "Control transition timing and interruption behavior.", settings, "ParallelOther", "Duration", "WhileContact", "RevertDelay", "CompleteAfterSeparation", "ResumeAfterInterruption", "RepeatAfterSeparation"))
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
            if (!parallel && sections.Draw("Self Effects", "Modify the item owning this component.", settings, "Self"))
                using (new StudioIndentScope())
                    DrawEffects(settings.FindPropertyRelative("Self"), false, !settings.FindPropertyRelative("WhileContact").boolValue);
            if (sections.Draw("Contact Item Effects", "Modify the other item using paths relative to its root.", settings, "Other", "ChangeContactFlag", "ContactFlagOperation", "ContactFlag"))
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
            if (sections.Draw("Temporary Restrictions", "Suspend interaction families while effects run; pausing releases these restrictions.", settings, "BlockSelf", "BlockOther"))
                using (new StudioIndentScope())
                {
                    if (!parallel)
                        Field(settings, "BlockSelf");
                    Field(settings, "BlockOther");
                }
        }

        /// <summary>Keeps incompatible settings visible until the parallel rule can be applied.</summary>
        /// <param name="settings">Current contact rule draft.</param>
        /// <returns>True when only controls used by independent contact effects are needed.</returns>
        private static bool UsesParallelControls(SerializedProperty settings)
        {
            return settings.FindPropertyRelative("ParallelOther").boolValue
                && settings.boxedValue is ContactModificationRule { SupportsParallelEffects: true };
        }

        /// <summary>Shows only controls used by the participant's enabled effects.</summary>
        /// <param name="effects">Serialized participant effect configuration.</param>
        /// <param name="other">Whether a sample counterpart prefab must supply the hierarchy.</param>
        /// <param name="consumption">Whether irreversible consumption is supported by the selected mode.</param>
        private static void DrawEffects(SerializedProperty effects, bool other, bool consumption)
        {
            // Discrete effects commit only after the configured duration.
            GameObject source = HierarchyPathMenu.Source(effects, other);
            MaterialTintControls.Draw(effects, other, source, selectSource: false);
            ItemAppearanceControls.DrawList(effects.FindPropertyRelative("Meshes"), source, true);
            if (consumption || effects.FindPropertyRelative("Consume").boolValue)
                Field(effects, "Consume");
            if (!effects.FindPropertyRelative("Consume").boolValue)
                InteractionChangeControls.Draw(effects.FindPropertyRelative("Interactions"), source);
        }

        /// <summary>Displays existing carry eligibility as an explicit exclusion without changing saved defaults.</summary>
        /// <param name="settings">Contact settings retaining the original eligibility fields.</param>
        /// <param name="field">Serialized allow-carried flag to edit.</param>
        /// <param name="label">Participant-specific exclusion label.</param>
        private static void ExcludeCarried(SerializedProperty settings, string field, string label)
        {
            // Invert only the control's presentation; existing prefab and preset values retain their meaning.
            SerializedProperty property = settings.FindPropertyRelative(field);
            EditorGUI.BeginChangeCheck();
            bool excluded = StudioGUI.Toggle(StudioFieldMenu.Value(property, new GUIContent(label,
                "Do not start or continue this modification while this participant is carried. Picking it up interrupts using the configured restart or resume policy.")), !property.boolValue);
            if (EditorGUI.EndChangeCheck())
                property.boolValue = !excluded;
        }

        #endregion

        #region Dialogue

        /// <summary>Edits dialogue ordering, interruption and explicit page sequences.</summary>
        /// <param name="settings">Serialized dialogue settings.</param>
        /// <param name="sections">Retained foldout visibility.</param>
        /// <param name="includeTree">Whether to include the interaction's tree and spawn selection.</param>
        /// <param name="overrides">Optional branch mask adding one override tick to each settings dropdown.</param>
        internal static void DrawDialogue(SerializedProperty settings, ObjectStudioSections sections, bool includeTree = true, SerializedProperty overrides = null)
        {
            // The full sheet owns entry triggers; local fields control presentation and arbitration.
            if (includeTree && sections.Draw("Dialogue Tree", "Complete conversation sheet and spawn variants.", settings, "Tree", "UseSpawnTrees", "SpawnTrees"))
                using (new StudioIndentScope())
                    DialogueTreeControls.Draw(settings);
            if (DialoguePolicyControls.Section(settings, sections, overrides, DialoguePolicySection.Range,
                "Dialogue Range", "Default range and shared-input priority.", "Distance", "ExitDistance", "Priority", "PreferSingleActions", "PreferredActions"))
                using (new StudioIndentScope())
                {
                    Field(settings, "Distance");
                    Field(settings, "ExitDistance");
                    Field(settings, "Priority");
                    Field(settings, "PreferSingleActions");
                    if (settings.FindPropertyRelative("PreferSingleActions").boolValue)
                        Field(settings, "PreferredActions");
                }
            if (DialoguePolicyControls.Section(settings, sections, overrides, DialoguePolicySection.Cursor,
                "Dialogue Cursor", "Free-cursor requirements for showing and advancing pages.", "RequireSightToStart", "RequireSightToContinue", "HideWhenSightLost", "ObstacleMask"))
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
                "Dialogue Replay", "Progress retained after interruption or completion.", "Interruption", "ReplayOnReturn", "ReplayOnInput"))
                using (new StudioIndentScope())
                {
                    Field(settings, "Interruption");
                    Field(settings, "ReplayOnReturn");
                    Field(settings, "ReplayOnInput");
                }
            if (DialoguePolicyControls.Section(settings, sections, overrides, DialoguePolicySection.Box,
                "Dialogue Box", "Box transitions shared by every entry in this dialogue.", "Box"))
                using (new StudioIndentScope())
                {
                    Field(settings.FindPropertyRelative("Box"), "FadeIn");
                    Field(settings.FindPropertyRelative("Box"), "FadeOut");
                    Field(settings.FindPropertyRelative("Box"), "SpeakerPosition");
                }
            if (DialoguePolicyControls.Section(settings, sections, overrides, DialoguePolicySection.Audio,
                "Dialogue Audio", "Optional voice and completion sound.", "Audio"))
                using (new StudioIndentScope())
                {
                    SerializedProperty audio = settings.FindPropertyRelative("Audio");
                    Field(audio, "Voice");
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

        /// <summary>Draws a project flag without replacing a missing saved flag during repaint.</summary>
        /// <param name="property">Serialized flag string.</param>
        internal static void Flag(SerializedProperty property)
        {
            // Every identity selector shares filtering, combinations and catalog creation.
            ObjectFlagSelector.Draw(property);
        }

        /// <summary>Draws scalar values without duplicate headers and preserves native array and flag editing.</summary>
        /// <param name="owner">Configuration containing the field.</param>
        /// <param name="name">Exact serialized field name.</param>
        private static void Field(SerializedProperty owner, string name)
        {
            // Restriction and priority masks share multi-selection without converting through enum ordinals.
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

using System;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Keeps the selected extended card's draft and saved settings for Apply and Discard.</summary>
    [Serializable]
    internal sealed class ExtendedInteractionSession
    {
        #region Fields

        [Header("Selection")]
        [Tooltip("Type of extended card selected in the workspace.")]
        public ExtendedInteractionKind Kind;
        [Tooltip("Prefab file ID of the selected card.")]
        public long ComponentId;
        [Tooltip("Whether this draft was opened from an existing card.")]
        public bool HasBinding;
        [Tooltip("Show the selected card's settings.")]
        public bool Expanded = true;
        [Tooltip("Hierarchy saved when the card opened. Used to check paths before Apply.")]
        public string Hierarchy = string.Empty;
        [Header("Draft")]
        [Tooltip("Pending settings saved by Apply.")]
        public ExtendedInteractionDraft Draft = new ExtendedInteractionDraft();
        [Tooltip("Saved settings used to check for edits made elsewhere.")]
        public ExtendedInteractionDraft Baseline = new ExtendedInteractionDraft();

        #endregion

        #region Properties

        /// <summary>True when the selected card's draft differs from its saved copy.</summary>
        internal bool HasChanges => HasBinding && JsonUtility.ToJson(Draft) != JsonUtility.ToJson(Baseline);

        #endregion

        #region Methods

        #region Selection

        /// <summary>Finds the selected card by type and file ID after the prefab reopens.</summary>
        /// <param name="target">Current selected prefab branch.</param>
        /// <returns>Matching card, or null if it is missing.</returns>
        internal ObjectExtendedInteraction Resolve(GameObject target)
        {
            if (target == null)
                return null;
            foreach (ObjectExtendedInteraction feature in target.GetComponents<ObjectExtendedInteraction>())
                if (feature.Kind == Kind && (ComponentId == 0 || ObjectWorkspaceTarget.FileId(feature) == ComponentId))
                    return feature;
            return null;
        }

        /// <summary>Reloads the card after object selection or Discard.</summary>
        /// <param name="target">Prefab object that owns the card.</param>
        internal void Read(GameObject target)
        {
            Select(Resolve(target));
        }

        /// <summary>Loads the selected card and saves a copy for later comparison.</summary>
        /// <param name="feature">Selected component, or null when no matching component exists.</param>
        internal void Select(ObjectExtendedInteraction feature)
        {
            // Keep the file ID if the prefab stage is closing and the card is temporarily missing.
            HasBinding = feature != null;
            if (feature != null)
            {
                Kind = feature.Kind;
                ComponentId = ObjectWorkspaceTarget.FileId(feature);
            }
            Draft = ExtendedInteractionDraft.Capture(feature);
            Baseline = ObjectWorkspace.Copy(Draft);
            Hierarchy = feature != null ? HoverHierarchy.Signature(feature.transform) : string.Empty;
        }

        #endregion

        #region Transaction

        /// <summary>Checks card and hierarchy changes before validating the settings for Apply.</summary>
        /// <param name="target">Selected prefab branch.</param>
        /// <param name="warning">First missing card, outside edit or invalid setting to fix.</param>
        /// <returns>True if there is nothing to apply or the draft is valid.</returns>
        internal bool TryValidate(GameObject target, out string warning)
        {
            warning = string.Empty;
            if (!HasChanges)
                return true;

            ObjectExtendedInteraction feature = Resolve(target);
            if (feature == null || JsonUtility.ToJson(ExtendedInteractionDraft.Capture(feature)) != JsonUtility.ToJson(Baseline)
                || HoverHierarchy.Signature(feature.transform) != Hierarchy)
                warning = "The selected interaction or its hierarchy changed elsewhere. Discard to reload its current values.";
            return warning.Length == 0 && Draft.TryValidate(feature, out warning);
        }

        /// <summary>Saves one validated extended card as part of workspace Apply.</summary>
        /// <param name="target">Prefab branch that passed validation.</param>
        /// <param name="prepare">True when Apply should update the live prefab's dependencies.</param>
        /// <param name="recordUndo">True to record the card changes in Undo.</param>
        internal void Apply(GameObject target, bool prepare = true, bool recordUndo = true)
        {
            if (!HasChanges)
                return;
            ObjectExtendedInteraction feature = Resolve(target);
            if (recordUndo)
                Undo.RecordObject(feature, "Apply " + Kind);
            using (SerializedObject data = new SerializedObject(feature))
            {
                data.FindProperty("interactionName").stringValue = Draft.Name;
                data.FindProperty("m_Enabled").boolValue = Draft.Enabled;
                data.FindProperty("drawGizmos").boolValue = Draft.DrawGizmos;
                if (feature is ObjectAssemblyStation or ObjectSlice or ObjectRequestedInteraction)
                    data.FindProperty("action").objectReferenceValue = Draft.StartAction;
                if (feature is ObjectDialogue)
                {
                    data.FindProperty("startAction").objectReferenceValue = Draft.StartAction;
                    data.FindProperty("advanceAction").objectReferenceValue = Draft.AdvanceAction;
                }
                data.ApplyModifiedPropertiesWithoutUndo();
            }
            // Resolve local references against the prefab receiving the draft.
            string settings = Kind switch
            {
                ExtendedInteractionKind.ObjectDegradation => JsonUtility.ToJson(Draft.ObjectDegradation),
                ExtendedInteractionKind.Knockback => JsonUtility.ToJson(Draft.Knockback),
                ExtendedInteractionKind.GravityGenerator => JsonUtility.ToJson(Draft.GravityGenerator),
                ExtendedInteractionKind.ElasticDeformation => JsonUtility.ToJson(Draft.ElasticDeformation),
                ExtendedInteractionKind.DirtTrail => JsonUtility.ToJson(Draft.DirtTrail),
                ExtendedInteractionKind.Deathbox => JsonUtility.ToJson(Draft.Deathbox),
                ExtendedInteractionKind.PresenceCap => JsonUtility.ToJson(Draft.PresenceCap),
                ExtendedInteractionKind.TemporaryWeapon => JsonUtility.ToJson(Draft.TemporaryWeapon),
                ExtendedInteractionKind.SpraySauce => JsonUtility.ToJson(Draft.SpraySauce),
                ExtendedInteractionKind.AvailableOrders => JsonUtility.ToJson(Draft.ResolveOrders(target)),
                ExtendedInteractionKind.PlayAmbient => JsonUtility.ToJson(Draft.Ambient),
                ExtendedInteractionKind.Slice => JsonUtility.ToJson(Draft.Slice),
                ExtendedInteractionKind.SpawnManagement => JsonUtility.ToJson(SpawnSourceAuthoring.Resolve(Draft.SpawnManagement)),
                ExtendedInteractionKind.AssemblyStation => JsonUtility.ToJson(Draft.AssemblyStation),
                ExtendedInteractionKind.AssemblyProduct => JsonUtility.ToJson(Draft.AssemblyProduct.Resolve(feature.transform)),
                ExtendedInteractionKind.ModifyByContact => JsonUtility.ToJson(Draft.Contact),
                ExtendedInteractionKind.Dialogue => JsonUtility.ToJson(Draft.Dialogue),
                ExtendedInteractionKind.Outline => JsonUtility.ToJson(Draft.Outline),
                ExtendedInteractionKind.Unlock => JsonUtility.ToJson(Draft.Unlock.Resolve(feature.transform.root)),
                _ => string.Empty
            };
            JsonUtility.FromJsonOverwrite("{\"settings\":" + settings + ",\"flagChange\":" + JsonUtility.ToJson(Draft.FlagChange)
                + ",\"visualEffect\":" + JsonUtility.ToJson(Draft.VisualEffect)
                + ",\"toolRequirement\":" + JsonUtility.ToJson(Draft.ToolRequirement) + "}", feature);
            // Rebuild any saved scene or prefab helpers that depend on the new card settings.
            if (prepare && feature is ObjectSpawnManager manager)
            {
                if (Draft.SpawnManagement.Mode == SpawnManagementMode.DayFlow || Draft.SpawnManagement.Animation.Enabled)
                    InteractionStagingAuthoring.Prepare(manager, "Spawn Staging");
                if (Draft.SpawnManagement.Mode == SpawnManagementMode.DayFlow)
                    SpawnFlowAuthoring.Prepare(manager);
            }
            if (prepare && feature is ObjectOutline outline)
                OutlineAuthoring.Rebuild(outline);
            if (feature is ObjectDegradation degradation)
                DegradationAudioAuthoring.Bind(degradation);
            if (prepare && feature is ObjectElasticDeformation or ObjectSpraySauce)
                ElasticAuthoring.Prepare(target);
            EditorUtility.SetDirty(feature);
            if (!EditorUtility.IsPersistent(feature))
                PrefabUtility.RecordPrefabInstancePropertyModifications(feature);
        }

        #endregion

        #endregion
    }
}

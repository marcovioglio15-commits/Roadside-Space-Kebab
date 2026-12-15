using System;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Keeps the selected card's draft and saved settings for Apply and Discard.</summary>
    [Serializable]
    internal sealed class SingleInteractionSession
    {
        #region Fields

        [Header("Selection")]
        [Tooltip("Type of card selected in the workspace.")]
        public SingleInteractionKind Kind;
        [Tooltip("Prefab file ID of the selected card.")]
        public long ComponentId;
        [Tooltip("Show the selected card's settings.")]
        public bool Expanded = true;
        [Tooltip("True when the selected card exists on the object.")]
        public bool HasBinding;
        [Header("Draft")]
        [Tooltip("Pending card settings saved by Apply.")]
        public SingleInteractionDraft Draft = new SingleInteractionDraft();
        [Tooltip("Card settings saved when the workspace opened this draft.")]
        public SingleInteractionDraft Baseline = new SingleInteractionDraft();

        #endregion

        #region Properties

        /// <summary>True when the selected card's draft differs from its saved copy.</summary>
        internal bool HasChanges => HasBinding && JsonUtility.ToJson(Draft) != JsonUtility.ToJson(Baseline);

        #endregion

        #region Methods

        #region Selection

        /// <summary>Finds the selected card by type and file ID, even when the object has several of that type.</summary>
        /// <param name="target">Workspace object in the prefab or its stage.</param>
        /// <returns>The matching component, or null when it is unavailable.</returns>
        internal ObjectSingleInteraction Resolve(GameObject target)
        {
            if (target != null)
                foreach (ObjectSingleInteraction feature in target.GetComponents<ObjectSingleInteraction>())
                    if (feature.Kind == Kind && (ComponentId == 0 || ObjectWorkspaceTarget.FileId(feature) == ComponentId))
                        return feature;
            return null;
        }

        /// <summary>Selects a card and loads its saved settings into the draft.</summary>
        /// <param name="feature">Selected card on the current workspace object.</param>
        internal void Select(ObjectSingleInteraction feature)
        {
            Kind = feature.Kind;
            ComponentId = ObjectWorkspaceTarget.FileId(feature);
            Read(feature.gameObject);
        }

        /// <summary>Reloads the card after selection or Discard.</summary>
        /// <param name="target">Current workspace object.</param>
        internal void Read(GameObject target)
        {
            // Keep the selected file ID even if the card went away.
            ObjectSingleInteraction feature = Resolve(target);
            HasBinding = feature != null;
            if (feature != null)
                ComponentId = ObjectWorkspaceTarget.FileId(feature);
            Draft = SingleInteractionDraft.Capture(feature);
            Baseline = ObjectWorkspace.Copy(Draft);
        }

        #endregion

        #region Transaction

        /// <summary>Checks that the card still exists and matches the saved copy before validating the draft.</summary>
        /// <param name="target">Object being edited in the workspace.</param>
        /// <param name="warning">First outside edit, missing card or invalid setting to fix.</param>
        /// <returns>True if there is nothing to apply or the draft is valid.</returns>
        internal bool TryValidate(GameObject target, out string warning)
        {
            warning = string.Empty;
            if (!HasChanges)
                return true;

            ObjectSingleInteraction feature = Resolve(target);
            if (feature == null || JsonUtility.ToJson(SingleInteractionDraft.Capture(feature)) != JsonUtility.ToJson(Baseline))
                warning = "The selected single interaction changed outside this session. Discard to reload it.";
            else if (EditorUtility.IsPersistent(feature) && !AssetDatabase.IsOpenForEdit(feature))
                warning = "The selected prefab is not writable.";
            return warning.Length == 0 && Draft.TryValidate(feature, out warning);
        }

        /// <summary>Saves one validated card as part of workspace Apply.</summary>
        /// <param name="target">Object receiving the pending settings.</param>
        /// <param name="prepare">True when Apply can add a Rigidbody needed by Eject.</param>
        /// <param name="recordUndo">True to record the card changes in Undo.</param>
        internal void Apply(GameObject target, bool prepare = true, bool recordUndo = true)
        {
            if (!HasChanges)
                return;
            ObjectSingleInteraction feature = Resolve(target);
            if (recordUndo)
                Undo.RecordObject(feature, "Apply " + Kind);
            // Self-ejection can need a body that stays kinematic until the launch.
            if (prepare && Kind == SingleInteractionKind.Eject && Draft.Eject.Behavior == EjectBehavior.Impulse && Draft.Eject.SelfEject && Draft.Eject.TemporaryPhysics && target.GetComponent<Rigidbody>() == null)
            {
                Rigidbody body = Undo.AddComponent<Rigidbody>(target);
                body.isKinematic = true;
                body.useGravity = false;
            }
            using (SerializedObject data = new SerializedObject(feature))
            {
                data.FindProperty("interactionName").stringValue = Draft.Name;
                data.FindProperty("action").objectReferenceValue = Draft.Action;
                data.FindProperty("m_Enabled").boolValue = Draft.Enabled;
                if (feature is ObjectGrab)
                    data.FindProperty("drawGizmos").boolValue = Draft.DrawGizmos;
                data.ApplyModifiedPropertiesWithoutUndo();
            }
            // Write the selected card's payload and keep the other component fields.
            string settings = Kind switch
            {
                SingleInteractionKind.Grab => "\"settings\":" + JsonUtility.ToJson(Draft.Grab),
                SingleInteractionKind.Dispenser => "\"settings\":" + JsonUtility.ToJson(Draft.Dispenser),
                SingleInteractionKind.Container => "\"settings\":" + JsonUtility.ToJson(Draft.Container),
                SingleInteractionKind.Eject => "\"settings\":" + JsonUtility.ToJson(Draft.Eject),
                SingleInteractionKind.TriggerAnimation => "\"settings\":" + JsonUtility.ToJson(Draft.TriggerAnimation),
                _ => "\"physics\":" + JsonUtility.ToJson(Draft.Release)
            };
            if (Kind == SingleInteractionKind.Throw)
                settings += ",\"trajectory\":" + JsonUtility.ToJson(Draft.Throw);
            JsonUtility.FromJsonOverwrite("{" + settings + ",\"flagChange\":" + JsonUtility.ToJson(Draft.FlagChange)
                + ",\"visualEffect\":" + JsonUtility.ToJson(Draft.VisualEffect)
                + ",\"toolRequirement\":" + JsonUtility.ToJson(Draft.ToolRequirement) + "}", feature);
            EditorUtility.SetDirty(feature);
            if (!EditorUtility.IsPersistent(feature))
                PrefabUtility.RecordPrefabInstancePropertyModifications(feature);
        }

        #endregion

        #endregion
    }
}

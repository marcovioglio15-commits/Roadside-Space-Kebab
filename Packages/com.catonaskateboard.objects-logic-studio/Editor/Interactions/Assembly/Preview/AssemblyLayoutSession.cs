using System;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Tracks a layout draft for recipe, container and contact magnets.</summary>
    [Serializable]
    internal sealed class AssemblyLayoutSession
    {
        #region Fields

        [Header("Layout")]
        [Tooltip("Object or preset draft that opened this preview.")]
        [SerializeField]
        private ObjectLayoutSource source = new ObjectLayoutSource();
        [Tooltip("Magnet positions and guides shown in the preview.")]
        public AssemblyProductDraft Draft = new AssemblyProductDraft();
        [Tooltip("Last layout read from the draft, used to detect changes from another window.")]
        [SerializeField]
        private AssemblyProductSettings baseline;
        [Tooltip("Item count that identifies an open fill step. Minus one means recipe or contact layout.")]
        [SerializeField]
        private int fillThreshold = -1;
        [Tooltip("Use the contact magnet layout instead of recipe or fill settings.")]
        [SerializeField]
        private bool contactMagnets;
        [Tooltip("Contact magnet positions and optional background model.")]
        [SerializeField]
        private ContactMagnetLayout contact = new ContactMagnetLayout();

        #endregion

        #region Properties

        /// <summary>Object whose meshes are shown in the preview.</summary>
        internal ObjectWorkspaceTarget Target => source.Target;
        /// <summary>Draft and sample object that opened this layout.</summary>
        internal ObjectLayoutSource Source => source;
        /// <summary>True when editing a container fill step.</summary>
        internal bool IsItemFill => fillThreshold >= 0;
        /// <summary>True when editing contact magnets.</summary>
        internal bool IsContact => contactMagnets;

        /// <summary>True if the layout has unapplied edits.</summary>
        internal bool HasChanges => IsContact ? contact.HasChanges : baseline != null && Capture(Draft.Settings) != Capture(baseline);
        /// <summary>Contact layout's optional background prefab.</summary>
        internal GameObject PreviewPrefab => IsContact ? contact.Settings.PreviewPrefab : null;

        #endregion

        #region Methods

        #region Transactions

        /// <summary>Checks whether a prefab edit would affect an unapplied layout.</summary>
        /// <param name="prefabGuid">GUID of the prefab being edited.</param>
        /// <param name="componentId">File ID of the card, or zero for the whole prefab.</param>
        /// <returns>True if this layout has edits for that prefab or card.</returns>
        internal bool HasPendingFor(string prefabGuid, long componentId)
        {
            return HasChanges && source.Uses(prefabGuid, componentId);
        }


        /// <summary>Reloads the layout from the parent draft when the preview has no changes of its own.</summary>
        internal void Refresh()
        {
            if (!HasChanges)
                Discard();
        }

        /// <summary>Opens a working copy of the selected product's magnets.</summary>
        /// <param name="workspace">Draft that opened the preview.</param>
        /// <param name="product">Product represented by the draft.</param>
        internal void Read(ObjectWorkspace workspace, ObjectAssemblyProduct product)
        {
            // Only the selected product card can open its layout.
            if (ObjectWorkspaceDrafts.Selected(workspace) != product)
                throw new InvalidOperationException("Open this preview from the product's settings.");
            contactMagnets = false;
            fillThreshold = -1;
            source.Capture(workspace);
            ReadDraft(workspace);
        }

        /// <summary>Opens the magnets that place the display pieces for one fill step.</summary>
        /// <param name="workspace">Draft of the container that owns the step.</param>
        /// <param name="threshold">Count that identifies the step.</param>
        internal void ReadFill(ObjectWorkspace workspace, int threshold)
        {
            contactMagnets = false;
            fillThreshold = threshold;
            source.Capture(workspace);
            ReadDraft(workspace);
        }

        /// <summary>Opens the magnet poses from a Contact Modification draft.</summary>
        /// <param name="workspace">Workspace holding the contact draft.</param>
        internal void ReadContact(ObjectWorkspace workspace)
        {
            contactMagnets = true;
            fillThreshold = -1;
            source.Capture(workspace);
            ReadDraft(workspace);
        }

        /// <summary>Discards local layout edits and reloads the latest parent draft.</summary>
        internal void Discard()
        {
            if (!source.Edit(ReadDraft, out _))
                baseline = null;
        }

        /// <summary>Validates and saves the open layout if its source has not changed elsewhere.</summary>
        /// <param name="warning">Missing source, invalid placement or conflicting edit.</param>
        /// <returns>True if Apply saved the layout.</returns>
        internal bool Apply(out string warning)
        {
            return source.Apply(workspace =>
            {
                if (IsContact)
                {
                    contact.Apply(workspace.Extended.Draft.Contact.MagnetLock);
                    return;
                }
                if (IsItemFill)
                {
                    ApplyFill(workspace);
                    return;
                }
                // Compare the magnets so other edits on this product can stay in the draft.
                AssemblyProductSettings current = workspace.Extended.Draft.AssemblyProduct.Settings;
                if (Capture(current) != Capture(baseline))
                    throw new InvalidOperationException("The layout changed in another window. Discard to reload it.");
                // Find the local card references before checking the recipe against its prefab.
                GameObject owner = workspace.Target.Resolve();
                AssemblyProductSettings proposal = workspace.Extended.Draft.AssemblyProduct.Resolve(owner.transform);
                proposal.Magnets = ObjectWorkspace.Copy(Draft).Settings.Magnets;
                if (!AssemblyValidation.TryValidate(owner, proposal, out string detail))
                    throw new InvalidOperationException(detail);
                current.Magnets = proposal.Magnets;
            }, IsItemFill ? Array.Empty<string>() : IsContact ? new[] { "Extended.Draft.Contact.MagnetLock.Magnets", "Extended.Draft.Contact.MagnetLock.PreviewPrefab" } : new[] { "Extended.Draft.AssemblyProduct.Settings.Magnets" }, ReadDraft, out warning, fillThreshold);
        }

        #endregion

        #region Snapshots

        /// <summary>Reads the current layout into the preview and saves its starting magnet values.</summary>
        /// <param name="workspace">Draft that supplied the layout.</param>
        private void ReadDraft(ObjectWorkspace workspace)
        {
            if (IsContact)
                contact.Read(workspace.Extended.Draft.Contact.MagnetLock);
            Draft = IsContact ? new AssemblyProductDraft { Settings = ContactMagnetControls.Preview(contact.Settings) }
                : IsItemFill ? new AssemblyProductDraft { Settings = FillPreview(FindStep(workspace).ItemFill) }
                : ObjectWorkspace.Copy(workspace.Extended.Draft.AssemblyProduct);
            baseline = ObjectWorkspace.Copy(new AssemblyProductSettings { Magnets = Draft.Settings.Magnets });
        }

        /// <summary>Updates the drawn guide layout after a contact magnet changes.</summary>
        internal void RefreshContactProjection()
        {
            // The preview uses the poses and models. Keep contact rules in their own draft.
            Draft.Settings = ContactMagnetControls.Preview(contact.Settings);
        }

        /// <summary>Copies a contact magnet's handle edits into the draft.</summary>
        /// <param name="index">Selected contact magnet.</param>
        /// <param name="position">Position in the owner's local space.</param>
        /// <param name="rotation">Angles in degrees in the owner's local space.</param>
        internal void SetContactPose(int index, Vector3 position, Vector3 rotation)
        {
            contact.Settings.Magnets[index].Position = position;
            contact.Settings.Magnets[index].Rotation = rotation;
        }

        /// <summary>Validates the edited fill positions and copies them into the matching step.</summary>
        /// <param name="workspace">Container draft receiving the magnets.</param>
        private void ApplyFill(ObjectWorkspace workspace)
        {
            InventoryFillStep step = FindStep(workspace);
            if (Capture(FillPreview(step.ItemFill)) != Capture(baseline))
                throw new InvalidOperationException("This fill layout changed in another window. Discard to reload it.");
            // Convert the shared preview poses back into the container's display settings.
            InventoryItemFill proposal = new InventoryItemFill
            {
                VisualPrefab = step.ItemFill.VisualPrefab,
                Magnets = Array.ConvertAll(Draft.Settings.Magnets, magnet => new InventoryFillMagnet
                {
                    Position = magnet.Position,
                    Rotation = magnet.Rotation,
                    Scale = magnet.Scale
                })
            };
            if (!proposal.TryValidate(step.Count, out string warning))
                throw new InvalidOperationException(warning);
            step.ItemFill = proposal;
        }

        /// <summary>Finds the fill step by its count and checks it can still open this preview.</summary>
        /// <param name="workspace">Draft that holds the fill steps.</param>
        /// <returns>Actual Item Fill step with the requested count and layout.</returns>
        private InventoryFillStep FindStep(ObjectWorkspace workspace)
        {
            InventoryFillStep match = null;
            foreach (InventoryFillStep step in workspace.Single.Draft.Container.FillSteps)
                if (step != null && step.Count == fillThreshold)
                {
                    if (match != null)
                        throw new InvalidOperationException("Fill steps need unique counts.");
                    match = step;
                }
            if (match is not { Mode: InventoryFillMode.ActualItemFill, ItemFill: { Magnets: not null } })
                throw new InvalidOperationException("The original Actual Item Fill step is no longer available.");
            return match;
        }

        /// <summary>Converts fill placements into the same guides the recipe preview can draw.</summary>
        /// <param name="fill">Container magnet layout and guide prefab.</param>
        /// <returns>Preview settings that display the fill magnets.</returns>
        private static AssemblyProductSettings FillPreview(InventoryItemFill fill)
        {
            return new AssemblyProductSettings
            {
                Magnets = Array.ConvertAll(fill.Magnets, magnet => new AssemblyMagnet
                {
                    Name = "Fill Unit",
                    PreviewPrefab = fill.VisualPrefab,
                    Position = magnet.Position,
                    Rotation = magnet.Rotation,
                    Scale = magnet.Scale
                })
            };
        }

        /// <summary>Serializes the magnet layout for comparisons with the parent draft.</summary>
        /// <param name="settings">Settings that contain the current layout.</param>
        /// <returns>JSON for the layout, or an empty string if no layout exists.</returns>
        private static string Capture(AssemblyProductSettings settings)
        {
            return settings != null ? JsonUtility.ToJson(new AssemblyProductSettings { Magnets = settings.Magnets }) : string.Empty;
        }

        #endregion

        #endregion
    }
}

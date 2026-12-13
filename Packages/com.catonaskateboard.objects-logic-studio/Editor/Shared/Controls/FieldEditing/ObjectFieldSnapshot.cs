using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Holds a copy of the draft with local references resolved for field transfers.</summary>
    internal sealed class ObjectFieldSnapshot : ScriptableObject
    {
        #region Fields

        [Tooltip("Single card settings copied for the transfer.")]
        public SingleInteractionDraft Single;
        [Tooltip("Extended card settings with local links resolved for the transfer.")]
        public ExtendedInteractionDraft Extended;
        [Tooltip("Hover detection and style copied for the transfer.")]
        public HoverConfiguration Hover;
        [Tooltip("Hover card bindings copied for the transfer.")]
        public HoverBindingDraft Binding;
        [Tooltip("Hover anchor found in the copied card's hierarchy, if assigned.")]
        public Transform Anchor;

        #endregion
        #region Methods
        #region Capture

        /// <summary>Copies the draft and resolves local links for the card being copied.</summary>
        /// <param name="workspace">Current tool draft.</param>
        /// <param name="source">Selected interaction.</param>
        internal void Read(ObjectWorkspace workspace, ObjectInteraction source)
        {
            Single = ObjectWorkspace.Copy(workspace.Single.Draft);
            Extended = ObjectWorkspace.Copy(workspace.Extended.Draft);
            Hover = ObjectWorkspace.Copy(workspace.Draft);
            Binding = ObjectWorkspace.Copy(workspace.Binding);
            // These cards save local IDs in the workspace. The transfer needs the actual references.
            switch (source)
            {
                case ObjectAvailableOrders:
                    Extended.Orders = workspace.Extended.Draft.ResolveOrders(source.gameObject);
                    break;
                case ObjectInteractionUnlock:
                    Extended.Unlock.Settings = workspace.Extended.Draft.Unlock.Resolve(source.transform.root);
                    break;
                case ObjectAssemblyProduct:
                    Extended.AssemblyProduct.Settings = workspace.Extended.Draft.AssemblyProduct.Resolve(source.transform);
                    break;
                case ObjectHover:
                    Anchor = HoverHierarchy.Resolve(source.transform, workspace.Binding.AnchorPath);
                    break;
            }
        }

        #endregion
        #endregion
    }
}

using System;
using System.Collections.Generic;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Shows an edge glow on the item's renderers, including ingredients added to an assembly.</summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(300)]
    [AddComponentMenu("Objects Logic Studio/Outline")]
    public sealed class ObjectOutline : ObjectExtendedInteraction
    {
        #region Serialized Fields

        [Header("Edge Glow")]
        [Tooltip("Set the glow colour, width and brightness, and choose when it shows.")]
        [SerializeField]
        private OutlineSettings settings = new OutlineSettings();
        [Tooltip("Mesh renderers collected from this object by Objects Logic Studio.")]
        [SerializeField]
        private Renderer[] renderers = Array.Empty<Renderer>();

        #endregion

        #region State

        private OutlineRendererState[] bindings = Array.Empty<OutlineRendererState>();
        private readonly Dictionary<ObjectAssemblyPart, OutlineRendererState[]> assembly = new Dictionary<ObjectAssemblyPart, OutlineRendererState[]>();
        private bool ready;
        private bool visible;
        private ObjectHover[] hovers = Array.Empty<ObjectHover>();

        #endregion

        #region Properties

        /// <summary>Saved glow settings shown in the Outline card.</summary>
        public OutlineSettings Settings => settings;
        /// <summary>Renderers on this item that the card can outline.</summary>
        public Renderer[] Renderers => renderers;
        /// <summary>Identifies the Outline card in the interaction stack.</summary>
        public override ExtendedInteractionKind Kind => ExtendedInteractionKind.Outline;

        #endregion

        #region Methods

        #region Lifecycle

        /// <summary>Refreshes the renderer list and glow settings when enabled.</summary>
        private void OnEnable()
        {
            if (InteractionRuntimeState.IsStaging)
                return;
            Refresh();
        }

        /// <summary>Refreshes active outlines when Play starts, including without scene reload.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Rebuild()
        {
            foreach (ObjectOutline outline in FindObjectsByType<ObjectOutline>())
                if (outline.isActiveAndEnabled)
                    outline.Refresh();
        }

        /// <summary>Takes the item's renderers out of the glow pass when the card is disabled.</summary>
        private void OnDisable()
        {
            if (InteractionRuntimeState.IsStaging)
                return;
            SetVisible(false);
        }

        /// <summary>Updates glow when settings, availability or the hover selection change.</summary>
        private void LateUpdate()
        {
            // Hover Only uses the cached labels. An item without Hover can still glow.
            bool show = ready && settings.Thickness > 0f && settings.Intensity > 0f && settings.Color.a > 0f
                && Available(InteractionChannels.Passive) && (!settings.HoverOnly || hovers.Length == 0 || IsHovered());
            if (visible != show)
                SetVisible(show);
        }

        #endregion

        #region Configuration

        /// <summary>Checks the cached Hover cards for a visible, available target.</summary>
        /// <returns>True if any Hover on the item currently qualifies.</returns>
        private bool IsHovered()
        {
            foreach (ObjectHover hover in hovers)
                if (hover != null && hover.IsHovered && hover.Available(InteractionChannels.Hover))
                    return true;
            return false;
        }

        /// <summary>Rebuilds renderer bindings after changing the item or its settings.</summary>
        public void Refresh()
        {
            // Remove the previous marks before reading the new renderer list.
            SetVisible(false);
            renderers = CollectRenderers();
            hovers = GetComponents<ObjectHover>();
            ready = TryValidate(out string warning);
            if (!ready)
            {
                Debug.LogWarning(warning, this);
                return;
            }
            bindings = Bind(renderers);
            foreach (OutlineRendererState[] group in assembly.Values)
                foreach (OutlineRendererState binding in group)
                    binding.Apply(settings);
        }

        /// <summary>Finds renderers for Apply or activation.</summary>
        /// <returns>Mesh renderers owned by this item, excluding temporary effects.</returns>
        public Renderer[] CollectRenderers()
        {
            // Assembly adds child items separately. This list can be empty until then.
            List<Renderer> sources = new List<Renderer>();
            foreach (Renderer source in GetComponentsInChildren<Renderer>(true))
                if (source is MeshRenderer or SkinnedMeshRenderer && source.GetComponentInParent<ObjectItem>(true) == Item
                    && source.GetComponentInParent<InteractionVfxInstance>(true) == null)
                    sources.Add(source);
            return sources.ToArray();
        }

        /// <summary>Sets up glow state for the item or one attached piece.</summary>
        /// <param name="sources">Renderers to check for glow.</param>
        /// <returns>Glow bindings for the supported mesh renderers.</returns>
        private OutlineRendererState[] Bind(Renderer[] sources)
        {
            List<OutlineRendererState> result = new List<OutlineRendererState>(sources.Length);
            foreach (Renderer source in sources)
                if (source is MeshRenderer or SkinnedMeshRenderer && source.GetComponentInParent<InteractionVfxInstance>(true) == null)
                {
                    OutlineRendererState binding = new OutlineRendererState(source);
                    // Keep the part registered even if the current settings cannot be applied yet.
                    if (ready)
                        binding.Apply(settings);
                    binding.SetVisible(visible);
                    result.Add(binding);
                }
            return result.ToArray();
        }

        /// <summary>Lets the product outline an ingredient while the ingredient's cards are suspended.</summary>
        /// <param name="part">Ingredient joining this product.</param>
        internal void AddPart(ObjectAssemblyPart part)
        {
            if (!assembly.ContainsKey(part))
                assembly.Add(part, Bind(part.GetComponentsInChildren<Renderer>(true)));
            if (!ready)
                Refresh();
        }

        /// <summary>Removes the product's glow from an ingredient before it becomes independent again.</summary>
        /// <param name="part">Ingredient leaving the product.</param>
        internal void RemovePart(ObjectAssemblyPart part)
        {
            if (assembly.Remove(part, out OutlineRendererState[] group))
                foreach (OutlineRendererState binding in group)
                    binding.SetVisible(false);
        }

        /// <summary>Checks glow settings and stored mesh renderer references.</summary>
        /// <param name="warning">First invalid glow setting or renderer reference.</param>
        /// <returns>True if the component can register its renderers.</returns>
        public override bool TryValidate(out string warning)
        {
            // An empty renderer list is valid. An ingredient can provide the first mesh later.
            warning = "Assign outline settings.";
            if (settings == null || !settings.TryValidate(out warning))
                return false;
            if (renderers == null)
            {
                warning = "Collect the original outline renderers in Objects Logic Studio.";
                return false;
            }
            foreach (Renderer source in renderers)
                if (source == null || source is not (MeshRenderer or SkinnedMeshRenderer) || !source.transform.IsChildOf(transform))
                {
                    warning = "An outline renderer is missing or belongs outside this item. Collect the renderers again in Objects Logic Studio.";
                    return false;
                }
            warning = string.Empty;
            return true;
        }

        /// <summary>Marks all item and ingredient renderers and signals when the glow becomes visible.</summary>
        /// <param name="value">True to show the glow.</param>
        private void SetVisible(bool value)
        {
            visible = value;
            foreach (OutlineRendererState binding in bindings)
                binding.SetVisible(value);
            foreach (OutlineRendererState[] group in assembly.Values)
                foreach (OutlineRendererState binding in group)
                    binding.SetVisible(value);
            // The two signals mark a successful show. Hiding only removes the render marks.
            if (value)
            {
                Signal(InteractionMoment.Started);
                Signal(InteractionMoment.Completed);
            }
        }

        #endregion

        #endregion
    }
}

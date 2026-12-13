using System;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Lists the asset and component types a group can reference.</summary>
    public enum InteractionGroupObjectKind
    {
        Asset, GameObject, Transform, RectTransform, Interaction, BoxCollider, SphereCollider, CapsuleCollider, MeshCollider,
        MeshRenderer, SkinnedMeshRenderer, SpriteRenderer, Rigidbody, AudioSource, Camera, Light, Animator, ParticleSystem, Canvas, CanvasGroup
    }

    /// <summary>Stores a shared asset or describes a component to find on the destination object.</summary>
    [Serializable]
    public sealed class InteractionGroupReference
    {
        #region Fields

        [Header("Compiled Reference")]
        [Tooltip("Shared asset to reuse on each destination.")]
        [HideInInspector]
        public UnityEngine.Object Asset;
        [Tooltip("Type of asset or local component to resolve.")]
        [HideInInspector]
        public InteractionGroupObjectKind Kind;
        [Tooltip("Interaction type to look for when Kind is Interaction.")]
        [HideInInspector]
        public InteractionRuntimeKind Interaction;
        [Tooltip("Path to the child under the destination root.")]
        [HideInInspector]
        public string Path = string.Empty;
        [Tooltip("Index among components of the selected type.")]
        [HideInInspector]
        public int Index;
        [Tooltip("Component count saved in the Editor. A different count blocks the import.")]
        [HideInInspector]
        public int Count;

        #endregion

        #region Methods

        #region Resolution

        /// <summary>Gets the shared asset or finds the matching slot in the destination hierarchy.</summary>
        /// <param name="root">Root of the object receiving these group settings.</param>
        /// <returns>The asset or local object, or null if the slot cannot be found.</returns>
        internal UnityEngine.Object Resolve(Transform root)
        {
            // Reuse asset links and resolve local paths on each destination.
            if (Kind == InteractionGroupObjectKind.Asset)
                return Asset;
            Transform branch = string.IsNullOrEmpty(Path) || Path == "." ? root : root.Find(Path);
            if (branch == null)
                return null;
            return Kind switch
            {
                InteractionGroupObjectKind.GameObject => branch.gameObject,
                InteractionGroupObjectKind.Transform => branch,
                InteractionGroupObjectKind.RectTransform => branch as RectTransform,
                InteractionGroupObjectKind.Interaction => ResolveInteraction(branch),
                InteractionGroupObjectKind.BoxCollider => Component<BoxCollider>(branch),
                InteractionGroupObjectKind.SphereCollider => Component<SphereCollider>(branch),
                InteractionGroupObjectKind.CapsuleCollider => Component<CapsuleCollider>(branch),
                InteractionGroupObjectKind.MeshCollider => Component<MeshCollider>(branch),
                InteractionGroupObjectKind.MeshRenderer => Component<MeshRenderer>(branch),
                InteractionGroupObjectKind.SkinnedMeshRenderer => Component<SkinnedMeshRenderer>(branch),
                InteractionGroupObjectKind.SpriteRenderer => Component<SpriteRenderer>(branch),
                InteractionGroupObjectKind.Rigidbody => Component<Rigidbody>(branch),
                InteractionGroupObjectKind.AudioSource => Component<AudioSource>(branch),
                InteractionGroupObjectKind.Camera => Component<Camera>(branch),
                InteractionGroupObjectKind.Light => Component<Light>(branch),
                InteractionGroupObjectKind.Animator => Component<Animator>(branch),
                InteractionGroupObjectKind.ParticleSystem => Component<ParticleSystem>(branch),
                InteractionGroupObjectKind.Canvas => Component<Canvas>(branch),
                InteractionGroupObjectKind.CanvasGroup => Component<CanvasGroup>(branch),
                _ => null
            };
        }

        /// <summary>Gets the component at the saved index if the count still matches.</summary>
        /// <typeparam name="T">Component type to look for.</typeparam>
        /// <param name="branch">Transform owning the selected component.</param>
        /// <returns>The component at that index, or null when the slot has changed.</returns>
        private T Component<T>(Transform branch) where T : Component
        {
            T[] components = branch.GetComponents<T>();
            return components.Length == Count && Index >= 0 && Index < components.Length ? components[Index] : null;
        }

        /// <summary>Finds the expected occurrence of an interaction type on this child.</summary>
        /// <param name="branch">Transform owning the interaction.</param>
        /// <returns>The saved interaction slot, or null if the index or count differs.</returns>
        private ObjectInteraction ResolveInteraction(Transform branch)
        {
            ObjectInteraction selected = null;
            int count = 0;
            // Count only interactions of the saved type on this child.
            foreach (ObjectInteraction feature in branch.GetComponents<ObjectInteraction>())
                if (InteractionRuntimeCatalog.KindOf(feature) == Interaction)
                {
                    if (count == Index)
                        selected = feature;
                    count++;
                }
            return count == Count ? selected : null;
        }

        #endregion

        #endregion
    }
}

using System;
using System.Collections.Generic;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Prepares group presets so contact rules can apply them in Play Mode and builds.</summary>
    internal static class InteractionGroupCompiler
    {
        #region Methods

        #region Compilation

        /// <summary>Converts the selected groups to runtime data and checks which input fields are needed.</summary>
        /// <param name="change">Contact operation that receives the prepared groups and any warning.</param>
        /// <returns>True when all required groups are present and can be prepared.</returns>
        internal static bool Compile(InteractionChangeSettings change)
        {
            change.GroupWarning = string.Empty;
            change.CompiledKind = change.Kind;
            if (!change.UsesGroups)
                return true;
            List<InteractionGroupPatch> patches = new List<InteractionGroupPatch>();
            try
            {
                // Use the same group preset type check as the group editors.
                if (change.GroupPresets == null || change.GroupPresets.Length == 0)
                    throw new InvalidOperationException("Choose at least one settings group.");
                foreach (ScriptableObject source in change.GroupPresets)
                {
                    if (source is not ObjectGroupPreset preset || !Matches(preset, change.Kind))
                        throw new InvalidOperationException("Choose settings groups for " + change.Kind + ".");
                    patches.Add(InteractionGroupWriter.Compile(preset, change.Kind));
                }
                change.Groups = patches.ToArray();
                change.RequiresAction = NeedsAction(change);
                return true;
            }
            catch (InvalidOperationException exception)
            {
                change.GroupWarning = exception.Message;
                change.Groups = Array.Empty<InteractionGroupPatch>();
                return false;
            }
        }

        /// <summary>Checks that the group's saved component type matches the contact operation.</summary>
        /// <param name="preset">Existing group asset.</param>
        /// <param name="kind">Interaction type receiving the group.</param>
        /// <returns>True when this is a compatible settings group.</returns>
        internal static bool Matches(ObjectGroupPreset preset, InteractionRuntimeKind kind)
        {
            return preset?.Group != null && preset.Group.TypeName == InteractionRuntimeCatalog.ComponentType(kind)?.FullName;
        }

        /// <summary>Checks whether the combined group settings use an input action.</summary>
        /// <param name="change">Operation whose groups have already been compiled.</param>
        /// <returns>True when its resulting configuration uses a start Button.</returns>
        private static bool NeedsAction(InteractionChangeSettings change)
        {
            // Use an inactive temporary component to inspect setting-dependent input.
            GameObject root = new GameObject("Group input context") { hideFlags = HideFlags.HideAndDontSave };
            root.SetActive(false);
            try
            {
                ObjectInteraction feature = InteractionRuntimeCatalog.Create(change.Kind, root);
                foreach (InteractionGroupPatch group in change.Groups)
                    if (!group.Apply(feature, out _))
                        return true;
                return feature switch
                {
                    ObjectDialogue dialogue => dialogue.Settings.NeedsStartAction,
                    ObjectSingleInteraction single => single.UsesInput,
                    ObjectContactModifier contact => contact.Settings.RequiresInput,
                    ObjectGravityGenerator gravity => gravity.Settings.UsesRestoreInput,
                    ObjectAmbient ambient => ambient.Settings.Mode == AmbientMode.Radio,
                    ObjectAssemblyStation station => station.Settings.Trigger == AssemblyStationTrigger.InputAction,
                    ObjectRequestedInteraction or ObjectSlice => true,
                    _ => false
                };
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        #endregion

        #region References

        /// <summary>Converts a group reference into a shared asset or a typed slot on the destination.</summary>
        /// <param name="link">Reference saved in the group preset.</param>
        /// <returns>Lookup data that the runtime can resolve.</returns>
        internal static InteractionGroupReference Reference(ObjectPresetLink link)
        {
            if (link.External)
                throw new InvalidOperationException("This group contains a scene reference. Choose a group using assets or local object references.");
            if (link.Asset != null)
                return new InteractionGroupReference { Asset = link.Asset, Kind = InteractionGroupObjectKind.Asset };
            Type type = Type.GetType(link.TypeName, false);
            InteractionGroupReference reference = new InteractionGroupReference { Path = link.Path, Index = link.Index, Count = link.Count };
            // Resolve the class name here so runtime lookup can use the saved type enum.
            foreach (InteractionRuntimeKind kind in Enum.GetValues(typeof(InteractionRuntimeKind)))
                if (InteractionRuntimeCatalog.ComponentType(kind) == type)
                {
                    reference.Kind = InteractionGroupObjectKind.Interaction;
                    reference.Interaction = kind;
                    return reference;
                }
            reference.Kind = type == typeof(GameObject) ? InteractionGroupObjectKind.GameObject
                : type == typeof(Transform) ? InteractionGroupObjectKind.Transform
                : type == typeof(RectTransform) ? InteractionGroupObjectKind.RectTransform
                : type == typeof(BoxCollider) ? InteractionGroupObjectKind.BoxCollider
                : type == typeof(SphereCollider) ? InteractionGroupObjectKind.SphereCollider
                : type == typeof(CapsuleCollider) ? InteractionGroupObjectKind.CapsuleCollider
                : type == typeof(MeshCollider) ? InteractionGroupObjectKind.MeshCollider
                : type == typeof(MeshRenderer) ? InteractionGroupObjectKind.MeshRenderer
                : type == typeof(SkinnedMeshRenderer) ? InteractionGroupObjectKind.SkinnedMeshRenderer
                : type == typeof(SpriteRenderer) ? InteractionGroupObjectKind.SpriteRenderer
                : type == typeof(Rigidbody) ? InteractionGroupObjectKind.Rigidbody
                : type == typeof(AudioSource) ? InteractionGroupObjectKind.AudioSource
                : type == typeof(Camera) ? InteractionGroupObjectKind.Camera
                : type == typeof(Light) ? InteractionGroupObjectKind.Light
                : type == typeof(Animator) ? InteractionGroupObjectKind.Animator
                : type == typeof(ParticleSystem) ? InteractionGroupObjectKind.ParticleSystem
                : type == typeof(Canvas) ? InteractionGroupObjectKind.Canvas
                : type == typeof(CanvasGroup) ? InteractionGroupObjectKind.CanvasGroup
                : throw new InvalidOperationException("The group cannot use this local reference. " + link.Label);
            return reference;
        }

        #endregion

        #endregion
    }
}

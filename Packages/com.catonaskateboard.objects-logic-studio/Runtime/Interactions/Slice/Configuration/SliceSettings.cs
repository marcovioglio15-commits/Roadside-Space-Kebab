using System;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Chooses the ingredient label sent to the FMOD slice event.</summary>
    public enum SliceIngredient { Bread, Crunchy, Full }

    /// <summary>Chooses the cut or bottle-opening sound for a successful step.</summary>
    public enum SliceSound { IngredientSlice, BottleOpen }

    /// <summary>Chooses how a cut launches loose prefab outputs.</summary>
    public enum SliceOutputLaunch { FromWeapon, DirectionalBurst }

    /// <summary>Sets the prefab and pose of one cut output.</summary>
    [Serializable]
    public sealed class SliceSpawn
    {
        #region Fields

        [Tooltip("Active prefab to spawn when the step runs.")]
        public GameObject Prefab;
        [Tooltip("Spawn offset in the sliced object's local space.")]
        public Vector3 Position;
        [Tooltip("Spawn angles in degrees relative to the sliced object.")]
        public Vector3 Rotation;

        #endregion
    }

    /// <summary>Holds the visual changes, new pieces and consumption choice for one cut.</summary>
    [Serializable]
    public sealed class SliceStep
    {
        #region Fields

        [Tooltip("Name shown for this step in the sequence.")]
        public string Name = "Slice";
        [Tooltip("Remove the original item at the final cut. Spawned pieces and running effects keep their own lifetime.")]
        public bool Consume;
        [Tooltip("Keep the new pieces in hand when a held item is consumed. Move overlapping pieces apart before carrying them.")]
        public bool KeepOutputsHeld;
        [Tooltip("Throw one piece per press and centre the rest in the hand. Drop releases every remaining piece.")]
        public bool ThrowAsShuriken = true;
        [Tooltip("Meshes to swap on the original item. Each swap can update its MeshCollider too.")]
        public ContactMeshReplacement[] Meshes = Array.Empty<ContactMeshReplacement>();
        [Tooltip("Replacement lists of materials for existing renderers.")]
        public ItemMaterialReplacement[] Materials = Array.Empty<ItemMaterialReplacement>();
        [Tooltip("Prefabs to spawn when this step runs.")]
        public SliceSpawn[] Spawns = Array.Empty<SliceSpawn>();
        [Tooltip("Use the weapon's shatter settings or set a launch speed and spread for this step.")]
        public SliceOutputLaunch OutputLaunch;
        [Tooltip("Speed added to each loose output in metres per second.")]
        [Range(0f, 20f)]
        public float LaunchSpeed = 3f;
        [Tooltip("Maximum angle in degrees from the incoming shot or the item's forward axis.")]
        [Range(0f, 90f)]
        public float LaunchSpread = 35f;

        #endregion
    }

    /// <summary>Sets the cut order, targeting and sound for a Slice card.</summary>
    [Serializable]
    public sealed class SliceSettings
    {
        #region Fields

        [Header("Targeting")]
        [Tooltip("How the player must aim and how far they can reach to cut.")]
        public TransferTargetSettings Target = new TransferTargetSettings();
        [Tooltip("Higher priority wins between eligible cuts. If tied, the closer cut wins.")]
        public int Priority;
        [Tooltip("Advance only on a direct hit from a weapon tool.")]
        public bool WeaponHitOnly;
        [Tooltip("If enabled, a matching object must touch the item when each cut starts.")]
        public FlagContactRequirement Contact = new FlagContactRequirement();
        [Header("Sequence")]
        [Tooltip("Seconds to wait between cuts. Zero allows the next button press immediately.")]
        [Range(0f, 5f)]
        public float Interval = 0.15f;
        [Tooltip("Cuts in order. The first sends Started. The last sends Completed.")]
        public SliceStep[] Steps = Array.Empty<SliceStep>();

        [Header("Slice Audio")]
        [Tooltip("Play a sound after each successful cut.")]
        public bool Sound = true;
        [Tooltip("Choose the ingredient cut or bottle-opening sound.")]
        public SliceSound SoundEvent;
        [Tooltip("Ingredient label for the cut sound.")]
        public SliceIngredient Ingredient = SliceIngredient.Full;

        #endregion

        #region Methods

        #region Validation

        /// <summary>Checks targeting, audio and each cut before the item looks up its own renderers.</summary>
        /// <param name="warning">First incomplete or invalid setting.</param>
        /// <returns>True if the sequence data is ready to use on an item.</returns>
        public bool TryValidate(out string warning)
        {
            warning = "Slice targeting is missing.";
            if (Target == null || !Target.TryValidate(out warning))
                return false;
            warning = "Configure Slice contact settings.";
            if (Contact == null || !Contact.TryValidate(out warning))
                return false;
            warning = "Choose a supported Slice sound and ingredient label for the enabled cue.";
            if (Sound && (SoundEvent is not (SliceSound.IngredientSlice or SliceSound.BottleOpen)
                || SoundEvent == SliceSound.IngredientSlice && Ingredient is not (SliceIngredient.Bread or SliceIngredient.Crunchy or SliceIngredient.Full)))
                return false;
            if (!InteractionValues.Finite(Interval) || Interval < 0f || Steps == null || Steps.Length == 0)
            {
                warning = "Set a finite interval of 0 or more and add at least one step.";
                return false;
            }
            // Only the last cut can consume the source. Held replacements need usable bodies.
            for (int index = 0; index < Steps.Length; index++)
            {
                SliceStep step = Steps[index];
                if (step == null || step.Meshes == null || step.Materials == null || step.Spawns == null
                    || !step.Consume && step.Meshes.Length + step.Materials.Length + step.Spawns.Length == 0)
                {
                    warning = "Each Slice step needs a visual change, a prefab output or final consumption.";
                    return false;
                }
                if (step.Consume && index != Steps.Length - 1)
                {
                    warning = "Move the step that consumes the item to the end of the sequence.";
                    return false;
                }
                if (step.Consume && step.KeepOutputsHeld && step.Spawns.Length == 0)
                {
                    warning = "Keep Outputs Held needs at least one replacement prefab on the consuming step.";
                    return false;
                }
                if (step.OutputLaunch is not (SliceOutputLaunch.FromWeapon or SliceOutputLaunch.DirectionalBurst)
                    || step.OutputLaunch == SliceOutputLaunch.DirectionalBurst && (step.Spawns.Length == 0
                        || !float.IsFinite(step.LaunchSpeed) || step.LaunchSpeed < 0f
                        || !float.IsFinite(step.LaunchSpread) || step.LaunchSpread < 0f || step.LaunchSpread > 90f))
                {
                    warning = "Directional Burst needs an output, a finite non-negative speed and a spread from 0 to 90 degrees.";
                    return false;
                }
                if (!step.Consume && !ItemAppearanceSettings.TryValidate(step.Meshes, step.Materials, out warning))
                    return false;
                // Every output needs a prefab and a valid local pose.
                foreach (SliceSpawn spawn in step.Spawns)
                {
                    if (spawn == null || !SpawnManagementSettings.Prefab(spawn.Prefab) || !spawn.Prefab.activeSelf
                        || !InteractionValues.Finite(spawn.Position) || !InteractionValues.Finite(spawn.Rotation))
                    {
                        warning = "Choose active prefab roots and finite local poses for Slice outputs.";
                        return false;
                    }
                    if (step.Consume && step.KeepOutputsHeld && !ObjectGrab.ValidateBody(spawn.Prefab, out warning))
                        return false;
                    if (step.OutputLaunch == SliceOutputLaunch.DirectionalBurst
                        && (!spawn.Prefab.TryGetComponent(out Rigidbody body) || body.isKinematic))
                    {
                        warning = "Directional Burst outputs need a dynamic Rigidbody on the prefab root.";
                        return false;
                    }
                }
            }
            warning = string.Empty;
            return true;
        }

        #endregion

        #endregion
    }
}

using CatOnASkateboard.PlayerStudio;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Prepares one cut, then updates the mesh or spawns its pieces.</summary>
    internal sealed class SliceStepRun
    {
        #region State

        private readonly ItemAppearanceChanges appearance;
        private readonly SliceStep step;

        #endregion

        #region Methods

        #region Preparation

        /// <summary>Stores the cut and its prepared appearance changes until it runs.</summary>
        /// <param name="changes">Appearance changes, or null when the cut consumes the item.</param>
        /// <param name="configuration">Step with the output prefabs and their poses.</param>
        private SliceStepRun(ItemAppearanceChanges changes, SliceStep configuration)
        {
            appearance = changes;
            step = configuration;
        }

        /// <summary>Checks the current mesh and renderer targets before changing the item.</summary>
        /// <param name="item">Object the cut will change.</param>
        /// <param name="step">Cut settings that passed validation.</param>
        /// <param name="run">Prepared cut on success.</param>
        /// <param name="warning">First target that could not be found or used.</param>
        /// <returns>True if the cut is ready to apply.</returns>
        internal static bool TryPrepare(ObjectItem item, SliceStep step, out SliceStepRun run, out string warning)
        {
            // Check the paths again because the hierarchy can change between cuts.
            run = null;
            warning = string.Empty;
            ItemAppearanceChanges changes = null;
            if (!step.Consume && !ItemAppearanceChanges.TryPrepare(item, step.Meshes, step.Materials, out changes, out warning))
                return false;
            run = new SliceStepRun(changes, step);
            return true;
        }

        #endregion

        #region Commit

        /// <summary>Updates the source and spawns pieces in the scene or the carry group.</summary>
        /// <param name="owner">Sliced object's root, used for output poses and scene.</param>
        internal void Commit(Transform owner)
        {
            // Apply visual changes before creating outputs from the current source pose.
            appearance?.Commit();
            bool held = owner.TryGetComponent(out ObjectGrab carried) && carried.IsHeld;
            SliceCarryGroup group = step.Consume && step.KeepOutputsHeld && held
                ? SliceCarryGroup.Create(carried, step.Spawns.Length, step.ThrowAsShuriken) : null;
            bool weaponHit = InteractionProjectileInput.Active && InteractionProjectileInput.Allows(owner)
                && InteractionProjectileInput.Tool is { IsWeapon: true };
            bool burst = group == null && step.OutputLaunch == SliceOutputLaunch.DirectionalBurst;
            Collider[] sourceShapes = burst && !step.Consume ? owner.GetComponentsInChildren<Collider>() : null;
            PlayerToolImpactForceSettings force = group == null && !burst && step.Spawns.Length > 0 && weaponHit
                ? InteractionProjectileInput.Tool.Weapon?.SimulatedImpactForce : null;
            bool shatter = force is { Enabled: true, SliceShattering: true } && (!held || !force.IgnoreCarriedObjects);
            Vector3 incoming = weaponHit ? InteractionProjectileInput.Velocity : Vector3.zero;
            Vector3 burstAxis = incoming.sqrMagnitude > 0.0001f ? incoming.normalized : owner.forward;
            Quaternion burstFrame = burst ? Quaternion.FromToRotation(Vector3.forward, burstAxis) : Quaternion.identity;
            Vector3 shotBias = shatter ? Vector3.ProjectOnPlane(InteractionProjectileInput.Velocity, Vector3.up).normalized * 0.28f : Vector3.zero;
            float phase = burst || shatter ? Random.Range(0f, 360f) : 0f;
            // A square-root speed multiplier scales flight range on level ground.
            float launchScale = shatter ? Mathf.Sqrt(force.SliceDistanceMultiplier) : 1f;
            // Send loose pieces in different directions only when shattering is enabled.
            for (int index = 0; index < step.Spawns.Length; index++)
            {
                SliceSpawn spawn = step.Spawns[index];
                GameObject created = group != null ? ObjectSpawnHistory.Create(spawn.Prefab, group.transform, false)
                    : ObjectSpawnHistory.Create(spawn.Prefab, owner.TransformPoint(spawn.Position), owner.rotation * Quaternion.Euler(spawn.Rotation));
                if (group != null)
                    created.transform.SetPositionAndRotation(owner.TransformPoint(spawn.Position), owner.rotation * Quaternion.Euler(spawn.Rotation));
                else
                    SceneManager.MoveGameObjectToScene(created, owner.gameObject.scene);
                Vector3 velocity = Vector3.zero;
                Vector3 tumble = Vector3.zero;
                if (burst)
                {
                    Quaternion spread = Quaternion.AngleAxis(step.Spawns.Length > 1 ? step.LaunchSpread : 0f, Vector3.up);
                    Quaternion aroundAxis = Quaternion.AngleAxis(phase + 360f * index / step.Spawns.Length, Vector3.forward);
                    velocity = burstFrame * aroundAxis * spread * Vector3.forward * step.LaunchSpeed;
                }
                if (shatter)
                {
                    Vector3 heading = Quaternion.AngleAxis(phase + 360f * index / step.Spawns.Length, Vector3.up) * Vector3.forward;
                    force.SampleBurst((heading + shotBias).normalized, 1f, out velocity, out tumble);
                    velocity *= launchScale;
                }
                if (shatter || burst)
                {
                    Collider[] shapes = created.TryGetComponent(out ObjectGrab piece) ? piece.Colliders : created.GetComponentsInChildren<Collider>();
                    if (weaponHit)
                        ShotBurstCollisions.Add(shapes);
                    if (sourceShapes != null)
                        ShotBurstCollisions.IgnoreBriefly(shapes, sourceShapes);
                }
                ObjectSpawnPhysics.Protect(created, velocity, tumble);
                ObjectGravityGenerator.IncludeSpawn(created);
                group?.Add(created);
            }
            group?.Take(carried);
        }

        #endregion

        #endregion
    }
}

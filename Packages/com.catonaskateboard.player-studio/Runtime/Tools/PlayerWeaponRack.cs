using System.Collections.Generic;
using UnityEngine;

namespace CatOnASkateboard.PlayerStudio
{
    /// <summary>Keeps the carried originals in wheel order and animates their arm-local positions.</summary>
    internal sealed class PlayerWeaponRack
    {
        #region State

        /// <summary>Retains the current transition when pickup or release changes the spacing.</summary>
        private sealed class Slot
        {
            internal readonly Transform Root;
            internal readonly IPlayerAdditionalWeapon Weapon;
            internal readonly IPlayerAdditionalWeaponClearance Clearance;
            internal Pose Prepared;
            internal Quaternion AimOffset = Quaternion.identity;
            internal float FromAngle;
            internal float ToAngle;
            internal Vector3 From;
            internal Vector3 To;

            #region Methods

            /// <summary>Caches the weapon and its optional geometry for the life of this slot.</summary>
            /// <param name="root">Carried Rigidbody transform.</param>
            /// <param name="weapon">Equipped source for this slot.</param>
            internal Slot(Transform root, IPlayerAdditionalWeapon weapon)
            {
                Root = root;
                Weapon = weapon;
                Clearance = weapon as IPlayerAdditionalWeaponClearance;
            }

            #endregion
        }

        private readonly List<Slot> slots = new List<Slot>();
        private readonly PlayerAdditionalTool settings;
        private readonly Transform model;
        private readonly Quaternion modelRest;
        private readonly Vector3 modelPosition;
        private PlayerToolRotationFollow follow;
        private Transform followView;
        private Quaternion viewLag = Quaternion.identity;
        private Vector3 pull;
        private float retreat;
        private float retreatVelocity;
        private int preparedFrame = -1;
        private float modelStart;
        private float modelEnd;
        private float started;
        private int selected;

        #endregion
        #region Properties

        internal Transform Root => slots.Count > 0 ? slots[selected].Root : null;
        internal IPlayerAdditionalWeapon Weapon => slots.Count > 0 ? slots[selected].Weapon : null;
        internal int Count => slots.Count;
        internal bool HasSpace => Count == 0 || settings.WeaponRotation
            && Count < (settings.FixedSlots ? settings.ParkedPositions.Length + 1 : settings.Capacity);
        private float Progress => settings.WeaponRotation ? Mathf.SmoothStep(0f, 1f, (Time.time - started) / settings.SwitchDuration) : 1f;

        #endregion
        #region Methods
        #region Ownership

        /// <summary>Creates the optional visual once per configured arm.</summary>
        /// <param name="settings">Additional weapon layout.</param>
        /// <param name="arm">Arm attachment point.</param>
        internal PlayerWeaponRack(PlayerAdditionalTool settings, Transform arm)
        {
            this.settings = settings;
            if (settings.ArmModel == null)
                return;
            model = Object.Instantiate(settings.ArmModel, arm, false).transform;
            modelRest = model.localRotation;
            modelPosition = model.localPosition;
            model.gameObject.SetActive(false);
        }

        /// <summary>Adds a held original without disturbing the current fire input.</summary>
        /// <param name="root">Carried transform.</param>
        /// <param name="weapon">Fire behaviour of the new slot.</param>
        internal void Add(Transform root, IPlayerAdditionalWeapon weapon)
        {
            Capture();
            slots.Add(new Slot(root, weapon));
            Arrange();
            if (model != null)
                model.gameObject.SetActive(true);
        }

        /// <summary>Releases one object, keeping the next surviving slot selected.</summary>
        /// <param name="root">Object leaving the arm.</param>
        internal void Remove(Transform root)
        {
            int index = Find(root);
            if (index < 0)
                return;
            Capture();
            IPlayerAdditionalWeapon removed = slots[index].Weapon;
            slots.RemoveAt(index);
            if (selected > index)
                selected--;
            if (selected >= Count)
                selected = 0;
            Arrange();
            if (Count == 0)
            {
                retreat = retreatVelocity = 0f;
                pull = Vector3.zero;
                follow = default;
                followView = null;
                viewLag = Quaternion.identity;
            }
            if (Count == 0 && model != null)
            {
                modelStart = modelEnd = 0f;
                model.localRotation = modelRest;
                model.gameObject.SetActive(false);
            }
            removed.StopFire();
            removed.Unequipped();
        }

        /// <summary>Releases the remaining weapons and their optional visual on player teardown.</summary>
        internal void Dispose()
        {
            while (Count > 0)
                Remove(Root);
            if (model != null)
                Object.Destroy(model.gameObject);
        }

        /// <summary>Finds a small rack slot by its original object identity.</summary>
        /// <param name="root">Carried object.</param>
        /// <returns>Slot index or minus one after release.</returns>
        private int Find(Transform root)
        {
            for (int index = 0; index < Count; index++)
                if (slots[index].Root == root)
                    return index;
            return -1;
        }

        #endregion
        #region Motion

        /// <summary>Stops the old stream before switching the selected slot.</summary>
        /// <param name="step">Signed step in slot order.</param>
        internal void Switch(int step)
        {
            if (Count < 2)
                return;
            Weapon.StopFire();
            Capture();
            selected = (selected + step + Count) % Count;
            modelEnd = modelStart - step * 360f / Count;
            Arrange(step);
        }

        /// <summary>Samples the interrupted poses before slot order or occupancy changes.</summary>
        private void Capture()
        {
            float t = Progress;
            foreach (Slot slot in slots)
            {
                slot.FromAngle = Mathf.Lerp(slot.FromAngle, slot.ToAngle, t);
                slot.From = Vector3.Lerp(slot.From, slot.To, t);
            }
            modelStart = Mathf.Lerp(modelStart, modelEnd, t);
        }

        /// <summary>Distributes occupied slots around the wheel or assigns explicit parking offsets.</summary>
        /// <param name="step">Direction used when either half-turn would reach the same place.</param>
        private void Arrange(int step = 1)
        {
            started = Time.time;
            preparedFrame = -1;
            for (int index = 0; index < Count; index++)
            {
                Slot slot = slots[index];
                int relative = (index - selected + Count) % Count;
                float angle = 360f * relative / Count;
                float turn = Mathf.DeltaAngle(slot.FromAngle, angle);
                slot.ToAngle = slot.FromAngle + (Mathf.Approximately(turn, 180f) ? -180f * step : turn);
                slot.To = settings.WeaponRotation && settings.FixedSlots && relative > 0
                    ? settings.ParkedPositions[relative - 1] : Vector3.zero;
            }
        }

        /// <summary>Resolves wheel poses and their single extension limit before any held body follows.</summary>
        /// <param name="arm">Final arm pose after camera and use animation.</param>
        /// <param name="rotation">Rest rotation configured for the weapon.</param>
        /// <param name="view">Camera defining the direction toward the player.</param>
        internal void Present(Transform arm, Quaternion rotation, Transform view)
        {
            if (!settings.WeaponRotation || preparedFrame == Time.frameCount)
                return;
            preparedFrame = Time.frameCount;

            // Follow view turns once for the whole rack, including the slot positions and the optional model.
            if (settings.SmoothRotation)
            {
                Quaternion rotationFrame = view.rotation;
                followView = view;
                viewLag = rotationFrame * follow.Sample(rotationFrame, Time.deltaTime, settings.RotationResponse,
                    settings.MaximumRotationLag) * Quaternion.Inverse(rotationFrame);
            }
            else if (followView != null)
            {
                follow = default;
                followView = null;
                viewLag = Quaternion.identity;
                retreatVelocity = 0f;
            }
            Pose mount = MountPose(arm);
            Vector3 center = mount.position + mount.rotation * settings.Position;
            Vector3 forward = view.forward;
            Quaternion cleanRotation = mount.rotation * rotation;
            float progress = Progress;
            bool testsWorld = false;
            foreach (Slot slot in slots)
            {
                slot.Prepared = new Pose(center + mount.rotation * Offset(slot, progress), cleanRotation);
                testsWorld |= slot.Clearance != null;
            }

            // Sweep out from the player's side so the rack cannot reappear beyond a thin obstacle.
            if (testsWorld)
            {
                Physics.SyncTransforms();
                float depth = Mathf.Max(0.35f, Vector3.Dot(center - view.position, forward) + 0.3f);
                float preferred = settings.SmoothRotation
                    ? Mathf.SmoothDamp(retreat, 0f, ref retreatVelocity, 2f / settings.RotationResponse)
                    : Mathf.MoveTowards(retreat, 0f, Time.deltaTime * 2f);
                float aimWeight = settings.SmoothRotation ? 1f - Mathf.Exp(-settings.RotationResponse * Time.deltaTime) : 1f;
                PrepareRotations(cleanRotation, -forward * retreat, aimWeight);
                float resolved = Retraction(forward, depth, preferred);
                // Aim from the actual standoff and recheck clearance if the corrected nozzle turns.
                if (Mathf.Abs(resolved - retreat) > 0.001f && PrepareRotations(cleanRotation, -forward * resolved, aimWeight))
                    resolved = Retraction(forward, depth, preferred);
                if (!Mathf.Approximately(preferred, resolved))
                    retreatVelocity = 0f;
                retreat = resolved;

                // Commit after both candidate sweeps so contact does not advance the aim filter twice.
                if (settings.SmoothRotation)
                {
                    Quaternion inverse = Quaternion.Inverse(cleanRotation);
                    foreach (Slot slot in slots)
                        slot.AimOffset = inverse * slot.Prepared.rotation;
                }
            }
            else
                retreat = 0f;
            pull = -forward * retreat;
            if (model == null)
                return;
            model.position = mount.position + viewLag * arm.TransformVector(modelPosition) + pull;
            if (settings.RotateArmModel || settings.SmoothRotation)
                model.rotation = mount.rotation * (settings.RotateArmModel
                    ? Quaternion.AngleAxis(Mathf.Lerp(modelStart, modelEnd, progress), Vector3.forward) * modelRest : modelRest);
        }

        /// <summary>Applies the last presentation offset around the view without writing to the arm's transform.</summary>
        /// <param name="arm">Clean arm transform supplied by animation.</param>
        /// <returns>World pose used by the rack before clearance.</returns>
        private Pose MountPose(Transform arm)
        {
            if (followView == null)
                return new Pose(arm.position, arm.rotation);
            Vector3 pivot = followView.position;
            return new Pose(pivot + viewLag * (arm.position - pivot), viewLag * arm.rotation);
        }

        /// <summary>Samples muzzle rotations at a shared rack depth for the next clearance sweep.</summary>
        /// <param name="rotation">Rest rotation for the current arm and layout.</param>
        /// <param name="retraction">World offset from the rack's fully extended position.</param>
        /// <param name="weight">Amount of the current aim adjustment applied this frame.</param>
        /// <returns>True when a new rotation requires checking the collider again.</returns>
        private bool PrepareRotations(Quaternion rotation, Vector3 retraction, float weight)
        {
            bool changed = false;
            foreach (Slot slot in slots)
            {
                if (slot.Clearance == null)
                    continue;
                // Keep the nominal position for the shared sweep and use the displaced pivot for aim.
                Pose pose = new Pose(slot.Prepared.position + retraction, rotation);
                Quaternion aimed = slot.Clearance.PrepareRackPose(pose).rotation;
                // Smooth depth changes in rack space so camera motion still carries the active bottle immediately.
                if (weight < 1f)
                    aimed = Quaternion.Slerp(rotation * slot.AimOffset, aimed, weight);
                changed |= Quaternion.Angle(slot.Prepared.rotation, aimed) > 0.1f;
                slot.Prepared.rotation = aimed;
            }
            return changed;
        }

        /// <summary>Constrains the preferred extension to the travel shared by all slots.</summary>
        /// <param name="forward">Direction from the player toward the rack.</param>
        /// <param name="depth">Available depth behind the nominal position.</param>
        /// <param name="preferred">Smoothed retreat before collision limits.</param>
        /// <returns>Single backwards offset for this frame.</returns>
        private float Retraction(Vector3 forward, float depth, float preferred)
        {
            // Try nearby starting planes when geometry encloses the usual retracted pose.
            const int planes = 5;
            for (int plane = 0; plane < planes; plane++)
            {
                float back = depth * (1f - (float)plane / planes);
                float travel = back;
                foreach (Slot slot in slots)
                {
                    if (slot.Clearance == null)
                        continue;
                    Pose start = new Pose(slot.Prepared.position - forward * back, slot.Prepared.rotation);
                    travel = slot.Clearance.RackTravel(start, forward, travel);
                    if (travel < 0f)
                        break;
                }
                if (travel >= 0f)
                    return Mathf.Clamp(preferred, back - travel, back);
            }
            return depth;
        }

        /// <summary>Reads a slot from the same layout and retraction used by the rest of the rack.</summary>
        /// <param name="root">Carried object.</param>
        /// <param name="arm">Arm carrying the rack.</param>
        /// <param name="rotation">Rest rotation configured for the weapon.</param>
        /// <param name="pose">Prepared world pose for this slot.</param>
        /// <returns>True when the object occupies this rack.</returns>
        internal bool TryPose(Transform root, Transform arm, Quaternion rotation, out Pose pose)
        {
            pose = default;
            int index = Find(root);
            if (index < 0)
                return false;
            Slot slot = slots[index];
            // Fixed-step queries can read a pose before render presentation.
            bool prepared = preparedFrame == Time.frameCount;
            pose = slot.Prepared;
            if (!prepared)
            {
                Pose mount = MountPose(arm);
                pose = new Pose(mount.position + mount.rotation * (settings.Position + Offset(slot, Progress)), mount.rotation * rotation);
            }
            pose.position += pull;
            if (!prepared && settings.WeaponRotation)
            {
                if (settings.SmoothRotation)
                    pose.rotation *= slot.AimOffset;
                else if (slot.Clearance != null)
                    pose = slot.Clearance.PrepareRackPose(pose);
            }
            return true;
        }

        /// <summary>Samples the layout relative to the active slot.</summary>
        /// <param name="slot">Slot and its current transition.</param>
        /// <param name="progress">Shared transition progress.</param>
        /// <returns>Metres relative to the active slot.</returns>
        private Vector3 Offset(Slot slot, float progress)
        {
            if (!settings.WeaponRotation)
                return Vector3.zero;
            return settings.FixedSlots ? Vector3.Lerp(slot.From, slot.To, progress)
                : (Quaternion.AngleAxis(Mathf.Lerp(slot.FromAngle, slot.ToAngle, progress), Vector3.forward)
                    * Vector3.right - Vector3.right) * settings.Radius;
        }

        #endregion
        #endregion
    }
}

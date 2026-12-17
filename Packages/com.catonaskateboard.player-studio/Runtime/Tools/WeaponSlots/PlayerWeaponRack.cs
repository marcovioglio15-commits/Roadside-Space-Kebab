using System.Collections.Generic;
using UnityEngine;

namespace CatOnASkateboard.PlayerStudio
{
    /// <summary>Places the original held objects on the additional arm and moves them between slots.</summary>
    internal sealed class PlayerWeaponRack
    {
        #region State

        /// <summary>Holds one carried object and its current and target rack poses.</summary>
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

            /// <summary>Stores the held object and its optional clearance checks.</summary>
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

        /// <summary>Root of the object in the active slot.</summary>
        internal Transform Root => slots.Count > 0 ? slots[selected].Root : null;
        /// <summary>Firing behavior of the active held object.</summary>
        internal IPlayerAdditionalWeapon Weapon => slots.Count > 0 ? slots[selected].Weapon : null;
        /// <summary>Number of carried objects on the rack.</summary>
        internal int Count => slots.Count;
        /// <summary>Whether the rack can accept another carried object.</summary>
        internal bool HasSpace => Count == 0 || settings.WeaponRotation && Count < settings.Capacity
            && (!settings.FixedSlots || Count <= settings.ParkedPositions.Length);
        /// <summary>Current eased progress for moving between slot poses.</summary>
        private float Progress => settings.WeaponRotation ? Mathf.SmoothStep(0f, 1f, (Time.time - started) / settings.SwitchDuration) : 1f;

        #endregion
        #region Methods
        #region Ownership

        /// <summary>Creates and parks the optional model before the rack carries an object.</summary>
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

        /// <summary>Adds the grabbed object and updates its slot while keeping the active selection.</summary>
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

        /// <summary>Removes one carried object and selects a surviving slot if needed.</summary>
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
            // An empty rack starts with no lag or retraction at the next pickup.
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

        /// <summary>Releases the carried slots and removes the model when Player Tools stops.</summary>
        internal void Dispose()
        {
            while (Count > 0)
                Remove(Root);
            if (model != null)
                Object.Destroy(model.gameObject);
        }

        /// <summary>Finds the slot for the original carried object.</summary>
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

        /// <summary>Saves the current poses so a new switch, pickup, or drop can start from them.</summary>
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

        /// <summary>Assigns new target positions to the occupied slots using the active slot as the origin.</summary>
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
                // Use the switch direction to choose between equal half turns.
                float turn = Mathf.DeltaAngle(slot.FromAngle, angle);
                slot.ToAngle = slot.FromAngle + (Mathf.Approximately(turn, 180f) ? -180f * step : turn);
                slot.To = settings.WeaponRotation && settings.FixedSlots && relative > 0
                    ? settings.ParkedPositions[relative - 1] : Vector3.zero;
            }
        }

        /// <summary>Prepares all slot poses and one shared retraction before the carried bodies follow.</summary>
        /// <param name="arm">Final arm pose after camera and use animation.</param>
        /// <param name="rotation">Rest rotation configured for the weapon.</param>
        /// <param name="view">Camera defining the direction toward the player.</param>
        internal void Present(Transform arm, Quaternion rotation, Transform view)
        {
            if (!settings.WeaponRotation || preparedFrame == Time.frameCount)
                return;
            preparedFrame = Time.frameCount;

            // Apply one follow offset to the slots and model so they move together.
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

            // Sweep outward from the player's side to keep every slot in front of nearby cover.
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
                // Recheck clearance if aiming from the retracted pose changes a nozzle's rotation.
                if (Mathf.Abs(resolved - retreat) > 0.001f && PrepareRotations(cleanRotation, -forward * resolved, aimWeight))
                    resolved = Retraction(forward, depth, preferred);
                if (!Mathf.Approximately(preferred, resolved))
                    retreatVelocity = 0f;
                retreat = resolved;

                // Save the aim offset once after both clearance checks.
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

        /// <summary>Calculates the rack mount after applying rotation lag around the view.</summary>
        /// <param name="arm">Arm transform after animation.</param>
        /// <returns>World mount pose before retraction.</returns>
        private Pose MountPose(Transform arm)
        {
            if (followView == null)
                return new Pose(arm.position, arm.rotation);
            Vector3 pivot = followView.position;
            return new Pose(pivot + viewLag * (arm.position - pivot), viewLag * arm.rotation);
        }

        /// <summary>Updates each nozzle's aim at a proposed shared retraction.</summary>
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
                // Aim from the retracted position and keep the original position for the sweep.
                Pose pose = new Pose(slot.Prepared.position + retraction, rotation);
                Quaternion aimed = slot.Clearance.PrepareRackPose(pose).rotation;
                // Smooth only the aim offset so the view still moves the whole rack this frame.
                if (weight < 1f)
                    aimed = Quaternion.Slerp(rotation * slot.AimOffset, aimed, weight);
                changed |= Quaternion.Angle(slot.Prepared.rotation, aimed) > 0.1f;
                slot.Prepared.rotation = aimed;
            }
            return changed;
        }

        /// <summary>Finds how far the whole rack can extend without any slot hitting an obstacle.</summary>
        /// <param name="forward">Direction from the player toward the rack.</param>
        /// <param name="depth">Available depth behind the nominal position.</param>
        /// <param name="preferred">Smoothed retreat before collision limits.</param>
        /// <returns>Retraction distance shared by all slots.</returns>
        private float Retraction(Vector3 forward, float depth, float preferred)
        {
            // Try several starting depths if the usual retracted pose already overlaps geometry.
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

        /// <summary>Gets one carried object's pose using the current layout and shared retraction.</summary>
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
            // Physics can ask before this frame's rack update. Use the current mount as a fallback.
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

        /// <summary>Calculates a parked offset for the slot's current wheel or direct move.</summary>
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

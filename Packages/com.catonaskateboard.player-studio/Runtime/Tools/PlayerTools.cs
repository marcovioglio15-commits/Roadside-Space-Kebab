using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CatOnASkateboard.PlayerStudio
{
    /// <summary>Owns active tool selection and staged transform transitions for one player.</summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(200)]
    [RequireComponent(typeof(PlayerHost))]
    [AddComponentMenu("Player Studio/Player Tools")]
    public sealed class PlayerTools : MonoBehaviour
    {
        #region State

        private PlayerToolsPreset configuration;
        private PlayerToolCommands commands;
        private PlayerAdditionalTools additional;
        private PlayerToolRuntime[] behaviors;
        private PlayerToolIdleMotion arm;
        private Transform[] targets;
        private Transform[] modelChildren;
        private PlayerToolPose[] original;
        private PlayerToolSlotTransition[] transitions;
        private PlayerToolAnimationRun[] entrances;
        private PlayerToolAnimationRun[] exits;
        private int active = -1;
        private int requested = -1;
        private int destination = -1;
        private int phase;
        private float elapsed;
        private bool ready;
        private bool hasSlots;
        private bool useRequested;
        private bool reloadRequested;
        private Guid useActionId;

        #endregion

        #region Properties

        /// <summary>The settled active identity; transitions expose no usable tool.</summary>
        public PlayerTool ActiveTool => ready && phase == 0 && active >= 0 ? configuration.Tools[active].Tool : null;
        /// <summary>Independent weapon available while the matching object is held.</summary>
        public PlayerTool ActiveAdditionalWeapon => ready ? additional?.Tool : null;

        /// <summary>Fire action reserved by the equipped additional weapon.</summary>
        public Guid AdditionalWeaponActionId => ready && additional != null ? additional.ActionId : Guid.Empty;

        /// <summary>Whether outgoing, slot or incoming motion is still running.</summary>
        public bool IsSwitching => phase != 0;
        /// <summary>Whether configuration and visual bindings passed initialization.</summary>
        public bool IsReady => ready;
        /// <summary>Whether the active tool is playing use or reload keyframes.</summary>
        public bool IsUsing => ready && active >= 0 && behaviors[active].IsBusy;
        /// <summary>Whether the active tool is playing its reload combo.</summary>
        public bool IsReloading => ready && active >= 0 && behaviors[active].IsReloading;
        /// <summary>Rounds remaining for the settled tool, or minus one for unlimited use or no active tool.</summary>
        public int Ammunition => ActiveTool != null ? behaviors[active].Ammunition : -1;
        /// <summary>Emitted after a tool has reached its active slot and completed its incoming animation.</summary>
        public event Action<PlayerTool> Changed;
        /// <summary>Emitted when an active tool accepts a use command, before its final muzzle shot.</summary>
        public event Action<PlayerTool> Used;
        /// <summary>Stable action currently assigned to Use Tool, shared with optional impact interaction routing.</summary>
        public Guid UseActionId => useActionId;
        /// <summary>Emitted once for each real bullet collision after the bullet returns to its pool.</summary>
        public static event Action<PlayerToolHit> ProjectileHit;
        /// <summary>Emitted for a cursor weapon contact so the interaction package can arbitrate it and confirm any deferred feedback.</summary>
        public static event Action<PlayerToolHit> CursorUsed;
        /// <summary>Reports the primary hit and optional nearby contacts together. The list is valid during the callback.</summary>
        public static event Action<PlayerToolHit, IReadOnlyList<PlayerToolAreaContact>> ImpactContacts;
        /// <summary>Supplies held shapes absent from scene queries when world collisions are disabled.</summary>
        public static event Func<Transform, Collider[]> CarriedTargetShapes;

        #endregion

        #region Methods

        #region Lifecycle

        /// <summary>Clears external projectile listeners before packages register for a new Play session.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetProjectileEvents()
        {
            // Disabled domain reload must not preserve listeners from a previous gameplay session.
            ProjectileHit = null;
            CursorUsed = null;
            ImpactContacts = null;
            CarriedTargetShapes = null;
        }

        /// <summary>Reads the optional carry provider without searching the scene.</summary>
        /// <param name="player">Player whose cursor is being aimed or fired.</param>
        /// <returns>Borrowed collider array for this player's non-colliding held object.</returns>
        internal static Collider[] QueryCarriedTargetShapes(Transform player) => CarriedTargetShapes?.Invoke(player);

        /// <summary>Publishes one impact, preserving the primary event for existing listeners.</summary>
        /// <param name="hit">Confirmed primary contact.</param>
        /// <param name="area">Reusable list of nearby contacts, or null when area impact is disabled.</param>
        internal static void PublishImpact(PlayerToolHit hit, IReadOnlyList<PlayerToolAreaContact> area)
        {
            ImpactContacts?.Invoke(hit, area);
            if (hit.IsCursorUse)
                CursorUsed?.Invoke(hit);
            else
                ProjectileHit?.Invoke(hit);
        }

        /// <summary>Plays deferred cursor impact feedback after a connected interaction accepts the captured contact.</summary>
        /// <param name="hit">Successful cursor request belonging to this player.</param>
        public void ConfirmCursorHit(PlayerToolHit hit)
        {
            // A later tool switch does not redirect feedback to a different tool's effects.
            if (!ready || !isActiveAndEnabled || !hit.IsCursorUse || hit.Shooter != this)
                return;
            int index = configuration.IndexOf(hit.Tool);
            if (index >= 0)
                behaviors[index].ConfirmCursorHit(hit);
        }

        /// <summary>Initializes after PlayerInput have completed startup.</summary>
        private void Start()
        {
            // Resolve configured modules once; weapon visual pools are prewarmed after binding succeeds.
            Initialize();
        }

        /// <summary>Restarts a previously disabled module on its next update.</summary>
        private void OnEnable()
        {
            // Start handles first activation; later activation uses the same initialization path.
            ready = false;
        }

        /// <summary>Releases input callbacks and restores the original visual poses.</summary>
        private void OnDisable()
        {
            Release();
        }

        /// <summary>Restores retained scene objects before starting another Play session.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Rebuild()
        {
            // One startup scan also supports sessions with both domain and scene reload disabled.
            foreach (PlayerTools tools in FindObjectsByType<PlayerTools>())
                if (tools.isActiveAndEnabled)
                    tools.Release();
        }

        /// <summary>Releases input ownership and restores cached visual transforms before initialization.</summary>
        private void Release()
        {
            // Disabling during a switch must not leave a half-animated model on the next enable.
            additional?.Release();
            additional = null;
            commands?.Dispose();
            commands = null;
            RestorePresentation();
            if (behaviors != null)
                foreach (PlayerToolRuntime behavior in behaviors)
                    behavior?.Dispose();
            behaviors = null;
            arm = null;
            if (modelChildren != null)
                for (int index = 0; index < modelChildren.Length; index++)
                    if (modelChildren[index] != null)
                        original[index].Apply(modelChildren[index]);
            modelChildren = null;
            configuration = null;
            ready = false;
            phase = 0;
            useRequested = reloadRequested = false;
            active = requested = destination = -1;
        }

        /// <summary>Consumes queued selection and samples transforms only during a transition.</summary>
        private void Update()
        {
            // Re-enable initialization runs once and does not retry invalid presets each frame.
            if (!ready)
            {
                if (configuration == null)
                    Initialize();
                return;
            }
            commands?.Refresh();
            additional?.Update(Time.timeScale > 0f ? Time.deltaTime : 0f);
            if (Time.timeScale <= 0f)
            {
                useRequested = reloadRequested = false;
                return;
            }
            RestorePresentation();
            if (active >= 0)
                behaviors[active].Advance(Time.deltaTime);
            if (phase == 0 && requested != active && !IsUsing)
                BeginSwitch();
            if (phase != 0)
                Advance(Time.deltaTime);
            // Selection has priority over an activation queued during the same frame.
            if (ActiveTool != null && requested == active)
            {
                if (reloadRequested)
                    behaviors[active].Reload();
                else if (useRequested && behaviors[active].CanUse
                    && (ActiveAdditionalWeapon == null || additional.ActionId != useActionId))
                {
                    behaviors[active].Use();
                    Used?.Invoke(ActiveTool);
                }
            }
            useRequested = reloadRequested = false;
        }

        /// <summary>Applies reversible idle and aim after the camera and all configured animation poses.</summary>
        private void LateUpdate()
        {
            if (!ready || Time.deltaTime <= 0f)
                return;
            // Parked tools and switching players still own their emitted effects.
            double now = Time.timeAsDouble;
            foreach (PlayerToolRuntime behavior in behaviors)
                behavior.AdvanceEffects(now);
            if (ActiveTool == null)
                return;
            if (!IsUsing)
                arm?.Sample(Time.deltaTime);
            arm?.SampleRotation(Time.deltaTime);
            behaviors[active].Present(Time.deltaTime);
        }

        /// <summary>Continues bullet physics independently of the selected tool.</summary>
        private void FixedUpdate()
        {
            if (!ready)
                return;
            foreach (PlayerToolRuntime behavior in behaviors)
                behavior.Simulate(Time.fixedDeltaTime);
        }

        /// <summary>Removes procedural layers in reverse order before editing or restoring base transforms.</summary>
        private void RestorePresentation()
        {
            // Aim was applied after idle, so it is removed first.
            if (behaviors != null && active >= 0)
                behaviors[active]?.RestoreAim();
            arm?.Restore();
        }

        /// <summary>Builds immutable target bindings and validates every animation before moving anything.</summary>
        private void Initialize()
        {
            // A missing optional module is inert; invalid assigned configuration reports once.
            PlayerHost host = GetComponent<PlayerHost>();
            configuration = host.MasterPreset != null ? host.MasterPreset.ToolsPreset : null;
            if (configuration == null)
            {
                enabled = false;
                return;
            }
            if (!configuration.TryValidate(out string warning))
            {
                Debug.LogWarning(warning, this);
                return;
            }
            PlayerToolInputSettings inputSettings = host.MasterPreset.InputPreset != null ? host.MasterPreset.InputPreset.Tools : null;
            useActionId = inputSettings?.Activate != null && inputSettings.Activate.action != null ? inputSettings.Activate.action.id : Guid.Empty;
            if (inputSettings != null && !inputSettings.TryValidate(out warning, !configuration.SingleTool))
            {
                Debug.LogWarning(warning, this);
                return;
            }
            Transform model = PlayerHierarchy.Resolve(transform, configuration.RootPath);
            HashSet<Transform> moved = new HashSet<Transform>();
            PlayerCameraRig camera = GetComponent<PlayerCameraRig>();
            behaviors = new PlayerToolRuntime[configuration.Tools.Length];
            arm = configuration.Arm.Enabled ? new PlayerToolIdleMotion(configuration.Arm, model) : null;
            if (model == null || arm != null && !arm.CollectTargets(moved, transform, camera != null && camera.View != null ? camera.View.transform : null))
            {
                Debug.LogWarning("Select an existing Tools hierarchy and a player arm below the player root. A smoothed arm must not contain the camera.", this);
                return;
            }
            targets = new Transform[configuration.Tools.Length];
            transitions = new PlayerToolSlotTransition[targets.Length];
            entrances = new PlayerToolAnimationRun[targets.Length];
            exits = new PlayerToolAnimationRun[targets.Length];
            Transform commonParent = null;
            hasSlots = false;
            for (int index = 0; index < targets.Length; index++)
            {
                PlayerToolEntry entry = configuration.Tools[index];
                bool moveVisual = !configuration.SingleTool && entry.MoveVisual;
                targets[index] = moveVisual ? PlayerHierarchy.Resolve(model, entry.Path) : null;
                entrances[index] = new PlayerToolAnimationRun(!configuration.SingleTool ? entry.Tool.SwitchIn : null, model);
                exits[index] = new PlayerToolAnimationRun(!configuration.SingleTool ? entry.Tool.SwitchOut : null, model);
                behaviors[index] = new PlayerToolRuntime(entry.Tool, model, transform, camera);
                if (moveVisual && (targets[index] == null || targets[index] == transform)
                    || !entrances[index].CollectTargets(moved, transform) || !exits[index].CollectTargets(moved, transform)
                    || !behaviors[index].CollectTargets(moved, transform)
                    || configuration.Layout == PlayerToolLayout.Cyclic && targets[index] != null
                    && commonParent != null && targets[index].parent != commonParent)
                {
                    Debug.LogWarning("Select existing tool/animation children. Cyclic slots need a common parent; Auto Aim needs an existing player camera and a visual pivot containing its muzzle.", this);
                    return;
                }
                if (targets[index] != null)
                {
                    moved.Add(targets[index]);
                    commonParent = targets[index].parent;
                    hasSlots = true;
                }
            }
            modelChildren = new Transform[moved.Count];
            moved.CopyTo(modelChildren);
            original = new PlayerToolPose[modelChildren.Length];
            for (int index = 0; index < modelChildren.Length; index++)
                original[index] = PlayerToolPose.Read(modelChildren[index]);
            active = requested = configuration.SingleTool ? 0 : configuration.IndexOf(configuration.InitialTool);
            for (int index = 0; index < targets.Length; index++)
                if (targets[index] != null)
                    configuration.Destination(index, active).Apply(targets[index]);
            foreach (PlayerToolRuntime behavior in behaviors)
                behavior.Prepare(transform);
            ready = true;
            PlayerInput input = GetComponent<PlayerInput>();
            if (configuration.AdditionalTools is { Length: > 0 })
                additional = new PlayerAdditionalTools(configuration.AdditionalTools, transform, input, camera, moved);
            commands = new PlayerToolCommands(this, input, inputSettings, !configuration.SingleTool);
        }

        #endregion

        #region Additional Weapons

        /// <summary>Whether the selected secondary arm can keep more than one weapon.</summary>
        public bool RotatingAdditionalArm => ready && additional != null && additional.Rotating;

        /// <summary>Clears remaining carry slots when the observer releases this player.</summary>
        public void ClearAdditionalWeapons() => additional?.Clear();

        /// <summary>Object currently receiving secondary fire and release input.</summary>
        public Transform SelectedAdditionalObject => ready ? additional?.ActiveRoot : null;

        /// <summary>Checks for a free position on the occupied secondary arm.</summary>
        /// <param name="tool">Tool identity on the candidate pickup.</param>
        /// <returns>True when another object using this identity fits.</returns>
        public bool CanAddAdditionalWeapon(PlayerTool tool) => ready && additional != null && additional.CanAdd(tool);

        /// <summary>Equips a carried object in the configured independent arm.</summary>
        /// <param name="tool">Additional identity configured in this player's preset.</param>
        /// <param name="root">Object whose body will follow the arm.</param>
        /// <param name="weapon">Projectile behavior owned by the held object.</param>
        /// <returns>True when this player claimed the additional weapon.</returns>
        public bool EquipAdditionalWeapon(PlayerTool tool, Transform root, IPlayerAdditionalWeapon weapon)
        {
            return ready && isActiveAndEnabled && additional != null && additional.Equip(tool, root, weapon);
        }

        /// <summary>Restores the arm and stops firing if the specified object owns the slot.</summary>
        /// <param name="root">Object returning to its normal interactions.</param>
        public void ReleaseAdditionalWeapon(Transform root)
        {
            additional?.Release(root);
        }

        /// <summary>Updates the active fire animation before the carried object follows its arm.</summary>
        /// <param name="root">Object following the additional arm.</param>
        /// <param name="delta">Scaled interval to advance the animation.</param>
        public void PresentAdditionalWeapon(Transform root, float delta)
        {
            if (ready && additional != null && (additional.Rotating || additional.ActiveRoot == root))
                additional.Present(delta);
        }

        /// <summary>Reads the independent carry pose without changing the object's hierarchy.</summary>
        /// <param name="root">Object requesting its pose.</param>
        /// <param name="pose">Receives the additional arm's world pose.</param>
        /// <returns>True when the object owns an equipped additional weapon.</returns>
        public bool TryGetAdditionalWeaponPose(Transform root, out Pose pose)
        {
            pose = default;
            return ready && additional != null && additional.TryPose(root, out pose);
        }

        /// <summary>Turns a held weapon toward a point using its offset outlet and clean arm pose.</summary>
        /// <param name="pose">Current carry pose supplied by the weapon arm.</param>
        /// <param name="outletOffset">World displacement from the arm pose to the outlet.</param>
        /// <param name="outletForward">Current world forward direction of the outlet.</param>
        /// <param name="target">Point the launch direction must intersect, after gravity compensation.</param>
        /// <returns>World rotation for the held weapon, preserving the original pose if it cannot align.</returns>
        public static Quaternion AlignAdditionalOutlet(Pose pose, Vector3 outletOffset, Vector3 outletForward, Vector3 target)
        {
            return PlayerToolAimPose.Solve(pose.position, outletOffset, outletForward, target, 0.02f, out Quaternion correction)
                ? correction * pose.rotation : pose.rotation;
        }

        /// <summary>Captures the additional weapon identity for a projectile that can outlive pickup.</summary>
        /// <param name="root">Carried object firing the shot.</param>
        /// <param name="origin">World launch position.</param>
        /// <returns>Weapon contact data, or default when this object does not own the active arm.</returns>
        public PlayerAdditionalShot CaptureAdditionalShot(Transform root, Vector3 origin)
        {
            return ready && additional != null && additional.ActiveRoot == root
                ? new PlayerAdditionalShot(this, additional.Tool, additional.ActionId, origin) : default;
        }

        /// <summary>Supplies the selected weapon with a cursor ray for custom projectile queries.</summary>
        /// <param name="root">Equipped source.</param>
        /// <param name="ray">World cursor ray.</param>
        /// <param name="distance">Maximum query distance.</param>
        /// <param name="layers">Visible camera layers.</param>
        /// <returns>True when the equipped source uses cursor aim.</returns>
        public bool TryGetAdditionalAimRay(Transform root, out Ray ray, out float distance, out int layers)
        {
            ray = default;
            distance = 0f;
            layers = 0;
            return ready && additional != null && additional.ActiveRoot == root && additional.AimRay(out ray, out distance, out layers);
        }

        /// <summary>Finds the active additional weapon's cursor destination.</summary>
        /// <param name="root">Firing object that owns the additional weapon.</param>
        /// <param name="layers">Layers the projectile can strike.</param>
        /// <param name="point">Receives the destination in world space.</param>
        /// <param name="accepts">Optional contact filter for the projectile being aimed.</param>
        /// <returns>True when cursor aiming is available for this shot.</returns>
        public bool TryAimAdditionalWeapon(Transform root, LayerMask layers, out Vector3 point, Predicate<RaycastHit> accepts = null)
        {
            point = default;
            return ready && additional != null && additional.ActiveRoot == root && additional.TryAim(layers, out point, accepts);
        }

        #endregion

        #region Input

        /// <summary>Queues the most recent explicit selection, including null to park every tool.</summary>
        /// <param name="tool">Configured identity or null for no tool.</param>
        /// <returns>True when this module accepted the selection.</returns>
        public bool Select(PlayerTool tool)
        {
            // A request made during motion starts after the current transition finishes.
            if (!ready || !isActiveAndEnabled || configuration.SingleTool || tool != null && configuration.IndexOf(tool) < 0)
                return false;
            requested = configuration.IndexOf(tool);
            return true;
        }

        /// <summary>Queues the next tool in the configured order.</summary>
        public void Cycle()
        {
            // Rapid input advances from the pending selection without interrupting a transform mid-track.
            if (ready && isActiveAndEnabled && !configuration.SingleTool && configuration.Tools.Length > 0)
                requested = (requested + 1) % configuration.Tools.Length;
        }

        /// <summary>Queues one use of the settled tool for the next update.</summary>
        /// <returns>True when the tool is available and the request was queued.</returns>
        public bool Use()
        {
            // No delayed activation is retained through a switch, pause or cooldown.
            if (!isActiveAndEnabled || Time.timeScale <= 0f || ActiveTool == null || requested != active
                || useRequested || reloadRequested || !behaviors[active].CanUse)
                return false;
            useRequested = true;
            return true;
        }

        /// <summary>Queues the settled tool's optional reload combo.</summary>
        /// <returns>True when a reload request was accepted.</returns>
        public bool Reload()
        {
            if (!isActiveAndEnabled || Time.timeScale <= 0f || ActiveTool == null || requested != active
                || IsUsing || useRequested || reloadRequested || !behaviors[active].CanReload)
                return false;
            reloadRequested = true;
            return true;
        }

        #endregion

        #region Transitions

        /// <summary>Starts outgoing motion while keeping the requested destination stable for this switch.</summary>
        private void BeginSwitch()
        {
            // A later input can change requested without redirecting the active animation.
            destination = requested;
            phase = 1;
            elapsed = 0f;
            if (active >= 0)
            {
                behaviors[active].Park();
                exits[active].Begin();
            }
        }

        /// <summary>Completes outgoing animation, slot interpolation and incoming animation in order.</summary>
        /// <param name="delta">Scaled seconds available to this update.</param>
        private void Advance(float delta)
        {
            // Carry unused frame time across phase boundaries, including zero-duration slots.
            for (int step = 0; step < 3 && phase != 0; step++)
            {
                float duration = phase switch
                {
                    1 => active >= 0 ? exits[active].Duration : 0f,
                    2 => hasSlots ? configuration.SwitchDuration : 0f,
                    _ => destination >= 0 ? entrances[destination].Duration : 0f
                };
                float consumed = Mathf.Min(delta, Mathf.Max(0f, duration - elapsed));
                elapsed += consumed;
                delta -= consumed;
                switch (phase)
                {
                    case 1 when active >= 0:
                        exits[active].Sample(elapsed);
                        break;
                    case 2:
                        SampleSlots(duration > 0f ? Mathf.SmoothStep(0f, 1f, elapsed / duration) : 1f);
                        break;
                    case 3 when destination >= 0:
                        entrances[destination].Sample(elapsed);
                        break;
                }
                if (elapsed < duration)
                    return;
                elapsed = 0f;
                phase++;
                if (phase == 2)
                    for (int index = 0; index < targets.Length; index++)
                        if (targets[index] != null)
                            transitions[index] = new PlayerToolSlotTransition(PlayerToolPose.Read(targets[index]),
                                configuration.Destination(index, destination), configuration);
                if (phase == 3 && destination >= 0)
                    entrances[destination].Begin();
                if (phase == 4)
                {
                    active = destination;
                    phase = 0;
                    Changed?.Invoke(ActiveTool);
                }
            }
        }

        /// <summary>Moves every slotted visual together, reusing buffers captured at the phase boundary.</summary>
        /// <param name="amount">Eased normalized slot progress.</param>
        private void SampleSlots(float amount)
        {
            // Endpoints and wheel geometry were captured once at the phase boundary.
            for (int index = 0; index < targets.Length; index++)
                if (targets[index] != null)
                    transitions[index].Apply(targets[index], amount);
        }

        #endregion

        #endregion
    }
}

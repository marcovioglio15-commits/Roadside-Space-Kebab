using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CatOnASkateboard.PlayerStudio
{
    /// <summary>Runs a player's main tool selection, slot movement, and additional carried tools.</summary>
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

        /// <summary>Main tool that finished switching and is ready to receive input.</summary>
        public PlayerTool ActiveTool => ready && phase == 0 && active >= 0 ? configuration.Tools[active].Tool : null;
        /// <summary>Additional tool supplied by the active held object.</summary>
        public PlayerTool ActiveAdditionalWeapon => ready ? additional?.Tool : null;

        /// <summary>Fire action ID used by the active carried tool.</summary>
        public Guid AdditionalWeaponActionId => ready && additional != null ? additional.ActionId : Guid.Empty;

        /// <summary>Whether the switch-out clip, slot move, or switch-in clip is running.</summary>
        public bool IsSwitching => phase != 0;
        /// <summary>Whether tool setup passed and the runtime is active.</summary>
        public bool IsReady => ready;
        /// <summary>Whether the active tool is using, firing, or reloading.</summary>
        public bool IsUsing => ready && active >= 0 && behaviors[active].IsBusy;
        /// <summary>Whether the active tool is playing its reload combo.</summary>
        public bool IsReloading => ready && active >= 0 && behaviors[active].IsReloading;
        /// <summary>Rounds left for the active tool. -1 means unlimited or no active tool.</summary>
        public int Ammunition => ActiveTool != null ? behaviors[active].Ammunition : -1;
        /// <summary>Reports the new selection after its slot move and switch-in clip finish.</summary>
        public event Action<PlayerTool> Changed;
        /// <summary>Reports an accepted use before the tool fires from the final muzzle pose.</summary>
        public event Action<PlayerTool> Used;
        /// <summary>Action ID used to match Use Tool input and impact interactions.</summary>
        public Guid UseActionId => useActionId;
        /// <summary>Reports a projectile hit after returning its visual to the pool.</summary>
        public static event Action<PlayerToolHit> ProjectileHit;
        /// <summary>Reports a cursor hit so the interaction package can choose which action accepts it.</summary>
        public static event Action<PlayerToolHit> CursorUsed;
        /// <summary>Reports the main hit and nearby contacts. Read the area list during the callback.</summary>
        public static event Action<PlayerToolHit, IReadOnlyList<PlayerToolAreaContact>> ImpactContacts;
        /// <summary>Lets the carry system supply held colliders when their world collisions are off.</summary>
        public static event Func<Transform, Collider[]> CarriedTargetShapes;

        #endregion

        #region Methods

        #region Lifecycle

        /// <summary>Clears static hit listeners and carry providers before the next Play session.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetProjectileEvents()
        {
            ProjectileHit = null;
            CursorUsed = null;
            ImpactContacts = null;
            CarriedTargetShapes = null;
        }

        /// <summary>Asks the carry system for a held item's colliders.</summary>
        /// <param name="player">Player whose cursor is being aimed or fired.</param>
        /// <returns>Collider array supplied for the held object, if any.</returns>
        internal static Collider[] QueryCarriedTargetShapes(Transform player) => CarriedTargetShapes?.Invoke(player);

        /// <summary>Reports the full impact first, then the cursor or projectile event for the main hit.</summary>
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

        /// <summary>Confirms a cursor hit so the original tool can play its deferred impact effect.</summary>
        /// <param name="hit">Successful cursor request belonging to this player.</param>
        public void ConfirmCursorHit(PlayerToolHit hit)
        {
            // Look up the firing tool because the player may have switched slots during travel.
            if (!ready || !isActiveAndEnabled || !hit.IsCursorUse || hit.Shooter != this)
                return;
            int index = configuration.IndexOf(hit.Tool);
            if (index >= 0)
                behaviors[index].ConfirmCursorHit(hit);
        }

        /// <summary>Sets up tools after the player components finish their initial enable callbacks.</summary>
        private void Start()
        {
            Initialize();
        }

        /// <summary>Marks the module for setup when it is enabled again.</summary>
        private void OnEnable()
        {
            ready = false;
        }

        /// <summary>Releases input callbacks and restores the original visual poses.</summary>
        private void OnDisable()
        {
            Release();
        }

        /// <summary>Clears old runtime state on enabled Player Tools when Play starts.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Rebuild()
        {
            // Unity can keep the scene and static state loaded between Play sessions.
            foreach (PlayerTools tools in FindObjectsByType<PlayerTools>())
                if (tools.isActiveAndEnabled)
                    tools.Release();
        }

        /// <summary>Stops input, clears the tool runtimes, and restores the original visuals.</summary>
        private void Release()
        {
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
            // Restore the saved startup poses even if a switch stopped mid-animation.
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

        /// <summary>Updates input, advances active actions, and starts any requested slot switch.</summary>
        private void Update()
        {
            // A missing configuration requests setup after re-enable. Invalid setups already reported a warning.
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
            // Handle selection before use. A carried tool sharing the use action takes it first.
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

        /// <summary>Updates visible effects and fires pending shots after the camera moves.</summary>
        private void LateUpdate()
        {
            if (!ready || Time.deltaTime <= 0f)
                return;
            // Let effects and delayed hits finish even after their tool is parked.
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

        /// <summary>Restores the base arm pose before updating animation or clearing the tools.</summary>
        private void RestorePresentation()
        {
            // Remove aim before the arm's rotation follow and idle offsets.
            if (behaviors != null && active >= 0)
                behaviors[active]?.RestoreAim();
            arm?.Restore();
        }

        /// <summary>Checks the preset, binds tool targets, and applies the starting slot poses.</summary>
        private void Initialize()
        {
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
            // Check every visual and animation before applying any slot poses.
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
            // Save original poses for disable. Create effect pools after the bindings are valid.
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

        /// <summary>Whether the active additional tool has a rack that can rotate between held objects.</summary>
        public bool RotatingAdditionalArm => ready && additional != null && additional.Rotating;

        /// <summary>Clears remaining carry slots when the observer releases this player.</summary>
        public void ClearAdditionalWeapons() => additional?.Clear();

        /// <summary>Object currently receiving secondary fire and release input.</summary>
        public Transform SelectedAdditionalObject => ready ? additional?.ActiveRoot : null;

        /// <summary>Checks for a free position on the occupied secondary arm.</summary>
        /// <param name="tool">Tool identity on the candidate pickup.</param>
        /// <returns>True when another object using this identity fits.</returns>
        public bool CanAddAdditionalWeapon(PlayerTool tool) => ready && additional != null && additional.CanAdd(tool);

        /// <summary>Adds a held object to its matching additional arm.</summary>
        /// <param name="tool">Additional identity configured in this player's preset.</param>
        /// <param name="root">Object whose body will follow the arm.</param>
        /// <param name="weapon">Firing behavior supplied by the object itself.</param>
        /// <returns>True when a rack accepted the object.</returns>
        public bool EquipAdditionalWeapon(PlayerTool tool, Transform root, IPlayerAdditionalWeapon weapon)
        {
            return ready && isActiveAndEnabled && additional != null && additional.Equip(tool, root, weapon);
        }

        /// <summary>Releases the carried object from its additional arm slot.</summary>
        /// <param name="root">Object returning to its normal interactions.</param>
        public void ReleaseAdditionalWeapon(Transform root)
        {
            additional?.Release(root);
        }

        /// <summary>Updates the additional arm and its rack before a carried object follows it.</summary>
        /// <param name="root">Object following the additional arm.</param>
        /// <param name="delta">Scaled interval to advance the animation.</param>
        public void PresentAdditionalWeapon(Transform root, float delta)
        {
            if (ready && additional != null && (additional.Rotating || additional.ActiveRoot == root))
                additional.Present(delta);
        }

        /// <summary>Reads the world carry pose for an object on the additional arm.</summary>
        /// <param name="root">Object requesting its pose.</param>
        /// <param name="pose">Receives the additional arm's world pose.</param>
        /// <returns>True when the object is equipped on the arm.</returns>
        public bool TryGetAdditionalWeaponPose(Transform root, out Pose pose)
        {
            pose = default;
            return ready && additional != null && additional.TryPose(root, out pose);
        }

        /// <summary>Turns the carried object so its offset outlet points through the target.</summary>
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

        /// <summary>Saves the firing tool and action for a shot that can finish after the object is dropped.</summary>
        /// <param name="root">Carried object firing the shot.</param>
        /// <param name="origin">World launch position.</param>
        /// <returns>Shot context for the active object, or the default for any other object.</returns>
        public PlayerAdditionalShot CaptureAdditionalShot(Transform root, Vector3 origin)
        {
            return ready && additional != null && additional.ActiveRoot == root
                ? new PlayerAdditionalShot(this, additional.Tool, additional.ActionId, origin) : default;
        }

        /// <summary>Supplies the active carried tool with an aim ray for its own hit checks.</summary>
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

        /// <summary>Finds the aim point for the active carried tool.</summary>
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

        /// <summary>Queues a main tool selection, or parks all tools when passed null.</summary>
        /// <param name="tool">Configured identity or null for no tool.</param>
        /// <returns>True when this module accepted the selection.</returns>
        public bool Select(PlayerTool tool)
        {
            // A new selection waits until the current switch finishes.
            if (!ready || !isActiveAndEnabled || configuration.SingleTool || tool != null && configuration.IndexOf(tool) < 0)
                return false;
            requested = configuration.IndexOf(tool);
            return true;
        }

        /// <summary>Queues the next tool in the configured order.</summary>
        public void Cycle()
        {
            // Advance from the pending selection so rapid input can queue a later slot.
            if (ready && isActiveAndEnabled && !configuration.SingleTool && configuration.Tools.Length > 0)
                requested = (requested + 1) % configuration.Tools.Length;
        }

        /// <summary>Queues one use of the currently active tool.</summary>
        /// <returns>True when the tool is available and the request was queued.</returns>
        public bool Use()
        {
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

        /// <summary>Starts the outgoing clip and saves the tool this switch will select.</summary>
        private void BeginSwitch()
        {
            // Keep this target even if input queues a different slot while switching.
            destination = requested;
            phase = 1;
            elapsed = 0f;
            if (active >= 0)
            {
                behaviors[active].Park();
                exits[active].Begin();
            }
        }

        /// <summary>Advances the switch-out clip, slot move, and switch-in clip in order.</summary>
        /// <param name="delta">Scaled seconds available to this update.</param>
        private void Advance(float delta)
        {
            // Pass leftover time into the next phase so instant steps can complete in one frame.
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

        /// <summary>Moves all slot visuals to the same point in the switch.</summary>
        /// <param name="amount">Eased normalized slot progress.</param>
        private void SampleSlots(float amount)
        {
            for (int index = 0; index < targets.Length; index++)
                if (targets[index] != null)
                    transitions[index].Apply(targets[index], amount);
        }

        #endregion

        #endregion
    }
}

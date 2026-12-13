using System;
using System.Collections.Generic;
using UnityEngine;

namespace CatOnASkateboard.PlayerStudio
{
    /// <summary>Chooses individual parking poses or shared slots in a cycle.</summary>
    public enum PlayerToolLayout { Independent, Cyclic }

    /// <summary>Chooses whether tools move straight to a slot or follow a wheel path.</summary>
    public enum PlayerToolSlotMotion { Direct, AroundPivot }

    /// <summary>Links a tool asset to its optional moving model and parked pose.</summary>
    [Serializable]
    public sealed class PlayerToolEntry
    {
        #region Fields

        [Header("Tool")]
        [Tooltip("Tool asset used by player input and interaction requirements.")]
        public PlayerTool Tool;
        [Tooltip("Move this tool's model when switching slots.")]
        public bool MoveVisual;
        [Tooltip("Path to the model below Hierarchy Root. Leave empty to use that root if it is a player child.")]
        public string Path = string.Empty;
        [Tooltip("Parking pose used by this tool in Independent layout.")]
        public PlayerToolPose PassivePose = PlayerToolPose.Identity;

        #endregion
    }

    /// <summary>Sets the player's tools, arm, and visual switching layout.</summary>
    [CreateAssetMenu(fileName = "Player Tools", menuName = "Player Studio/Tools Preset")]
    public sealed class PlayerToolsPreset : ScriptableObject
    {
        #region Fields

        [Header("Hierarchy")]
        [Tooltip("Root for tool models and animation paths, relative to the player. Leave empty to use the player root.")]
        public string RootPath = string.Empty;
        [Tooltip("Optional tool arm and its idle and rotation follow settings.")]
        public PlayerToolArmSettings Arm = new PlayerToolArmSettings();

        [Header("Tools")]
        [Tooltip("Use one main tool with no switching or slot animations.")]
        public bool SingleTool;
        [Tooltip("Tools in cycling order. Each identity may appear only once.")]
        public PlayerToolEntry[] Tools = Array.Empty<PlayerToolEntry>();
        [Tooltip("Additional tools used while the player holds a matching object. Available in Single Tool mode too.")]
        public PlayerAdditionalTool[] AdditionalTools = Array.Empty<PlayerAdditionalTool>();

        [Tooltip("Tool selected at startup. Leave empty to start with all tools parked.")]
        public PlayerTool InitialTool;
        [Tooltip("Independent uses separate parked poses. Cyclic moves tools through shared slots.")]
        public PlayerToolLayout Layout;
        [Tooltip("Active pose in Independent layout, relative to each animated child's parent.")]
        public PlayerToolPose ActivePose = PlayerToolPose.Identity;
        [Tooltip("Cyclic poses in order. Slot 0 is active. Use one slot per tool and a common visual parent.")]
        public PlayerToolPose[] Slots = Array.Empty<PlayerToolPose>();
        [Tooltip("Move directly between slots or follow a circular path around the pivot.")]
        public PlayerToolSlotMotion SlotMotion;
        [Tooltip("Wheel center relative to the tools' common parent.")]
        public Vector3 Pivot;
        [Tooltip("Wheel rotation axis in the common parent's local space. Must be non-zero.")]
        public Vector3 Axis = Vector3.forward;
        [Tooltip("Use negative angles around the wheel axis. Turn off for positive angles.")]
        public bool Clockwise = true;
        [Tooltip("Rotation direction for direct slot moves and individual parked poses.")]
        public TransformRotationDirection SlotRotation = TransformRotationDirection.Shortest;
        [Tooltip("Seconds used to interpolate slot changes. Zero applies slots immediately.")]
        [Range(0f, 5f)]
        public float SwitchDuration = 0.3f;

        #endregion

        #region Methods

        #region Resolution

        /// <summary>Finds the main tool slot that references this tool asset.</summary>
        /// <param name="tool">Tool asset requested by input or gameplay.</param>
        /// <returns>Tool index, or -1 if it is not in this preset.</returns>
        public int IndexOf(PlayerTool tool)
        {
            if (tool != null && Tools != null)
                for (int index = 0; index < Tools.Length; index++)
                    if (Tools[index]?.Tool == tool)
                        return index;
            return -1;
        }

        /// <summary>Finds where this visual should move after the tool selection changes.</summary>
        /// <param name="index">Visual entry whose destination is needed.</param>
        /// <param name="active">Selected tool index, or minus one for all parked.</param>
        /// <returns>The local destination pose.</returns>
        public PlayerToolPose Destination(int index, int active)
        {
            // With no selection, use each tool's own parked pose even in Cyclic layout.
            if (active < 0 || Layout == PlayerToolLayout.Independent)
                return index == active ? ActivePose : Tools[index].PassivePose;
            return Slots[(index - active + Tools.Length) % Tools.Length];
        }

        #endregion

        #region Validation

        /// <summary>Checks tools, arm, and switch settings before the module is bound.</summary>
        /// <param name="warning">Explains the first missing or invalid tool, pose, or animation.</param>
        /// <returns>True when the configured tool list and its active options can run.</returns>
        public bool TryValidate(out string warning)
        {
            warning = "Assign unique tools, valid poses and a finite non-negative switch duration.";
            if (Tools == null)
                return false;
            if (SingleTool && Tools.Length != 1)
            {
                warning = "Single Tool mode requires exactly one tool entry.";
                return false;
            }
            if (Arm == null || !Arm.TryValidate(out warning))
                return false;
            HashSet<PlayerTool> identities = new HashSet<PlayerTool>();
            HashSet<string> paths = new HashSet<string>(StringComparer.Ordinal);
            bool moving = false;
            // Keep each tool identity and moving visual path unique.
            foreach (PlayerToolEntry entry in Tools)
            {
                warning = "Assign unique tools, valid names and distinct visual paths with valid passive poses.";
                if (entry == null || entry.Tool == null || !identities.Add(entry.Tool) || string.IsNullOrWhiteSpace(entry.Tool.DisplayName)
                    || !SingleTool && entry.MoveVisual && (entry.Path == null || !paths.Add(entry.Path) || !entry.PassivePose.IsValid()))
                    return false;
                if (!entry.Tool.TryValidate(!SingleTool, out warning))
                    return false;
                moving |= !SingleTool && entry.MoveVisual;
            }
            if (AdditionalTools != null)
                foreach (PlayerAdditionalTool entry in AdditionalTools)
                {
                    warning = "Assign a different tool identity to every main and additional entry.";
                    if (entry == null || !entry.TryValidate(out warning))
                        return false;
                    if (!identities.Add(entry.Tool))
                    {
                        warning = "Assign a different tool identity to every main and additional entry.";
                        return false;
                    }
                }
            if (!SingleTool && InitialTool != null && IndexOf(InitialTool) < 0)
            {
                warning = "The initial tool must belong to this Tools preset.";
                return false;
            }
            warning = "Choose a supported layout, a valid active pose and a finite non-negative switch duration.";
            if (moving && (!float.IsFinite(SwitchDuration) || SwitchDuration < 0f
                || !TransformRotation.IsValid(SlotRotation) || Layout is not (PlayerToolLayout.Independent or PlayerToolLayout.Cyclic)
                || Layout == PlayerToolLayout.Independent && !ActivePose.IsValid()))
                return false;
            if (moving && Layout == PlayerToolLayout.Cyclic)
            {
                // Every slot needs a pose. A circular path also needs space away from its axis.
                warning = "Cyclic layout requires one valid slot for every configured tool.";
                if (Slots == null || Slots.Length != Tools.Length || SlotMotion is not (PlayerToolSlotMotion.Direct or PlayerToolSlotMotion.AroundPivot))
                    return false;
                foreach (PlayerToolPose slot in Slots)
                    if (!slot.IsValid())
                        return false;
                if (SlotMotion == PlayerToolSlotMotion.AroundPivot)
                {
                    warning = "A wheel needs a finite pivot, a non-zero finite axis and slots away from that axis.";
                    if (!float.IsFinite(Pivot.sqrMagnitude) || !float.IsFinite(Axis.sqrMagnitude) || Axis.sqrMagnitude < 0.000001f)
                        return false;
                    foreach (PlayerToolPose slot in Slots)
                        if (Vector3.ProjectOnPlane(slot.Position - Pivot, Axis).sqrMagnitude < 0.000001f)
                            return false;
                }
            }
            warning = string.Empty;
            return true;
        }

        /// <summary>Reports setup problems when the preset changes in the Inspector.</summary>
        private void OnValidate()
        {
            if (!TryValidate(out string warning))
                Debug.LogWarning(warning, this);
        }

        #endregion

        #endregion
    }
}

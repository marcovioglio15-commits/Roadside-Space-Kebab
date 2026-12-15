using CatOnASkateboard.StudioColors.Editor;
using CatOnASkateboard.StudioIdentity.Editor;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.PlayerStudio.Editor
{
    /// <summary>Shows the firing, effect and aim controls used by the current weapon mode.</summary>
    internal sealed class PlayerToolWeaponControls
    {
        #region Fields

        private bool firingOpen = true;
        private bool muzzleOpen;
        private bool effectsOpen = true;
        private bool impactOpen;
        private bool impactAreaOpen;
        private bool impactForceOpen;
        private bool aimOpen;

        #endregion

        #region Methods

        #region Weapon

        /// <summary>Shows only controls used by the selected weapon mode and enabled effects.</summary>
        /// <param name="data">Tool preset or draft being edited.</param>
        /// <param name="tool">Tool edited by the dedicated window or Inspector.</param>
        /// <param name="hierarchy">Tools root to use for attachment pickers and preview.</param>
        internal void Draw(SerializedObject data, PlayerTool tool, GameObject hierarchy)
        {
            SerializedProperty weapon = data.FindProperty("Weapon");
            Transform root = hierarchy != null ? hierarchy.transform : null;
            bool projectile = weapon.FindPropertyRelative("Mode").intValue == (int)PlayerToolWeaponMode.Projectile;
            if (PlayerToolFields.Section(ref firingOpen, "Firing", "Choose how the weapon fires and what it can hit."))
                projectile = Firing(data, weapon);
            if (PlayerToolFields.Section(ref muzzleOpen, "Firing Point", "Choose where shots and their effect start."))
                Muzzle(data, weapon, tool, hierarchy, root);
            if (PlayerToolFields.Section(ref effectsOpen, "Effects", "Choose what appears at the arm, firing point and impact."))
            {
                using StudioFieldLayout.SectionScope indent = new StudioFieldLayout.SectionScope(1);
                Effect(weapon.FindPropertyRelative("MuzzleEffect"), root, true);
                Effect(weapon.FindPropertyRelative("ShotEffect"), root, false);
                if (PlayerToolFields.Section(ref impactOpen, "Impact", "Set what happens when a shot lands."))
                {
                    using StudioFieldLayout.SectionScope impactIndent = new StudioFieldLayout.SectionScope(1);
                    Impact(weapon, projectile);
                    if (PlayerToolFields.Section(ref impactAreaOpen, "Impact Area", "Let a hit reach nearby exposed targets."))
                    {
                        using StudioFieldLayout.SectionScope areaIndent = new StudioFieldLayout.SectionScope(1);
                        if (PlayerToolFields.Toggle(weapon.FindPropertyRelative("ImpactAreaEnabled")))
                            StudioFields.Draw(weapon, "ImpactAreaRadius");
                    }
                    if (PlayerToolFields.Section(ref impactForceOpen, "Simulated Impact Force", "Apply force or break objects at the hit point."))
                        ImpactForce(weapon.FindPropertyRelative("SimulatedImpactForce"));
                }
            }
            if (PlayerToolFields.Section(ref aimOpen, "Aim", "Set how the arm aims and avoids blocked shots."))
                Aim(weapon, root, projectile);
        }

        /// <summary>Shows the force, breakage and filters enabled for this impact.</summary>
        /// <param name="settings">Serialized simulated impact force settings.</param>
        private static void ImpactForce(SerializedProperty settings)
        {
            using StudioFieldLayout.SectionScope indent = new StudioFieldLayout.SectionScope(1);
            if (!PlayerToolFields.Toggle(settings.FindPropertyRelative("Enabled")))
                return;
            // Burst settings are shared by explosive response and slice shattering.
            bool explosive = PlayerToolFields.Toggle(settings.FindPropertyRelative("ExplosiveResponse"));
            bool shatter = PlayerToolFields.Toggle(settings.FindPropertyRelative("SliceShattering"));
            if (shatter)
                StudioFields.Draw(settings, "SliceDistanceMultiplier");
            if (!explosive)
                StudioFields.Draw(settings, "Impulse");
            if (explosive || shatter)
                StudioFields.Draw(settings, "BurstSpeed", "BurstLift", "BurstSpin");
            StudioFields.Draw(settings, "IgnoreCarriedObjects");
            // Show the multiplier only when force can affect degradation.
            if (PlayerToolFields.Toggle(settings.FindPropertyRelative("AffectImpactDegradation")))
                StudioFields.Draw(settings, "DegradationImpulseMultiplier");
            if (PlayerToolFields.Toggle(settings.FindPropertyRelative("FilterLayers")))
                StudioFields.Draw(settings, "Layers");
            StudioFields.Draw(settings, "Interactions", "FilterFlags");
            if (settings.FindPropertyRelative("FilterFlags").boolValue)
            {
                SerializedProperty flags = settings.FindPropertyRelative("Flags");
                ObjectFlagSelector.Draw(flags);
                if (flags.arraySize > 1)
                    StudioFields.Draw(settings, "FlagMatch");
            }
        }

        /// <summary>Shows general shot controls and the settings for projectile or cursor firing.</summary>
        /// <param name="data">Tool draft that owns the interaction toggle.</param>
        /// <param name="weapon">Serialized weapon settings.</param>
        /// <returns>True when the weapon launches projectiles.</returns>
        private static bool Firing(SerializedObject data, SerializedProperty weapon)
        {
            using StudioFieldLayout.SectionScope indent = new StudioFieldLayout.SectionScope(1);
            SerializedProperty mode = weapon.FindPropertyRelative("Mode");
            PlayerToolWeaponMode selected = (PlayerToolWeaponMode)StudioFieldGUI.EnumPopup(StudioFieldMenu.Value(mode,
                new GUIContent("Weapon Mode", mode.tooltip)), (PlayerToolWeaponMode)mode.intValue);
            if ((int)selected != mode.intValue)
                mode.intValue = (int)selected;
            StudioFields.Draw(weapon, "PlayShootSound");
            if (data.FindProperty("ReloadEnabled").boolValue)
                StudioFields.Draw(weapon, "PlayReloadSound");
            StudioFields.Draw(weapon, "ShotsPerUse");
            if (weapon.FindPropertyRelative("ShotsPerUse").intValue > 1)
                StudioFields.Draw(weapon, "ShotInterval");
            // Projectiles use a prefab and radius. Cursor shots can wait before applying their hit.
            bool projectile = selected == PlayerToolWeaponMode.Projectile;
            if (projectile)
            {
                StudioFields.Draw(data, "InteractOnBulletImpact");
                PlayerToolFields.Reference(weapon.FindPropertyRelative("Bullet"), typeof(GameObject));
                StudioFields.Draw(weapon, "Speed", "Radius");
            }
            else
            {
                StudioFields.Draw(weapon, "IgnoreInteractionRange", "DelayCursorImpact");
                bool delayed = weapon.FindPropertyRelative("DelayCursorImpact").boolValue;
                if (delayed)
                    StudioFields.Draw(weapon, "CursorTravelMultiplier");
                SerializedProperty speed = weapon.FindPropertyRelative("Speed");
                StudioFieldGUI.PropertyField(speed, new GUIContent(delayed ? "Travel and Impact Speed" : "Impact Speed", speed.tooltip));
            }
            StudioFields.Draw(weapon, "Distance", "Layers", "HitTriggers", "Capacity");
            return projectile;
        }

        /// <summary>Shows the muzzle parent and offsets, with a button to open the scene preview.</summary>
        /// <param name="data">Tool settings to apply to the current draft or asset before opening the preview.</param>
        /// <param name="weapon">Weapon settings.</param>
        /// <param name="tool">Tool to show in the preview.</param>
        /// <param name="hierarchy">Sample Tools root for the preview.</param>
        /// <param name="root">Transform used by the attachment picker.</param>
        private static void Muzzle(SerializedObject data, SerializedProperty weapon, PlayerTool tool, GameObject hierarchy, Transform root)
        {
            using StudioFieldLayout.SectionScope indent = new StudioFieldLayout.SectionScope(1);
            PlayerHierarchyMenu.DrawPath(weapon.FindPropertyRelative("MuzzlePath"), root,
                new GUIContent("Muzzle Parent", weapon.FindPropertyRelative("MuzzlePath").tooltip), true);
            PlayerToolFields.Vector(weapon.FindPropertyRelative("MuzzlePosition"), -5f, 5f);
            PlayerToolFields.Vector(weapon.FindPropertyRelative("MuzzleRotation"), -180f, 180f);
            using (new EditorGUI.DisabledScope(root == null || EditorApplication.isPlayingOrWillChangePlaymode))
                if (StudioButton.Draw(new GUIContent("Muzzle Preview", "Move and rotate the firing point on the preview model.")))
                {
                    data.ApplyModifiedProperties();
                    PlayerToolMuzzleWindow.Open(tool, hierarchy);
                    GUIUtility.ExitGUI();
                }
        }

        #endregion

        #region Effects

        /// <summary>Shows the effect settings after a prefab is assigned.</summary>
        /// <param name="effect">Independent muzzle or shot effect settings.</param>
        /// <param name="root">Hierarchy to browse for the effect attachment.</param>
        /// <param name="arm">True when the effect can attach to its own arm target.</param>
        private static void Effect(SerializedProperty effect, Transform root, bool arm)
        {
            effect.isExpanded = StudioArrayGUI.Foldout(effect, new GUIContent(effect.displayName, effect.tooltip));
            if (!effect.isExpanded)
                return;
            using StudioFieldLayout.SectionScope indent = new StudioFieldLayout.SectionScope(1);
            SerializedProperty prefab = effect.FindPropertyRelative("Prefab");
            PlayerToolFields.Reference(prefab, typeof(GameObject));
            if (prefab.objectReferenceValue == null)
                return;
            if (arm)
                PlayerHierarchyMenu.DrawPath(effect.FindPropertyRelative("Path"), root,
                    new GUIContent("Arm Attachment", effect.FindPropertyRelative("Path").tooltip), true);
            PlayerToolFields.Vector(effect.FindPropertyRelative("Position"), -5f, 5f);
            PlayerToolFields.Vector(effect.FindPropertyRelative("Rotation"), -180f, 180f);
            StudioFields.Draw(effect, "Scale", "Lifetime");
            Playback(effect.FindPropertyRelative("Playback"));
        }

        /// <summary>Shows how to place and play the impact effect for this weapon mode.</summary>
        /// <param name="weapon">Serialized weapon settings.</param>
        /// <param name="projectile">Whether to offer an impact when a projectile reaches its range limit.</param>
        private static void Impact(SerializedProperty weapon, bool projectile)
        {
            SerializedProperty prefab = weapon.FindPropertyRelative("Impact");
            PlayerToolFields.Reference(prefab, typeof(GameObject), new GUIContent("Prefab", prefab.tooltip));
            if (prefab.objectReferenceValue == null)
                return;
            // Cursor shots can show surface feedback before an interaction accepts the hit.
            if (!projectile)
                StudioFields.Draw(weapon, "ImpactOnCursorContact");
            StudioFields.Draw(weapon, "ImpactScale", "ImpactLifetime");
            Playback(weapon.FindPropertyRelative("ImpactPlayback"));
            StudioFields.Draw(weapon, "AutomaticImpactPlacement");
            bool automatic = weapon.FindPropertyRelative("AutomaticImpactPlacement").boolValue;
            if (automatic)
                StudioFields.Draw(weapon, "ImpactPlacementMode", "ImpactPenetration");
            if (!automatic || weapon.FindPropertyRelative("ImpactPlacementMode").enumValueIndex == (int)PlayerToolImpactPlacementMode.PreserveOrientation)
            {
                StudioFields.Draw(weapon, "ImpactOrientation");
                if (weapon.FindPropertyRelative("ImpactOrientation").enumValueIndex == (int)PlayerToolImpactOrientation.SurfaceNormal)
                    StudioFields.Draw(weapon, "ImpactSurfaceAligned");
                PlayerToolFields.Vector(weapon.FindPropertyRelative("ImpactRotation"), -180f, 180f);
            }
            if (!automatic)
                StudioFields.Draw(weapon, "ImpactOffset");
            if (projectile)
                StudioFields.Draw(weapon, "ImpactAtRange");
        }

        /// <summary>Shows a reference duration when particle playback follows the effect lifetime.</summary>
        /// <param name="playback">Timing settings for this effect.</param>
        private static void Playback(SerializedProperty playback)
        {
            if (PlayerToolFields.Toggle(playback.FindPropertyRelative("FitParticlePlayback")))
                StudioFields.Draw(playback, "ReferenceDuration");
        }

        #endregion

        #region Aiming

        /// <summary>Shows auto-aim and reposition settings, plus alignment for eligible projectiles.</summary>
        /// <param name="weapon">Serialized weapon settings.</param>
        /// <param name="root">Hierarchy to browse for the aim pivot.</param>
        /// <param name="projectile">Whether the weapon can use projectile alignment before firing.</param>
        private static void Aim(SerializedProperty weapon, Transform root, bool projectile)
        {
            using StudioFieldLayout.SectionScope indent = new StudioFieldLayout.SectionScope(1);
            if (!PlayerToolFields.Toggle(weapon.FindPropertyRelative("AutoAim")))
                return;
            PlayerHierarchyMenu.DrawPath(weapon.FindPropertyRelative("AimPath"), root,
                new GUIContent("Aim Pivot", weapon.FindPropertyRelative("AimPath").tooltip), root != null && root.GetComponent<PlayerHost>() == null);
            StudioFields.Draw(weapon, "AimDistance", "AimResponse", "RepositionAim");
            if (!weapon.FindPropertyRelative("RepositionAim").boolValue)
                return;
            StudioFields.Draw(weapon, "RepositionDistance", "RepositionRadius", "RepositionResponse");
            // Alignment uses the bounds of an automatically placed impact effect.
            if (!projectile || !weapon.FindPropertyRelative("AutomaticImpactPlacement").boolValue
                || weapon.FindPropertyRelative("Impact").objectReferenceValue == null)
                return;
            if (PlayerToolFields.Toggle(weapon.FindPropertyRelative("AlignBeforeShot")))
                StudioFields.Draw(weapon, "ShotAlignmentDuration", "ShotAlignmentSamples");
        }

        #endregion

        #endregion
    }
}

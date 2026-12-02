using CatOnASkateboard.StudioColors.Editor;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.PlayerStudio.Editor
{
    /// <summary>Edits conditional tool behavior and opens a muzzle layout against an existing sample hierarchy.</summary>
    [CustomEditor(typeof(PlayerTool))]
    internal sealed class PlayerToolEditor : UnityEditor.Editor
    {
        #region Fields

        [Header("Preview")]
        [Tooltip("Sample matching Tools Hierarchy Root. Used only to browse visual targets and preview the muzzle.")]
        [SerializeField]
        private GameObject hierarchySource;
        [Tooltip("Whether the player used to open this Inspector supports tool switching.")]
        [SerializeField]
        private bool switching = true;
        private bool additional;
        private readonly PlayerToolWeaponControls weaponControls = new PlayerToolWeaponControls();
        private bool setupOpen = true;
        private bool useOpen = true;
        private bool weaponOpen = true;
        private bool reloadOpen = true;
        private bool switchOpen;

        #endregion

        #region Methods

        #region Inspector

        /// <summary>Opens a visible tool editor even when the main Inspector is closed or locked.</summary>
        /// <param name="tool">Tool asset to edit.</param>
        /// <param name="root">Current Tools hierarchy root.</param>
        /// <param name="allowSwitching">Whether switch animation fields are relevant to this player.</param>
        /// <param name="carried">Whether the selected player uses this tool only while holding its object.</param>
        internal static void Open(PlayerTool tool, Transform root, bool allowSwitching, bool carried = false)
        {
            // Keep the workspace's selected player while editing its reusable tool asset.
            PlayerToolWindow.Open(tool, root, allowSwitching, carried);
        }

        /// <summary>Supplies hierarchy choices to the Inspector hosted by the dedicated tool window.</summary>
        /// <param name="root">Current Tools hierarchy root.</param>
        /// <param name="allowSwitching">Whether switch animations apply to the current player.</param>
        /// <param name="carried">Whether the tool uses the carried weapon settings.</param>
        internal void Bind(Transform root, bool allowSwitching, bool carried)
        {
            hierarchySource = root != null ? root.gameObject : null;
            switching = allowSwitching;
            additional = carried;
        }

        /// <summary>Shows weapon, reload and switch settings only when their corresponding modes are enabled.</summary>
        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            // Project Inspectors can open the same transactional editor without changing selection.
            if (EditorUtility.IsPersistent(target)
                && StudioButton.Draw(new GUIContent("Open Tool Editor", "Edit a detached tool proposal with independent Apply and Discard.")))
                Open((PlayerTool)target, hierarchySource != null ? hierarchySource.transform : null, switching);
            using EditorGUI.DisabledScope editing = new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode);
            // Sections share the draft while keeping unrelated controls out of the way.
            if (PlayerToolFields.Section(ref setupOpen, "Tool Setup", "Name the tool and choose the sample hierarchy."))
                Setup();
            if (PlayerToolFields.Section(ref useOpen, "Use", additional ? "Fire animation and impact interactions." : "Animation and cooldown for each accepted use."))
            {
                using StudioFieldLayout.SectionScope indent = new StudioFieldLayout.SectionScope(1);
                Animation("UseAnimation");
                if (additional)
                    StudioFields.Draw(serializedObject, "InteractOnBulletImpact");
                else
                    StudioFields.Draw(serializedObject, "UseInterval");
            }
            if (!additional)
                DrawMainTool();
            serializedObject.ApplyModifiedProperties();
            PlayerTool tool = (PlayerTool)target;
            bool valid = additional ? tool.TryValidateAdditional(out string warning) : tool.TryValidate(switching, out warning);
            if (!valid)
                EditorGUILayout.LabelField(warning, EditorStyles.wordWrappedMiniLabel);
        }

        /// <summary>Shows firing, reload and switch settings used by the main tool system.</summary>
        private void DrawMainTool()
        {
            SerializedProperty weapon = serializedObject.FindProperty("IsWeapon");
            if (PlayerToolFields.Section(ref weaponOpen, "Weapon", "Firing, effects and aiming settings."))
            {
                using StudioFieldLayout.SectionScope indent = new StudioFieldLayout.SectionScope(1);
                if (PlayerToolFields.Toggle(weapon))
                    weaponControls.Draw(serializedObject, (PlayerTool)target, hierarchySource);
            }
            if (PlayerToolFields.Section(ref reloadOpen, "Reload", "Magazine size, automatic reload and the animation sequence."))
                Reload();
            // Shared tool assets retain switch clips for players that use multiple tools.
            if (switching && PlayerToolFields.Section(ref switchOpen, "Switch Animations", "Optional animations when selecting and leaving this tool."))
            {
                using StudioFieldLayout.SectionScope indent = new StudioFieldLayout.SectionScope(1);
                Animation("SwitchIn");
                Animation("SwitchOut");
            }
        }

        /// <summary>Edits the tool name and the local hierarchy sample used by its child editors.</summary>
        private void Setup()
        {
            using StudioFieldLayout.SectionScope indent = new StudioFieldLayout.SectionScope(1);
            SerializedProperty name = serializedObject.FindProperty("DisplayName");
            string editedName = StudioFieldGUI.TextField(PlayerToolFields.Label(name), name.stringValue);
            if (editedName != name.stringValue)
                name.stringValue = editedName;
            hierarchySource = (GameObject)StudioFieldGUI.ObjectField(new GUIContent("Hierarchy Source",
                "Choose the same root used by Tools, so animation, muzzle and aim paths match."), hierarchySource, typeof(GameObject), true);
        }

        /// <summary>Draws the automatic reload option and ordered animation steps when reload is enabled.</summary>
        private void Reload()
        {
            using StudioFieldLayout.SectionScope indent = new StudioFieldLayout.SectionScope(1);
            bool enabled = PlayerToolFields.Toggle(serializedObject.FindProperty("ReloadEnabled"));
            // Keep an invalid saved magazine visible so it can be turned off.
            if (serializedObject.FindProperty("IsWeapon").boolValue
                && (enabled || serializedObject.FindProperty("LimitedMagazine").boolValue)
                && PlayerToolFields.Toggle(serializedObject.FindProperty("LimitedMagazine")))
                StudioFields.Draw(serializedObject, "MagazineSize");
            if (!enabled)
                return;
            // Automatic and manual reload share the same animation combo.
            StudioFields.Draw(serializedObject, "AutoReload");
            SerializedProperty steps = serializedObject.FindProperty("ReloadCombo");
            StudioArrayGUI.Add(steps, "Add Reload Step", () => (PlayerToolAnimationPreset)null);
            for (int index = 0; index < steps.arraySize; index++)
            {
                if (StudioArrayGUI.Header(steps, index, new GUIContent("Reload Step " + (index + 1), steps.tooltip)))
                    break;
                if (!steps.GetArrayElementAtIndex(index).isExpanded)
                    continue;
                using StudioFieldLayout.SectionScope stepIndent = new StudioFieldLayout.SectionScope(1);
                PlayerToolFields.Animation(steps.GetArrayElementAtIndex(index), hierarchySource != null ? hierarchySource.transform : null,
                    new GUIContent("Animation", steps.tooltip));
            }
        }

        /// <summary>Shares the tool's hierarchy context with each referenced animation editor.</summary>
        /// <param name="name">Serialized animation field.</param>
        private void Animation(string name)
        {
            // All action clips resolve tracks relative to the same Tools root.
            PlayerToolFields.Animation(serializedObject.FindProperty(name), hierarchySource != null ? hierarchySource.transform : null);
        }

        #endregion

        #endregion
    }
}

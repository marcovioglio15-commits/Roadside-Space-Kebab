using CatOnASkateboard.StudioColors.Editor;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.PlayerStudio.Editor
{
    /// <summary>Shows the settings for the type of tool being edited and opens its muzzle preview.</summary>
    [CustomEditor(typeof(PlayerTool))]
    internal sealed class PlayerToolEditor : UnityEditor.Editor
    {
        #region Fields

        [Header("Preview")]
        [Tooltip("Hierarchy used to browse animation targets and preview the muzzle.")]
        [SerializeField]
        private GameObject hierarchySource;
        [Tooltip("Shows switch animations for a player who can switch tools.")]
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

        /// <summary>Opens the tool's separate draft window with the current hierarchy.</summary>
        /// <param name="tool">Tool asset to edit.</param>
        /// <param name="root">Current Tools hierarchy root.</param>
        /// <param name="allowSwitching">Whether the player can switch tools.</param>
        /// <param name="carried">Whether the tool is used as an additional weapon.</param>
        internal static void Open(PlayerTool tool, Transform root, bool allowSwitching, bool carried = false)
        {
            PlayerToolWindow.Open(tool, root, allowSwitching, carried);
        }

        /// <summary>Sets the hierarchy and tool mode for the draft Inspector.</summary>
        /// <param name="root">Current Tools hierarchy root.</param>
        /// <param name="allowSwitching">Whether the player can switch tools.</param>
        /// <param name="carried">Whether to show additional weapon settings.</param>
        internal void Bind(Transform root, bool allowSwitching, bool carried)
        {
            hierarchySource = root != null ? root.gameObject : null;
            switching = allowSwitching;
            additional = carried;
        }

        /// <summary>Shows the controls and checks the settings for the current tool mode.</summary>
        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            // Show the draft-window button when editing the saved asset directly.
            if (EditorUtility.IsPersistent(target)
                && StudioButton.Draw(new GUIContent("Open Tool Editor", "Open a draft of this tool.")))
                Open((PlayerTool)target, hierarchySource != null ? hierarchySource.transform : null, switching);
            using EditorGUI.DisabledScope editing = new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode);
            // Additional weapons use the carried object's firing setup.
            if (PlayerToolFields.Section(ref setupOpen, "Tool Setup", "Set the display name and choose a hierarchy to browse."))
                Setup();
            if (PlayerToolFields.Section(ref useOpen, "Use", additional ? "Set the firing animation and impact interactions." : "Set the use animation and time between uses."))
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
            if (PlayerToolFields.Section(ref weaponOpen, "Weapon", "Enable the weapon and set how it aims and fires."))
            {
                using StudioFieldLayout.SectionScope indent = new StudioFieldLayout.SectionScope(1);
                if (PlayerToolFields.Toggle(weapon))
                    weaponControls.Draw(serializedObject, (PlayerTool)target, hierarchySource);
            }
            if (PlayerToolFields.Section(ref reloadOpen, "Reload", "Set magazine size and choose how the tool reloads."))
                Reload();
            // Show switch clips only for players with more than one tool mode enabled.
            if (switching && PlayerToolFields.Section(ref switchOpen, "Switch Animations", "Play a clip when equipping or putting away this tool."))
            {
                using StudioFieldLayout.SectionScope indent = new StudioFieldLayout.SectionScope(1);
                Animation("SwitchIn");
                Animation("SwitchOut");
            }
        }

        /// <summary>Edits the display name and the hierarchy used by the preview and pickers.</summary>
        private void Setup()
        {
            using StudioFieldLayout.SectionScope indent = new StudioFieldLayout.SectionScope(1);
            SerializedProperty name = serializedObject.FindProperty("DisplayName");
            string editedName = StudioFieldGUI.TextField(PlayerToolFields.Label(name), name.stringValue);
            if (editedName != name.stringValue)
                name.stringValue = editedName;
            hierarchySource = (GameObject)StudioFieldGUI.ObjectField(new GUIContent("Hierarchy Source",
                "Choose the Tools root so animation, muzzle and aim paths match the player."), hierarchySource, typeof(GameObject), true);
        }

        /// <summary>Shows magazine controls and the reload steps that run in order.</summary>
        private void Reload()
        {
            using StudioFieldLayout.SectionScope indent = new StudioFieldLayout.SectionScope(1);
            bool enabled = PlayerToolFields.Toggle(serializedObject.FindProperty("ReloadEnabled"));
            // Keep Limited Magazine visible when it was saved on a weapon with reload disabled.
            if (serializedObject.FindProperty("IsWeapon").boolValue
                && (enabled || serializedObject.FindProperty("LimitedMagazine").boolValue)
                && PlayerToolFields.Toggle(serializedObject.FindProperty("LimitedMagazine")))
                StudioFields.Draw(serializedObject, "MagazineSize");
            if (!enabled)
                return;
            // Both reload methods use this list of animation steps.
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

        /// <summary>Shows an animation field and passes the Tools root to its editor.</summary>
        /// <param name="name">Serialized name of the animation reference.</param>
        private void Animation(string name)
        {
            PlayerToolFields.Animation(serializedObject.FindProperty(name), hierarchySource != null ? hierarchySource.transform : null);
        }

        #endregion

        #endregion
    }
}

using CatOnASkateboard.StudioColors.Editor;
using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Maps a master preset to a prefab and shows what the import would change.</summary>
    internal sealed class ObjectMasterImportWindow : EditorWindow
    {
        #region Fields

        [Header("Import")]
        [Tooltip("Configuration to import.")]
        [SerializeField]
        private ObjectMasterPreset master;
        [Tooltip("Object receiving this configuration.")]
        [SerializeField]
        private GameObject destination;
        [Tooltip("Remove other interactions from objects with at least one selected import.")]
        [SerializeField]
        private bool replace;
        [Tooltip("Also import flags and shared item settings.")]
        [SerializeField]
        private bool includeShared = true;
        [Tooltip("Interactions selected for import.")]
        [SerializeField]
        private ObjectImportChoices.Interaction[] choices = Array.Empty<ObjectImportChoices.Interaction>();
        [Tooltip("Destination object for each path in the master.")]
        [SerializeField]
        private List<ObjectImportChoices.Node> nodes = new List<ObjectImportChoices.Node>();
        [Tooltip("Objects or assets chosen for unresolved links.")]
        [SerializeField]
        private List<ObjectImportChoices.Link> links = new List<ObjectImportChoices.Link>();
        [Tooltip("Scroll position in the import preview.")]
        [SerializeField]
        private Vector2 scroll;

        #endregion

        #region State

        private ObjectMasterImportPlan plan;
        private string warning = string.Empty;
        private bool ready;
        private bool needsCheck = true;

        #endregion

        #region Methods

        #region Lifetime

        /// <summary>Opens an import preview for the master and the selected object in Prefab Mode.</summary>
        /// <param name="preset">Master preset to import.</param>
        /// <param name="target">Object that receives the configuration.</param>
        internal static void Open(ObjectMasterPreset preset, GameObject target)
        {
            ObjectMasterImportWindow window = CreateInstance<ObjectMasterImportWindow>();
            window.master = preset;
            window.destination = target;
            window.titleContent = new GUIContent("Import object configuration");
            window.minSize = new Vector2(470f, 380f);
            window.Initialize();
            window.Show();
        }

        /// <summary>Schedules a preview check when the window opens or reloads.</summary>
        private void OnEnable()
        {
            needsCheck = true;
            saveChangesMessage = "Apply or discard the unsaved import choices.";
            EditorApplication.delayCall += Check;
        }

        /// <summary>Cancels a pending check and destroys the preview copy.</summary>
        private void OnDisable()
        {
            EditorApplication.delayCall -= Check;
            plan?.Dispose();
            plan = null;
        }

        /// <summary>Matches the master paths and suggests update targets where the match is clear.</summary>
        private void Initialize()
        {
            if (master == null || destination == null)
                return;
            choices = new ObjectImportChoices.Interaction[master.Interactions.Length];
            nodes.Clear();
            links.Clear();
            foreach (ObjectMasterPreset.SharedEntry shared in master.Shared)
                AddNode(shared.Path);
            for (int index = 0; index < choices.Length; index++)
            {
                ObjectMasterPreset.InteractionEntry entry = master.Interactions[index];
                AddNode(entry.Path);
                Type type = entry.Preset?.Configuration != null ? Type.GetType(entry.Preset.Configuration.TypeName, false) : null;
                Transform node = ObjectPresetHierarchy.Find(destination.transform, entry.Path);
                Component[] existing = node != null && type != null ? node.GetComponents(type) : Array.Empty<Component>();
                ObjectInteraction selected = null;
                // Use the source ID for an exact match. A single component can match by type and index.
                foreach (Component component in existing)
                    if (entry.SourceId != 0 && ObjectWorkspaceTarget.FileId(component) == entry.SourceId)
                        selected = component as ObjectInteraction;
                if (selected == null && existing.Length == 1 && entry.Index == 0)
                    selected = existing[0] as ObjectInteraction;
                choices[index] = new ObjectImportChoices.Interaction { Target = selected, Add = existing.Length == 0 };
            }
            needsCheck = true;
            EditorApplication.delayCall -= Check;
            EditorApplication.delayCall += Check;
        }

        /// <summary>Adds one object picker for each distinct path in the master.</summary>
        /// <param name="path">Source slot path.</param>
        private void AddNode(string path)
        {
            if (!nodes.Exists(node => node.Path == path))
                nodes.Add(new ObjectImportChoices.Node { Path = path, Target = ObjectPresetHierarchy.Find(destination.transform, path) });
        }

        #endregion

        #region Drawing

        /// <summary>Draws object mappings, interaction choices, unresolved links and the preview result.</summary>
        private void OnGUI()
        {
            if (master == null || destination == null)
            {
                EditorGUILayout.LabelField("Choose a master preset and open the destination prefab.");
                return;
            }
            if (choices.Length != master.Interactions.Length)
            {
                EditorGUILayout.LabelField("The master changed. Reopen the import to refresh its interaction list.", EditorStyles.wordWrappedMiniLabel);
                return;
            }
            EditorGUILayout.LabelField(master.name + " → " + destination.name, EditorStyles.boldLabel);
            EditorGUI.BeginChangeCheck();
            replace = StudioFieldGUI.Toggle(new GUIContent("Replace configuration", "Remove other interactions from objects with a checked import row."), replace);
            if (master.Shared.Length > 0)
                includeShared = StudioFieldGUI.Toggle(new GUIContent("Include shared settings", "Copy flags and shared item settings."), includeShared);
            scroll = EditorGUILayout.BeginScrollView(scroll);
            EditorGUILayout.LabelField("Object slots", EditorStyles.boldLabel);
            foreach (ObjectImportChoices.Node node in nodes)
                node.Target = (Transform)StudioFieldGUI.ObjectField(new GUIContent(string.IsNullOrEmpty(node.Path) ? "Object root" : node.Path, "Choose the object to use for this slot."), node.Target, typeof(Transform), true);
            EditorGUILayout.Space(6f);
            EditorGUILayout.LabelField("Interactions", EditorStyles.boldLabel);
            for (int index = 0; index < choices.Length; index++)
            {
                ObjectImportChoices.Interaction choice = choices[index];
                ObjectMasterPreset.InteractionEntry entry = master.Interactions[index];
                using EditorGUILayout.VerticalScope row = new EditorGUILayout.VerticalScope(EditorStyles.helpBox);
                choice.Include = EditorGUILayout.ToggleLeft(new GUIContent(entry.Name, "Import this interaction."), choice.Include);
                using (new EditorGUI.DisabledScope(!choice.Include))
                {
                    choice.Add = StudioFieldGUI.Toggle(new GUIContent("Add new", "Add another component. Turn off to choose an existing component."), choice.Add);
                    if (!choice.Add)
                        choice.Target = (ObjectInteraction)StudioFieldGUI.ObjectField(new GUIContent("Update", "Choose the existing interaction to update."), choice.Target, typeof(ObjectInteraction), true);
                    EditorGUILayout.LabelField(choice.Add ? "Add " + entry.Name : "Update " + entry.Name, EditorStyles.miniLabel);
                    DrawGroups(choice, entry.Preset);
                    using (new EditorGUI.DisabledScope(!ready || plan?.PreviewInteraction(entry.SourceId) == null))
                        if (GUILayout.Button(new GUIContent("Compare values", "See the values before and after this import.")))
                            ObjectGroupCompareWindow.Open(choice.Add ? null : choice.Target, plan.PreviewInteraction(entry.SourceId));
                }
            }
            if (replace)
            {
                EditorGUILayout.LabelField("Replace removes other interactions from objects with a checked import row.", EditorStyles.wordWrappedMiniLabel);
                if (plan != null)
                    foreach (string removed in plan.RemovedNames)
                        EditorGUILayout.LabelField("Remove " + removed, EditorStyles.miniLabel);
            }
            if (plan != null && plan.Missing.Count > 0)
            {
                EditorGUILayout.Space(6f);
                EditorGUILayout.LabelField("Object links", EditorStyles.boldLabel);
                foreach (ObjectPresetLink slot in plan.Missing)
                {
                    ObjectImportChoices.Link replacement = links.Find(link => link.Key == slot.Key);
                    if (replacement == null)
                    {
                        replacement = new ObjectImportChoices.Link { Key = slot.Key };
                        links.Add(replacement);
                    }
                    Type type = Type.GetType(slot.TypeName, false) ?? typeof(UnityEngine.Object);
                    replacement.Target = StudioFieldGUI.ObjectField(new GUIContent(string.IsNullOrEmpty(slot.Path) ? slot.Label.Length > 0 ? slot.Label : "Object root" : slot.Path,
                        "Choose the replacement for this link."), replacement.Target, type, true);
                }
            }
            EditorGUILayout.EndScrollView();
            if (EditorGUI.EndChangeCheck())
            {
                hasUnsavedChanges = true;
                ready = false;
                needsCheck = true;
                EditorApplication.delayCall -= Check;
                EditorApplication.delayCall += Check;
            }
            if (!string.IsNullOrEmpty(warning))
                EditorGUILayout.LabelField(warning, EditorStyles.wordWrappedMiniLabel);
            using EditorGUILayout.HorizontalScope actions = new EditorGUILayout.HorizontalScope();
            if (GUILayout.Button(new GUIContent("Check configuration", "Build and validate a temporary copy of the object.")))
            {
                needsCheck = true;
                Check();
            }
            using (new EditorGUI.DisabledScope(!ready || EditorApplication.isPlayingOrWillChangePlaymode))
                if (GUILayout.Button(new GUIContent("Import configuration", "Save the checked settings to this prefab.")) && ApplyImport())
                    Close();
        }

        /// <summary>Checks for pending drafts, applies the import and refreshes the workspace.</summary>
        /// <returns>True when the destination was written.</returns>
        private bool ApplyImport()
        {
            Check();
            if (!ready || EditorApplication.isPlayingOrWillChangePlaymode)
                return false;
            ObjectWorkspace state = ObjectWorkspace.instance;
            ObjectWorkspaceTarget target = new ObjectWorkspaceTarget();
            target.Capture(destination, 0);
            if (ObjectPendingChanges.HasForPrefab(state, target.PrefabGuid))
            {
                warning = "Apply or discard this object's drafts before importing a master.";
                return false;
            }
            if (!plan.Apply(out warning))
                return false;
            RememberSources(state);
            if (state.Target.PrefabGuid == target.PrefabGuid)
                ObjectWorkspaceSession.Discard(state, includeScene: false);
            state.Persist();
            ObjectsLogicStudioWindow.RefreshOpen();
            base.SaveChanges();
            return true;
        }

        /// <summary>Applies the import when the user chooses Save on close.</summary>
        public override void SaveChanges()
        {
            if (!ApplyImport())
                throw new InvalidOperationException(warning);
        }

        #endregion

        #region Validation

        /// <summary>Links imported groups to their presets and clears old drafts for this prefab.</summary>
        /// <param name="state">Workspace that stores the imported preset links.</param>
        private void RememberSources(ObjectWorkspace state)
        {
            state.BrowseTarget.Capture(destination, 0);
            state.Master = master;
            state.SavedDrafts.RemoveAll(draft => draft.Target.PrefabGuid == state.BrowseTarget.PrefabGuid);
            for (int index = 0; index < choices.Length; index++)
            {
                if (!choices[index].Include || plan.PreviewInteraction(master.Interactions[index].SourceId) is not ObjectInteraction feature)
                    continue;
                ObjectWorkspaceTarget route = new ObjectWorkspaceTarget();
                route.Capture(feature.gameObject, 0);
                string key = route.PrefabGuid + ":" + route.ObjectPath + ":" + ObjectWorkspaceTarget.FileId(feature) + "|";
                foreach (ObjectGroupPreset group in master.Interactions[index].Preset.Groups)
                {
                    if (group == null || choices[index].ChooseGroups && !choices[index].Groups.Contains(group.Group.Key))
                        continue;
                    string assignment = key + group.Group.Key;
                    state.GroupPresets.RemoveAll(source => source.Key == assignment);
                    state.GroupPresets.Add(new ObjectGroupAssignment { Key = assignment, Preset = group, Baseline = ObjectGroupPresetStore.AssetStamp(group) });
                }
            }
        }

        /// <summary>Lets the user choose which groups to copy for an interaction.</summary>
        /// <param name="choice">Interaction import options.</param>
        /// <param name="preset">Main preset supplying its smaller groups.</param>
        private static void DrawGroups(ObjectImportChoices.Interaction choice, ObjectInteractionPreset preset)
        {
            bool previous = choice.ChooseGroups;
            choice.ChooseGroups = StudioFieldGUI.Toggle(new GUIContent("Choose groups", "Import only the groups you select below."), choice.ChooseGroups);
            if (!choice.ChooseGroups || preset == null)
                return;
            List<string> selected = choice.Groups;
            if (!previous)
                foreach (ObjectGroupPreset group in preset.Groups)
                    if (group != null && !selected.Contains(group.Group.Key))
                        selected.Add(group.Group.Key);
            using StudioIndentScope indent = new StudioIndentScope();
            foreach (ObjectGroupPreset group in preset.Groups)
            {
                if (group == null)
                    continue;
                bool include = EditorGUILayout.ToggleLeft(new GUIContent(group.Group.Title, "Copy this settings group."), selected.Contains(group.Group.Key));
                if (include && !selected.Contains(group.Group.Key))
                    selected.Add(group.Group.Key);
                else if (!include)
                    selected.Remove(group.Group.Key);
            }
        }

        /// <summary>Rebuilds the preview after an import choice changes or the user requests a check.</summary>
        private void Check()
        {
            if (!needsCheck || master == null || destination == null)
                return;
            needsCheck = false;
            plan?.Dispose();
            plan = new ObjectMasterImportPlan(master, destination, choices, nodes, links, replace, includeShared);
            ready = plan.Validate(out warning);
            if (ready)
                warning = "Ready to import.";
            Repaint();
        }

        #endregion

        #endregion
    }
}

using UnityEditor;
using UnityEngine;
using UnityEditorInternal;
using System.IO;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Keeps Objects Logic Studio drafts and selections after the tool window closes.</summary>
    internal sealed class ObjectWorkspace : ScriptableObject
    {
        #region State

        internal const HideFlags DraftFlags = HideFlags.HideInHierarchy | HideFlags.DontSave;
        private static ObjectWorkspace current;

        #endregion

        #region Fields

        [Header("Storage")]
        [Tooltip("Identifies the main workspace when the editor reloads scripts.")]
        [SerializeField]
        [HideInInspector]
        private bool workspaceOwner;

        [Header("Selection")]
        [Tooltip("Prefab currently selected in the tool.")]
        public GameObject Prefab;
        [Tooltip("Prefab object that owns the active card.")]
        public ObjectWorkspaceTarget Target = new ObjectWorkspaceTarget();
        [Tooltip("Object whose cards are shown in the list. Picking a child card keeps this scope.")]
        public ObjectWorkspaceTarget BrowseTarget = new ObjectWorkspaceTarget();

        [Header("Draft")]
        [Tooltip("Pending Hover detection and style. Apply saves the object. Update saves the preset.")]
        public HoverConfiguration Draft = new HoverConfiguration();
        [Tooltip("Hover settings saved when the card opened.")]
        public HoverConfiguration Baseline = new HoverConfiguration();
        [Tooltip("Pending name, enabled state, anchor and other local Hover settings.")]
        public HoverBindingDraft Binding = new HoverBindingDraft();
        [Tooltip("Local Hover settings saved when the card opened.")]
        public HoverBindingDraft OriginalBinding = new HoverBindingDraft();
        [Tooltip("Hierarchy recorded before editing the Hover anchor.")]
        public string Hierarchy = string.Empty;
        [Tooltip("Whether the Hover draft belongs to an existing component.")]
        public bool HasBinding;
        [Tooltip("Single card draft and its saved settings.")]
        public SingleInteractionSession Single = new SingleInteractionSession();
        [Tooltip("Extended card draft and its saved settings.")]
        public ExtendedInteractionSession Extended = new ExtendedInteractionSession();

        [Header("Workspace")]
        [Tooltip("Tool view, filters and navigation history.")]
        public ObjectStudioNavigation Navigation = new ObjectStudioNavigation();
        [Tooltip("Pending drafts kept after switching cards.")]
        public System.Collections.Generic.List<ObjectWorkspaceDraft> SavedDrafts = new System.Collections.Generic.List<ObjectWorkspaceDraft>();
        [Tooltip("Saved ID for the prefab and card of the active draft.")]
        public string DraftKey = string.Empty;
        [Tooltip("Interactions to add or remove when Apply is clicked.")]
        public System.Collections.Generic.List<ObjectStructureChange> Structure = new System.Collections.Generic.List<ObjectStructureChange>();
        [Tooltip("Presets last imported into individual settings groups.")]
        public System.Collections.Generic.List<ObjectGroupAssignment> GroupPresets = new System.Collections.Generic.List<ObjectGroupAssignment>();
        [Tooltip("Master presets selected for individual objects.")]
        public System.Collections.Generic.List<ObjectMasterAssignment> Masters = new System.Collections.Generic.List<ObjectMasterAssignment>();
        [Tooltip("Interaction category currently displayed in the workspace.")]
        public ObjectInteractionCategory Category;
        [Tooltip("Foldouts kept closed when the tool reopens.")]
        public ObjectStudioSections Sections = new ObjectStudioSections();
        [Tooltip("Form scroll position restored on reopening.")]
        public Vector2 Scroll;
        [Tooltip("Pending observer, camera, player and HUD settings for Scene Setup.")]
        public ObjectObserverSession Observer = new ObjectObserverSession();
        [Tooltip("Last floating window position and size.")]
        public Rect Position;

        #endregion

        #region Properties

        /// <summary>Finds or loads the main workspace, which owns the saved drafts.</summary>
        internal static ObjectWorkspace instance
        {
            get
            {
                if (current != null)
                    return current;
                // Only the main workspace carries the ownership flag.
                foreach (ObjectWorkspace document in Resources.FindObjectsOfTypeAll<ObjectWorkspace>())
                    if (document.workspaceOwner)
                    {
                        current = document;
                        break;
                    }
                if (current == null && File.Exists(StoragePath))
                    foreach (UnityEngine.Object saved in InternalEditorUtility.LoadSerializedFileAndForget(StoragePath))
                        if (saved is ObjectWorkspace workspace)
                            current = workspace;
                if (current == null)
                    current = CreateInstance<ObjectWorkspace>();
                current.workspaceOwner = true;
                return current;
            }
        }

        /// <summary>File in UserSettings that stores the local workspace.</summary>
        private static string StoragePath => Path.GetFullPath(Path.Combine(Application.dataPath, "../UserSettings/ObjectsLogicStudio.asset"));

        /// <summary>Master preset last selected for the object being browsed.</summary>
        internal ObjectMasterPreset Master
        {
            get => Masters.Find(entry => entry.Key == MasterKey)?.Preset;
            set
            {
                if (Master == value)
                    return;
                Masters.RemoveAll(entry => entry.Key == MasterKey);
                if (value != null)
                    Masters.Add(new ObjectMasterAssignment { Key = MasterKey, Preset = value });
            }
        }

        /// <summary>Prefab and object key used to remember the master selection.</summary>
        private string MasterKey => BrowseTarget.PrefabGuid + ":" + BrowseTarget.ObjectFileId + ":" + BrowseTarget.ObjectPath;

        /// <summary>True when reusable Hover settings differ from the saved copy.</summary>
        internal bool PresetChanged => JsonUtility.ToJson(Draft) != JsonUtility.ToJson(Baseline);
        /// <summary>True when the Hover settings or object binding have pending changes.</summary>
        internal bool InteractionChanged => PresetChanged || HasBinding && JsonUtility.ToJson(Binding) != JsonUtility.ToJson(OriginalBinding);
        /// <summary>True when one of the active prefab card drafts has changed.</summary>
        internal bool PrefabChanged => InteractionChanged || Single.HasChanges || Extended.HasChanges;
        /// <summary>True when the active card or Scene Setup has changed.</summary>
        internal bool HasChanges => PrefabChanged || Observer.HasChanges;

        #endregion

        #region Methods

        #region Lifetime

        /// <summary>Hides the workspace object and keeps its fields editable.</summary>
        private void OnEnable()
        {
            // Unity's NotEditable flag would disable asset and flag pickers.
            hideFlags = DraftFlags;
        }

        #endregion

        #region Persistence

        /// <summary>Saves the main workspace and its pending changes in UserSettings.</summary>
        internal void Persist()
        {
            if (this != current)
                return;
            // Unity serialization keeps asset links in the drafts and saved copies.
            if (!EditorApplication.isPlaying)
            {
                Target.RefreshIdentity();
                Directory.CreateDirectory(Path.GetDirectoryName(StoragePath));
                InternalEditorUtility.SaveToSerializedFileAndForget(new UnityEngine.Object[] { this }, StoragePath, true);
            }
        }

        /// <summary>Copies settings for editing or comparison within this editor session.</summary>
        /// <typeparam name="T">Serializable settings type.</typeparam>
        /// <param name="value">Settings to copy.</param>
        /// <returns>Copy with its original asset references.</returns>
        internal static T Copy<T>(T value)
        {
            // JSON copies here use references valid in the current editor process.
            return JsonUtility.FromJson<T>(JsonUtility.ToJson(value));
        }

        #endregion

        #endregion
    }
}

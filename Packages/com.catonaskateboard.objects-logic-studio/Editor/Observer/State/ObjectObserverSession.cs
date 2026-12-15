using StudioGUI = CatOnASkateboard.StudioColors.Editor.StudioFieldGUI;
using CatOnASkateboard.StudioColors.Editor;
using CatOnASkateboard.StudioIdentity.Editor;
using CatOnASkateboard.StudioIdentity;
using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Keeps the saved observer setup and the draft edited in Objects Logic Studio.</summary>
    [Serializable]
    internal sealed class ObjectObserverSession
    {
        #region Fields

        [Header("Scene Observer")]
        [Tooltip("ID of the selected scene or prefab observer.")]
        public string ObserverId = string.Empty;
        [Tooltip("ID of the camera in the draft.")]
        public string CameraId = string.Empty;
        [Tooltip("ID of the player root in the draft.")]
        public string PlayerId = string.Empty;
        [Tooltip("Flag Apply uses to connect the observer to the selected player.")]
        public ObjectFlag PlayerFlag;
        [Tooltip("Camera ID saved before editing. Used by Discard and Apply checks.")]
        public string OriginalCamera = string.Empty;
        [Tooltip("Player ID saved before editing. Used to restore the previous selection.")]
        public string OriginalPlayer = string.Empty;
        [Tooltip("Observer's player flag before editing.")]
        public ObjectFlag OriginalFlag;
        [Tooltip("Player's flag list when selected. Apply checks if it changed elsewhere.")]
        public string ExistingPlayerFlags = string.Empty;

        #endregion

        #region State

        [NonSerialized]
        private HoverObserver observer;
        [NonSerialized]
        private Camera camera;
        [NonSerialized]
        private GameObject player;
        [NonSerialized]
        private GameObject cameraPrefab;
        [NonSerialized]
        private Camera[] cameraChoices = Array.Empty<Camera>();
        [NonSerialized]
        private GUIContent[] cameraNames = Array.Empty<GUIContent>();

        #endregion

        #region Properties

        /// <summary>Whether the camera, player, or flag differs from the saved setup.</summary>
        internal bool HasChanges => CameraId != OriginalCamera || PlayerId != OriginalPlayer || PlayerFlag != OriginalFlag;

        #endregion

        #region Methods

        #region Recovery

        /// <summary>Restores selected objects and looks for an existing observer when there is no draft to keep.</summary>
        internal void Refresh()
        {
            cameraPrefab = null;
            // Use saved IDs first and live references for unsaved scene objects.
            observer = ObserverId.Length > 0 ? Recover(ObserverId, observer) : null;
            camera = CameraId.Length > 0 ? Recover(CameraId, camera) : null;
            player = PlayerId.Length > 0 ? Recover(PlayerId, player) : null;
            if (HasChanges)
                return;
            if (observer == null && ObserverId.Length > 0)
                return;
            if (observer == null)
            {
                // Choose an observer automatically only when one candidate is loaded.
                HoverObserver found = null;
                foreach (HoverObserver candidate in UnityEngine.Object.FindObjectsByType<HoverObserver>(FindObjectsInactive.Include))
                    if (!EditorUtility.IsPersistent(candidate) && !EditorSceneManager.IsPreviewScene(candidate.gameObject.scene))
                    {
                        if (found != null)
                            return;
                        found = candidate;
                    }
                observer = found;
            }
            if (observer != null)
                ReadApplied();
        }

        /// <summary>Loads the observer's camera and flagged player into the workspace.</summary>
        private void ReadApplied()
        {
            ObserverId = Capture(observer);
            camera = observer.ConfiguredView;
            PlayerFlag = observer.PlayerFlag;
            player = null;
            ObjectIdentity identity = camera != null ? ObjectIdentity.FindInParents(camera.transform, PlayerFlag) : null;
            if (identity == null && !EditorUtility.IsPersistent(observer))
                identity = ObjectIdentityAuthoring.FindUnique(PlayerFlag);
            // Save the applied values so Discard can return to them.
            player = identity != null ? identity.gameObject : null;
            CameraId = OriginalCamera = Capture(camera);
            PlayerId = OriginalPlayer = Capture(player);
            OriginalFlag = PlayerFlag;
            ExistingPlayerFlags = ObjectIdentityAuthoring.Capture(player);
        }

        /// <summary>Looks up a saved ID and falls back to the cached object if it is still alive.</summary>
        /// <typeparam name="T">Type of object to recover.</typeparam>
        /// <param name="identity">Saved scene or asset identity.</param>
        /// <param name="cached">Reference available for an unsaved object.</param>
        /// <returns>The loaded or cached object, or null if both are gone.</returns>
        private static T Recover<T>(string identity, T cached) where T : UnityEngine.Object
        {
            // Use Unity's null check so destroyed objects count as missing.
            T resolved = Resolve<T>(identity);
            return resolved != null ? resolved : cached != null ? cached : null;
        }

        /// <summary>Finds the loaded object with the saved global ID.</summary>
        /// <typeparam name="T">Type of object to find.</typeparam>
        /// <param name="identity">Global ID saved by the workspace.</param>
        /// <returns>The matching object, or null when unavailable.</returns>
        private static T Resolve<T>(string identity) where T : UnityEngine.Object
        {
            return GlobalObjectId.TryParse(identity, out GlobalObjectId parsed)
                ? GlobalObjectId.GlobalObjectIdentifierToObjectSlow(parsed) as T : null;
        }

        /// <summary>Saves a selected object by ID so the workspace can reopen it.</summary>
        /// <param name="value">Selected scene or prefab object.</param>
        /// <returns>Its global ID, or an empty string if nothing is selected.</returns>
        private static string Capture(UnityEngine.Object value)
        {
            return value != null ? GlobalObjectId.GetGlobalObjectIdSlow(value).ToString() : string.Empty;
        }

        #endregion

        #region Controls

        /// <summary>Edits the observer draft and shows HUD setup for the saved connection.</summary>
        /// <param name="owner">Workspace that saves the draft and records Undo.</param>
        internal void Draw(ObjectWorkspace owner)
        {
            DrawPrefab(owner);
            // Keep the draft attached to its observer until Apply or Discard.
            using (new EditorGUI.DisabledScope(HasChanges))
            {
                HoverObserver selected = (HoverObserver)StudioGUI.ObjectField(new GUIContent("Observer", "Hover Observer to edit in the scene or prefab."), observer, typeof(HoverObserver), true);
                if (selected != observer && (selected == null || EditorUtility.IsPersistent(selected) || !EditorSceneManager.IsPreviewScene(selected.gameObject.scene)))
                {
                    observer = selected;
                    ObserverId = Capture(observer);
                    if (observer != null)
                        ReadApplied();
                }
            }
            EditorGUI.BeginChangeCheck();
            Camera view = (Camera)StudioGUI.ObjectField(new GUIContent("Camera", "Gameplay camera from the same scene or prefab as the player."), camera, typeof(Camera), true);
            GameObject root = (GameObject)StudioGUI.ObjectField(new GUIContent("Player Root", "Player object that receives the selected flag on Apply."), player, typeof(GameObject), true);
            if (EditorGUI.EndChangeCheck())
            {
                Undo.RecordObject(owner, "Edit hover observer setup");
                camera = view;
                if (player != root)
                    ExistingPlayerFlags = ObjectIdentityAuthoring.Capture(root);
                player = root;
                CameraId = Capture(camera);
                PlayerId = Capture(player);
                owner.Persist();
            }
            using (SerializedObject data = new SerializedObject(owner))
                ObjectFlagSelector.Draw(data.FindProperty("Observer.PlayerFlag"));
            DrawHud(owner);
            EditorGUILayout.LabelField(observer != null ? "Connected · changes are committed with Apply." : "Choose a camera and player, then Apply once.", EditorStyles.miniLabel);
        }

        /// <summary>Offers scene HUD setup once the observer connection has been applied.</summary>
        /// <param name="owner">Workspace that tracks pending changes.</param>
        private void DrawHud(ObjectWorkspace owner)
        {
            using (new EditorGUI.DisabledScope(owner.HasChanges || observer == null || EditorApplication.isPlayingOrWillChangePlaymode))
                ObjectSceneHudAuthoring.Draw(observer);
        }

        /// <summary>Lets the user pick a player prefab and choose a camera inside it.</summary>
        /// <param name="owner">Workspace that saves the selection.</param>
        private void DrawPrefab(ObjectWorkspace owner)
        {
            // The observer can edit a different prefab from the interaction tabs.
            GameObject current = player != null && EditorUtility.IsPersistent(player)
                ? AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GetAssetPath(player)) : null;
            using (new EditorGUI.DisabledScope(HasChanges))
            {
                GameObject selected = (GameObject)StudioGUI.ObjectField(new GUIContent("Player Prefab",
                    "Player prefab to edit. Leave empty to set up scene objects."), current, typeof(GameObject), false);
                if (selected != current && (selected == null || ObjectAuthoringSave.TryValidate(selected, out _)))
                {
                    observer = selected != null ? selected.GetComponentInChildren<HoverObserver>(true) : null;
                    ObserverId = Capture(observer);
                    camera = null;
                    player = selected;
                    CameraId = OriginalCamera = OriginalPlayer = string.Empty;
                    PlayerId = Capture(player);
                    PlayerFlag = OriginalFlag = ObjectFlagCatalog.Find("Player");
                    ExistingPlayerFlags = ObjectIdentityAuthoring.Capture(player);
                    if (observer != null)
                        ReadApplied();
                    else if (selected != null)
                    {
                        // Preselect the camera only when there is a single choice.
                        Camera[] cameras = selected.GetComponentsInChildren<Camera>(true);
                        if (cameras.Length == 1)
                        {
                            camera = cameras[0];
                            CameraId = Capture(camera);
                        }
                    }
                    current = selected;
                    owner.Persist();
                }
            }
            if (current == null)
                return;
            // Rebuild camera names only when the selected prefab changes.
            if (cameraPrefab != current)
            {
                cameraPrefab = current;
                cameraChoices = current.GetComponentsInChildren<Camera>(true);
                cameraNames = new GUIContent[cameraChoices.Length + 1];
                cameraNames[0] = new GUIContent("Select camera", "Choose an existing camera in this player prefab.");
                for (int index = 0; index < cameraChoices.Length; index++)
                    cameraNames[index + 1] = new GUIContent(AnimationUtility.CalculateTransformPath(cameraChoices[index].transform, current.transform),
                        "Select this camera for the observer.");
            }
            EditorGUI.BeginChangeCheck();
            int requested = StudioGUI.Popup(new GUIContent("Prefab Camera", "Camera the observer will use from this prefab."), Array.IndexOf(cameraChoices, camera) + 1, cameraNames);
            if (EditorGUI.EndChangeCheck())
            {
                Undo.RecordObject(owner, "Select observer prefab camera");
                camera = requested > 0 ? cameraChoices[requested - 1] : null;
                CameraId = Capture(camera);
                owner.Persist();
            }
        }

        #endregion

        #region Confirmation

        /// <summary>Checks that the draft can be saved and that its source setup is still current.</summary>
        /// <param name="warning">Explains the first problem that blocks Apply.</param>
        /// <returns>True when there are no edits or the draft is safe to apply.</returns>
        internal bool TryValidate(out string warning)
        {
            warning = string.Empty;
            if (!HasChanges)
                return true;
            // All references must stay inside one writable prefab or one loaded scene.
            if (camera == null || player == null
                || !EditorUtility.IsPersistent(camera) && EditorSceneManager.IsPreviewScene(camera.gameObject.scene)
                || !EditorUtility.IsPersistent(player) && EditorSceneManager.IsPreviewScene(player.scene)
                || PlayerFlag == null)
                warning = "Choose a loaded gameplay camera, player root and a defined player flag.";
            else if (EditorUtility.IsPersistent(camera) != EditorUtility.IsPersistent(player)
                || EditorUtility.IsPersistent(player) && (AssetDatabase.GetAssetPath(camera) != AssetDatabase.GetAssetPath(player)
                    || observer != null && AssetDatabase.GetAssetPath(observer) != AssetDatabase.GetAssetPath(player)
                    || !ObjectAuthoringSave.TryValidate(player, out warning)))
                warning = "Choose camera, player and observer from the same writable prefab, or all from the same loaded scene.";
            else if (!EditorUtility.IsPersistent(player) && (camera.gameObject.scene != player.scene
                || observer != null && observer.gameObject.scene != camera.gameObject.scene))
                warning = "Choose an observer, camera and player in the same gameplay scene so their references can be saved.";
            else if (ObserverId.Length > 0 && observer == null)
                warning = "The original scene observer is unavailable. Restore its scene or Discard before reconnecting.";
            else if (observer != null && (Capture(observer.ConfiguredView) != OriginalCamera || observer.PlayerFlag != OriginalFlag)
                || ObjectIdentityAuthoring.Capture(player) != ExistingPlayerFlags)
                warning = "Scene observer or player flag changed elsewhere. Discard to reload it.";
            return warning.Length == 0;
        }

        /// <summary>Saves the observer draft in its scene or prefab as part of workspace Apply.</summary>
        internal void Apply()
        {
            if (!HasChanges)
                return;
            // Scene objects and prefab assets use different save paths.
            if (EditorUtility.IsPersistent(player))
                observer = ObjectObserverAssets.Apply(camera, player, PlayerFlag, observer);
            else
            {
                observer = HoverAuthoring.SetupObserver(camera, player, PlayerFlag, observer);
                EditorSceneManager.MarkSceneDirty(camera.gameObject.scene);
                EditorSceneManager.MarkSceneDirty(player.scene);
            }
            ReadApplied();
        }

        /// <summary>Drops the draft and reloads the applied observer setup.</summary>
        internal void Discard()
        {
            // Reset the draft first so refresh can read the saved observer.
            CameraId = OriginalCamera;
            PlayerId = OriginalPlayer;
            PlayerFlag = OriginalFlag;
            camera = Resolve<Camera>(CameraId);
            player = Resolve<GameObject>(PlayerId);
            Refresh();
        }

        #endregion

        #endregion
    }
}

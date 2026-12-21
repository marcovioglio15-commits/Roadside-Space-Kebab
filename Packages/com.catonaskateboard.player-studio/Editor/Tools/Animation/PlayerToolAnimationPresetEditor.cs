using StudioGUI = CatOnASkateboard.StudioColors.Editor.StudioFieldGUI;
using CatOnASkateboard.StudioColors.Editor;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.PlayerStudio.Editor
{
    /// <summary>Edits tool animation tracks, key times and poses.</summary>
    [CustomEditor(typeof(PlayerToolAnimationPreset))]
    internal sealed class PlayerToolAnimationPresetEditor : UnityEditor.Editor
    {
        #region Serialized Fields

        [Header("Hierarchy")]
        [Tooltip("Hierarchy used to pick targets and read poses. Only target paths go into the preset.")]
        [SerializeField]
        private GameObject hierarchySource;
        private bool setupOpen = true;
        private bool tracksOpen = true;

        #endregion

        #region Methods

        #region Inspector

        /// <summary>Chooses the hierarchy for the track pickers and pose capture.</summary>
        /// <param name="root">Tools root, or arm root for idle clips.</param>
        internal void Bind(Transform root)
        {
            hierarchySource = root != null ? root.gameObject : null;
        }

        /// <summary>Shows clip settings and tracks, then reports any invalid settings.</summary>
        public override void OnInspectorGUI()
        {
            // A saved preset can also be edited in a separate draft window.
            if (EditorUtility.IsPersistent(target)
                && StudioButton.Draw(new GUIContent("Open Animation Editor", "Open a draft of this animation preset.")))
                PlayerToolAnimationWindow.Open((PlayerToolAnimationPreset)target, hierarchySource != null ? hierarchySource.transform : null);
            using EditorGUI.DisabledScope editing = new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode);
            serializedObject.Update();
            SerializedProperty tween = serializedObject.FindProperty("Tween");
            StudioGUI.PropertyField(tween);
            if (tween.objectReferenceValue != null)
            {
                StudioFields.Draw(serializedObject, "TweenBindings");
                serializedObject.ApplyModifiedProperties();
                if (!((PlayerToolAnimationPreset)target).TryValidate(out string problem))
                    EditorGUILayout.HelpBox(problem, MessageType.Warning);
                return;
            }
            if (PlayerToolFields.Section(ref setupOpen, "Animation Setup", "Set the clip length and choose a hierarchy to browse."))
            {
                using StudioFieldLayout.SectionScope indent = new StudioFieldLayout.SectionScope(1);
                hierarchySource = (GameObject)StudioGUI.ObjectField(new GUIContent("Hierarchy Source",
                    "Choose the Tools root, or the arm root for idle clips."), hierarchySource, typeof(GameObject), true);
                PlayerToolFields.Scalar(serializedObject.FindProperty("Duration"));
            }
            if (PlayerToolFields.Section(ref tracksOpen, "Tracks", "Pick the objects to animate and add their keys."))
                DrawTracks(serializedObject.FindProperty("Tracks"));
            serializedObject.ApplyModifiedProperties();
            if (EditorUtility.IsPersistent(target) && StudioFields.Button("Create Tween Preset", "Copy supported tracks into a new Tween Preset."))
                PlayerToolTweenConversion.Create((PlayerToolAnimationPreset)target);
            if (!((PlayerToolAnimationPreset)target).TryValidate(out string warning))
                EditorGUILayout.LabelField(warning, EditorStyles.wordWrappedMiniLabel);
        }

        /// <summary>Shows each track's target and opens its key list on demand.</summary>
        /// <param name="tracks">Animation track array.</param>
        private void DrawTracks(SerializedProperty tracks)
        {
            using StudioFieldLayout.SectionScope listIndent = new StudioFieldLayout.SectionScope(1);
            Transform root = hierarchySource != null ? hierarchySource.transform : null;
            bool allowRoot = hierarchySource != null && hierarchySource.GetComponent<PlayerHost>() == null;
            // Let users pick paths from the sample hierarchy. Keep the player root out of the choices.
            for (int index = 0; index < tracks.arraySize; index++)
            {
                SerializedProperty track = tracks.GetArrayElementAtIndex(index);
                SerializedProperty path = track.FindPropertyRelative("Path");
                string route = path.stringValue;
                string targetName = route.Length == 0 ? "Hierarchy Root" : route.Substring(route.LastIndexOf('/') + 1);
                if (StudioArrayGUI.Header(tracks, index, new GUIContent($"{index + 1}. {targetName}", route)))
                    break;
                if (!track.isExpanded)
                    continue;
                using StudioFieldLayout.SectionScope trackIndent = new StudioFieldLayout.SectionScope(1);
                PlayerHierarchyMenu.DrawPath(path, root, new GUIContent("Target", path.tooltip), allowRoot);
                StudioFields.Draw(track, "Space", "RelativeToStart");
                SerializedProperty keys = track.FindPropertyRelative("Keys");
                keys.isExpanded = StudioArrayGUI.Foldout(keys, new GUIContent($"Keys ({keys.arraySize})", keys.tooltip));
                if (keys.isExpanded)
                    DrawKeys(keys, track, PlayerHierarchy.Resolve(root, path.stringValue));
            }
            StudioArrayGUI.Add(tracks, "Add Track", () => new PlayerToolTrack());
        }

        /// <summary>Shows and edits the keys for one track.</summary>
        /// <param name="keys">Track's key array.</param>
        /// <param name="track">Track that sets the space and whether poses are offsets.</param>
        /// <param name="animated">Target in the preview hierarchy, if found.</param>
        private static void DrawKeys(SerializedProperty keys, SerializedProperty track, Transform animated)
        {
            using StudioFieldLayout.SectionScope listIndent = new StudioFieldLayout.SectionScope(1);
            // Keep the key number and time visible while the pose fields are closed.
            for (int index = 0; index < keys.arraySize; index++)
            {
                SerializedProperty frame = keys.GetArrayElementAtIndex(index);
                SerializedProperty time = frame.FindPropertyRelative("Time");
                if (StudioArrayGUI.Header(keys, index, new GUIContent($"Key {index + 1} · {time.floatValue:0.###} s", keys.tooltip)))
                    break;
                if (!frame.isExpanded)
                    continue;
                using StudioFieldLayout.SectionScope keyIndent = new StudioFieldLayout.SectionScope(1);
                PlayerToolFields.Scalar(time);
                StudioFields.Draw(frame, "RotationDirection");
                SerializedProperty pose = frame.FindPropertyRelative("Pose");
                PlayerToolFields.Pose(pose);
                using (new EditorGUI.DisabledScope(animated == null))
                    if (StudioButton.Draw(new GUIContent("Read Current Pose", "Read the target pose in the track's space. Relative tracks use zero offset.")))
                        pose.boxedValue = track.FindPropertyRelative("RelativeToStart").boolValue
                            ? PlayerToolPose.Identity : PlayerToolPose.Read(animated, (PlayerToolSpace)track.FindPropertyRelative("Space").enumValueIndex);
            }
            StudioArrayGUI.Add(keys, "Add Key", () => new PlayerToolKey());
        }

        #endregion

        #endregion
    }
}

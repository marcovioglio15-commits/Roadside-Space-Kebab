using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.StudioIdentity.Editor
{
    /// <summary>Scans project flag fields and lets package editors open or edit their results.</summary>
    public static class ObjectFlagProject
    {
        #region Integration

        /// <summary>Lets Objects Logic Studio build a preset entry for a flag and its slot index.</summary>
        public static Func<ObjectFlag, int, object> PortableValueFactory { internal get; set; }
        /// <summary>Lets the preset editor identify the field type behind an empty list.</summary>
        public static Func<SerializedProperty, bool> PortableArrayPredicate { internal get; set; }
        /// <summary>Lets a package open the flag field in its own editor when the user selects Ping.</summary>
        public static event Func<UnityEngine.Object, string, bool> OpenEditor;
        /// <summary>Whether the flag tool restored its snapshots during the latest Undo or Redo.</summary>
        public static bool UndoRestored { get; internal set; }

        #endregion
        #region Methods
        #region Portable Schema

        /// <summary>Checks whether a field has the structure of an Objects Logic Studio preset value.</summary>
        /// <param name="property">Serialized field seen by the scan.</param>
        /// <returns>True when the type and required preset fields match.</returns>
        public static bool IsPortableValue(SerializedProperty property)
        {
            // Check the type before reading Array. Unity also uses that name for list contents.
            if (property == null || property.isArray
                || property.propertyType is not (SerializedPropertyType.Generic or SerializedPropertyType.ManagedReference))
                return false;
            if (property.type != "ObjectPresetValue" && (property.propertyType != SerializedPropertyType.ManagedReference
                || !property.managedReferenceFullTypename.EndsWith(".ObjectPresetValue", StringComparison.Ordinal)))
                return false;
            return property.FindPropertyRelative("Name")?.propertyType == SerializedPropertyType.String
                && property.FindPropertyRelative("TypeName")?.propertyType == SerializedPropertyType.String
                && property.FindPropertyRelative("Array")?.propertyType == SerializedPropertyType.Boolean
                && property.FindPropertyRelative("Children") is { isArray: true, propertyType: SerializedPropertyType.Generic };
        }

        #endregion
        #region Scanning

        /// <summary>Finds flag fields and shared asset links when the user runs a scan.</summary>
        /// <param name="scenes">Whether scene files are included.</param>
        /// <param name="packages">Whether package assets are included.</param>
        /// <param name="emptySlots">Whether empty flag list slots count as missing.</param>
        /// <param name="asset">Asset to start from. Null scans the project.</param>
        /// <param name="follow">Whether a scoped scan follows shared asset references.</param>
        /// <returns>Fields and links found, with any errors or cancellation recorded.</returns>
        internal static ObjectFlagScan Scan(bool scenes, bool packages, bool emptySlots, UnityEngine.Object asset = null, bool follow = true)
        {
            ObjectFlagScan result = new ObjectFlagScan();
            List<string> paths = asset != null ? new List<string> { AssetDatabase.GetAssetPath(asset) } : new List<string>(AssetDatabase.GetAllAssetPaths());
            HashSet<string> visited = new HashSet<string>(paths);
            try
            {
                // A scoped scan can add more paths as it follows shared assets.
                for (int index = 0; index < paths.Count; index++)
                {
                    string path = paths[index];
                    if ((!packages && path.StartsWith("Packages/", StringComparison.Ordinal) && (asset == null || index > 0))
                        || !Candidate(path, scenes || asset != null && index == 0))
                        continue;
                    if (EditorUtility.DisplayCancelableProgressBar("Identity Flags", path, (float)index / paths.Count))
                    {
                        result.Cancelled = true;
                        break;
                    }
                    try
                    {
                        int firstLink = result.Links.Count;
                        ObjectFlagAssetAccess.Visit(path, owner =>
                        {
                            Capture(result, path, owner, emptySlots);
                            return false;
                        });
                        // Follow only links found in this asset and visit each target path once.
                        if (asset != null && follow)
                            for (int link = firstLink; link < result.Links.Count; link++)
                            {
                                string target = result.Links[link].TargetPath;
                                if (visited.Add(target))
                                    paths.Add(target);
                            }
                    }
                    catch (Exception exception)
                    {
                        result.Errors.Add(path + ": " + exception.Message);
                    }
                }
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }
            return result;
        }

        /// <summary>Checks which assets can contain saved fields for the scan.</summary>
        /// <param name="path">Asset database path.</param>
        /// <param name="scenes">Whether scene files are enabled.</param>
        /// <returns>True for assets that can contain serialized selections.</returns>
        private static bool Candidate(string path, bool scenes)
        {
            switch (Path.GetExtension(path).ToLowerInvariant())
            {
                case ".unity":
                    return scenes;
                case ".prefab":
                case ".asset":
                case ".mat":
                case ".anim":
                case ".controller":
                case ".overridecontroller":
                case ".playable":
                case ".guiskin":
                    return true;
                default:
                    Type type = AssetDatabase.GetMainAssetTypeAtPath(path);
                    return type != null && typeof(ScriptableObject).IsAssignableFrom(type) && type != typeof(MonoScript);
            }
        }

        /// <summary>Records flag fields and links from one loaded object.</summary>
        /// <param name="result">Scan result receiving locations and shared asset links.</param>
        /// <param name="path">Asset or scene path.</param>
        /// <param name="owner">Loaded object or component being scanned.</param>
        /// <param name="emptySlots">Whether empty flag slots are invalid.</param>
        private static void Capture(ObjectFlagScan result, string path, UnityEngine.Object owner, bool emptySlots)
        {
            // Skip flag definitions and tool presets that should not count as gameplay usage.
            if (owner is ObjectFlag or ObjectFlagGroupsPreset or ObjectFlagValidationPreset)
                return;
            using SerializedObject data = new SerializedObject(owner);
            using SerializedProperty property = data.GetIterator();
            bool enter = true;
            while (property.Next(enter))
            {
                enter = true;
                bool flag = ObjectFlagStorage.IsFlag(property, out bool portable);
                if (flag)
                {
                    result.Fields.Add(new ObjectFlagField(path, owner, property, portable, flag, emptySlots));
                    // Report the list as one field without scanning its entries again.
                    enter = false;
                }
                else if (property.propertyType == SerializedPropertyType.ObjectReference
                    && property.objectReferenceValue is ScriptableObject target && target is not ObjectFlag)
                    result.Links.Add(new ObjectFlagLink(path + ":" + ObjectFlagAssetAccess.Id(owner),
                        AssetDatabase.GetAssetPath(target) + ":" + ObjectFlagAssetAccess.Id(target),
                        ObjectFlagLabels.Root(owner, path), ObjectFlagLabels.Path(property)));
            }
        }

        #endregion
        #region Navigation

        /// <summary>Opens the flag field in its package editor or in the standalone field window.</summary>
        /// <param name="owner">Resolved owner to inspect.</param>
        /// <param name="path">Exact serialized selection path.</param>
        internal static void Open(UnityEngine.Object owner, string path)
        {
            EditorGUIUtility.PingObject(owner);
            // Give registered editors the first chance to open the field.
            if (OpenEditor != null)
                foreach (Func<UnityEngine.Object, string, bool> open in OpenEditor.GetInvocationList())
                    if (open(owner, path))
                        return;
            Selection.activeObject = owner;
            ObjectFlagOwnerWindow.Open(owner, path);
        }

        #endregion
        #endregion
    }

    /// <summary>Holds the field locations, links, and scan errors after asset access ends.</summary>
    internal sealed class ObjectFlagScan
    {
        internal readonly List<ObjectFlagField> Fields = new List<ObjectFlagField>();
        internal readonly List<ObjectFlagLink> Links = new List<ObjectFlagLink>();
        internal readonly List<string> Errors = new List<string>();
        internal bool Cancelled;
        /// <summary>Whether the scan finished without cancellation or read errors.</summary>
        internal bool Complete => !Cancelled && Errors.Count == 0;
    }

    /// <summary>Tracks a shared asset so the results can show its fields under each caller.</summary>
    internal sealed class ObjectFlagLink
    {
        internal readonly string Owner;
        internal readonly string Target;
        internal readonly string Root;
        internal readonly string Label;
        /// <summary>Project path of the shared asset, without the owner ID.</summary>
        internal string TargetPath => Target.Substring(0, Target.IndexOf(':'));

        #region Methods
        #region Construction

        /// <summary>Saves a link from the scanned owner to the shared asset it references.</summary>
        /// <param name="owner">Source asset and component identity.</param>
        /// <param name="target">Referenced shared asset identity.</param>
        /// <param name="root">Display path of the referring owner.</param>
        /// <param name="label">Reference field's named path.</param>
        internal ObjectFlagLink(string owner, string target, string root, string label)
        {
            Owner = owner;
            Target = target;
            Root = root;
            Label = label;
        }

        #endregion
        #endregion
    }
}

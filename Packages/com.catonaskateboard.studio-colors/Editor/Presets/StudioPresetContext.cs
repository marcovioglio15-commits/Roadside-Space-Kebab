using System;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace CatOnASkateboard.StudioColors.Editor
{
    /// <summary>Lets a tool such as Excel Exchange read or update the draft shown by a Studio window.</summary>
    public sealed class StudioPresetContext
    {
        #region Properties

        public ScriptableObject Source { get; }
        public Object UndoOwner { get; }
        public string Scope { get; }
        public string[] Paths { get; }
        public Func<Object> Capture { get; }
        public Action<Object> Import { get; }
        public Func<bool> IsCurrent { get; }
        public Func<Object, string> Validate { get; }

        #endregion
        #region Methods
        #region Construction

        /// <summary>Connects the callbacks that capture, validate and update a draft.</summary>
        /// <param name="source">Saved preset that the window applies to.</param>
        /// <param name="undoOwner">Object Unity records when the draft changes.</param>
        /// <param name="capture">Makes a copy of the current values for the external tool.</param>
        /// <param name="import">Copies approved values back to the draft.</param>
        /// <param name="isCurrent">Checks that the same preset and editing scope remain open.</param>
        /// <param name="scope">Name of the preset section being edited.</param>
        /// <param name="paths">Fields included in that section. Null uses all visible fields.</param>
        /// <param name="validate">Optional existing preset validation.</param>
        public StudioPresetContext(ScriptableObject source, Object undoOwner, Func<Object> capture,
            Action<Object> import, Func<bool> isCurrent, string scope = "", string[] paths = null,
            Func<Object, string> validate = null)
        {
            Source = source;
            UndoOwner = undoOwner;
            Capture = capture;
            Import = import;
            IsCurrent = isCurrent;
            Scope = scope;
            Paths = paths;
            Validate = validate;
        }

        /// <summary>Connects an external action to the working copy so imported values wait for Apply.</summary>
        /// <param name="source">Persistent source identity.</param>
        /// <param name="draft">Working copy shown by the selected window.</param>
        /// <param name="owner">Window owning this editing session.</param>
        /// <param name="changed">Refreshes pending state after an import.</param>
        /// <param name="paths">Fields to copy. Null uses all visible fields.</param>
        /// <param name="scope">Name of the section this action can edit.</param>
        /// <param name="current">Additional selection check for shared documents.</param>
        /// <param name="validate">Optional validation of the proposed values.</param>
        /// <param name="undoOwner">Optional object to record for Undo. Null records the draft.</param>
        /// <returns>A context whose snapshots preserve object references.</returns>
        public static StudioPresetContext ForDraft(ScriptableObject source, Object draft, EditorWindow owner,
            Action changed, string[] paths = null, string scope = "", Func<bool> current = null,
            Func<Object, string> validate = null, Object undoOwner = null)
        {
            // The window creates this context when the user requests import or export.
            return new StudioPresetContext(source, undoOwner != null ? undoOwner : draft,
                () => Clone(draft), proposal =>
                {
                    using SerializedObject destination = new SerializedObject(draft);
                    using SerializedObject incoming = new SerializedObject(proposal);
                    if (paths != null)
                        foreach (string path in paths)
                            destination.CopyFromSerializedProperty(incoming.FindProperty(path));
                    else
                    {
                        using SerializedProperty property = incoming.GetIterator();
                        if (property.NextVisible(true))
                            do
                                if (!property.name.StartsWith("m_", StringComparison.Ordinal))
                                    destination.CopyFromSerializedProperty(property);
                            while (property.NextVisible(false));
                    }
                    destination.ApplyModifiedPropertiesWithoutUndo();
                    changed?.Invoke();
                    owner.Repaint();
                }, () => owner != null && source != null && draft != null && (current == null || current()),
                scope, paths, validate);
        }

        /// <summary>Makes a temporary copy that can be inspected or edited during import.</summary>
        /// <param name="source">Preset or component preview to copy.</param>
        /// <returns>Hidden copy. The caller releases it when finished.</returns>
        public static Object Clone(Object source)
        {
            Object copy = Object.Instantiate(source);
            copy.name = source.name;
            copy.hideFlags = HideFlags.HideAndDontSave;
            if (copy is Component component)
                component.gameObject.hideFlags = HideFlags.HideAndDontSave;
            return copy;
        }

        /// <summary>Destroys the temporary copy, including its GameObject if the copy is a component.</summary>
        /// <param name="snapshot">Temporary object or component returned by Clone.</param>
        public static void Release(Object snapshot)
        {
            if (snapshot != null && !EditorUtility.IsPersistent(snapshot))
                Object.DestroyImmediate(snapshot is Component component ? component.gameObject : snapshot);
        }

        #endregion
        #endregion
    }
}

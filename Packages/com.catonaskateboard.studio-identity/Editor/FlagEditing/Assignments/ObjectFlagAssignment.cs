using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;

namespace CatOnASkateboard.StudioIdentity.Editor
{
    /// <summary>Writes flag picker choices to the draft or to the field that opened it.</summary>
    internal sealed class ObjectFlagAssignment
    {
        #region State

        private readonly ObjectFlagField field;
        private readonly Action changed;
        private ObjectFlag[] expected;
        private readonly ObjectFlagDraftSession session;
        private readonly int generation;
        private bool valid = true;
        /// <summary>Whether the picker still belongs to the same draft or standalone field.</summary>
        internal bool Valid => valid && (session == null || !session.Released && session.Generation == generation);

        #endregion
        #region Methods
        #region Editing

        /// <summary>Saves the opening selection so the picker can compare it against later changes.</summary>
        /// <param name="selection">Field that opened the picker.</param>
        /// <param name="onChanged">Callback that refreshes the caller after an edit.</param>
        /// <param name="draft">Draft to receive selections, if one is open.</param>
        internal ObjectFlagAssignment(ObjectFlagField selection, Action onChanged, ObjectFlagDraftSession draft = null)
        {
            field = selection;
            session = draft;
            generation = draft != null ? draft.Generation : 0;
            expected = draft != null ? draft.Values(selection) : selection.Flags;
            changed = onChanged;
        }

        /// <summary>Updates a multi-flag list or replaces the flag in a single-value field.</summary>
        /// <param name="flag">Flag to include or remove. Null clears the whole selection.</param>
        /// <param name="include">Whether this flag should be selected.</param>
        internal void Assign(ObjectFlag flag, bool include)
        {
            List<ObjectFlag> next = expected.Where(value => value != null).Distinct().ToList();
            // One-slot fields replace their value. Clearing starts over for either field type.
            if (!field.Multiple || flag == null)
                next.Clear();
            if (flag != null)
                if ((include || !field.Multiple) && !next.Contains(flag))
                    next.Add(flag);
                else if (!include && field.Multiple)
                    next.Remove(flag);
            Apply(next);
        }

        /// <summary>Removes missing slots and keeps the remaining flags.</summary>
        internal void RemoveMissing()
        {
            if (session != null && Valid)
            {
                session.SetSelection(field, expected.Where(flag => flag != null).ToArray(), true);
                expected = session.Values(field);
                changed?.Invoke();
                return;
            }
            Apply(expected.Where(flag => flag != null).ToList());
        }

        /// <summary>Writes the new selection after checking that the picker still matches the field.</summary>
        /// <param name="next">Flags to save in the field.</param>
        private void Apply(List<ObjectFlag> next)
        {
            try
            {
                if (!Valid)
                    return;
                // A draft records the choice for Apply. A standalone picker opens and saves the field now.
                if (session != null)
                {
                    session.SetSelection(field, next.ToArray());
                    expected = session.Values(field);
                    changed?.Invoke();
                    return;
                }
                if (!Valid || !ObjectFlagAssetAccess.Writable(field.AssetPath))
                    throw new InvalidOperationException("This asset is no longer writable. Refresh the scan.");
                bool found = field.Visit((owner, property) =>
                {
                    // The slot and its previous values must still match the opening selection.
                    if (!field.Matches(property, expected) || ObjectFlagLabels.Path(property, field.Portable) != field.Label)
                        throw new InvalidOperationException("This selection changed outside the tool. Refresh the scan before editing it.");
                    ObjectFlagStorage.Write(property, field.Portable, next);
                    bool applied = property.serializedObject.ApplyModifiedProperties();
                    expected = field.Multiple ? next.ToArray() : new[] { next.Count > 0 ? next[0] : null };
                    field.Flags = expected;
                    field.Missing = 0;
                    return applied;
                }, true);
                if (!found)
                    throw new InvalidOperationException("The original field no longer exists. Refresh the scan.");
                changed?.Invoke();
            }
            catch (Exception exception)
            {
                valid = false;
                ObjectFlagOperations.Report(exception.Message, new[] { field.Location });
            }
        }

        #endregion
        #region Navigation

        /// <summary>Opens the owner of the scanned field, loading its scene if needed.</summary>
        /// <param name="field">Field to open from the project scan.</param>
        internal static void Ping(ObjectFlagField field)
        {
            if (field.AssetPath.EndsWith(".unity", StringComparison.OrdinalIgnoreCase))
            {
                Scene scene = SceneManager.GetSceneByPath(field.AssetPath);
                if (!scene.IsValid() || !scene.isLoaded)
                    EditorSceneManager.OpenScene(field.AssetPath, OpenSceneMode.Additive);
            }
            if (!field.Visit((owner, property) =>
            {
                ObjectFlagProject.Open(owner, field.PropertyPath);
                return false;
            }))
                ObjectFlagOperations.Report("The original field no longer exists. Refresh the scan.", new[] { field.Location });
        }

        #endregion
        #endregion
    }
}

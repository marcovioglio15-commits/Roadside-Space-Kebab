using System;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Keeps a draft of magnet slots, filters, priorities and preview model.</summary>
    [Serializable]
    internal sealed class ContactMagnetLayout
    {
        #region Fields

        [Header("Layout")]
        [Tooltip("Magnet layout being edited in the preview.")]
        public ContactMagnetSettings Settings = new ContactMagnetSettings();
        [Tooltip("Layout as opened. Apply checks it for outside edits.")]
        [SerializeField]
        private string baseline = string.Empty;

        #endregion
        #region Properties

        /// <summary>Whether the slots or background model differ from the loaded layout.</summary>
        internal bool HasChanges => Capture(Settings) != baseline;

        #endregion
        #region Methods
        #region Transactions

        /// <summary>Loads a copy of the layout from the current modifier draft.</summary>
        /// <param name="settings">Current magnet settings from the source window.</param>
        internal void Read(ContactMagnetSettings settings)
        {
            // Compare only the fields the layout preview can save.
            Settings = ObjectWorkspace.Copy(settings);
            baseline = Capture(settings);
        }

        /// <summary>Checks and saves the layout back to the modifier draft.</summary>
        /// <param name="current">Magnet settings receiving the updated slots and preview model.</param>
        internal void Apply(ContactMagnetSettings current)
        {
            // A change to timing can coexist with layout edits.
            if (Capture(current) != baseline)
                throw new InvalidOperationException("This contact layout changed in another window. Discard to reload it.");
            ContactMagnetSettings proposal = ObjectWorkspace.Copy(current);
            proposal.Magnets = ObjectWorkspace.Copy(Settings).Magnets;
            proposal.PreviewPrefab = Settings.PreviewPrefab;
            if (!proposal.TryValidate(out string warning))
                throw new InvalidOperationException(warning);
            current.Magnets = proposal.Magnets;
            current.PreviewPrefab = proposal.PreviewPrefab;
        }

        /// <summary>Records the layout fields used in the conflict check.</summary>
        /// <param name="settings">Contact layout to compare.</param>
        /// <returns>JSON for the slots and preview model.</returns>
        private static string Capture(ContactMagnetSettings settings)
        {
            return JsonUtility.ToJson(new ContactMagnetSettings { Magnets = settings.Magnets, PreviewPrefab = settings.PreviewPrefab });
        }

        #endregion
        #endregion
    }
}

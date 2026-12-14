using System;
using CatOnASkateboard.StudioIdentity;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Chooses which contacts can start a dialogue entry.</summary>
    public enum DialogueContactSource { Any, Collision, SpraySauce }

    /// <summary>Filters the object or sauce that made contact with a dialogue owner.</summary>
    [Serializable]
    public sealed class DialogueContactFilter
    {
        #region Fields

        [Tooltip("Accept solid collisions, Spray Sauce hits, or both.")]
        public DialogueContactSource Source;
        [Tooltip("Flags accepted on the collider or its parents, or on the bottle when a droplet was launched. An empty list accepts any flags.")]
        public ObjectFlag[] Flags = Array.Empty<ObjectFlag>();
        [Tooltip("Require any one or all of the selected flags on the same contact.")]
        public ObjectFlagMatch Match;

        #endregion

        #region Methods

        /// <summary>Checks the active source and flag selection before the trigger can be saved.</summary>
        /// <param name="warning">First invalid setting, or an empty string when valid.</param>
        /// <returns>True when the filter can be used.</returns>
        internal bool TryValidate(out string warning)
        {
            warning = "Choose a supported contact source and flag match.";
            return Source is (DialogueContactSource.Any or DialogueContactSource.Collision or DialogueContactSource.SpraySauce)
                && Match is (ObjectFlagMatch.Any or ObjectFlagMatch.All)
                && ObjectFlagRules.TryValidate(Flags, true, out warning);
        }

        /// <summary>Checks the source and flags carried by one contact.</summary>
        /// <param name="collider">Solid collider that touched the owner, or null for a droplet.</param>
        /// <param name="sprayFlags">Flags captured at spray launch, or null for a collider.</param>
        /// <returns>True when this contact can start the entry.</returns>
        internal bool Matches(Transform collider, ObjectFlag[] sprayFlags)
        {
            if (sprayFlags == null)
                return Source != DialogueContactSource.SpraySauce
                    && (Flags.Length == 0 || FlagContactQuery.Matches(collider, Flags, Match));
            if (Source == DialogueContactSource.Collision)
                return false;
            if (Flags.Length == 0)
                return true;
            foreach (ObjectFlag flag in Flags)
                if ((Array.IndexOf(sprayFlags, flag) >= 0) != (Match == ObjectFlagMatch.All))
                    return Match == ObjectFlagMatch.Any;
            return Match == ObjectFlagMatch.All;
        }

        #endregion
    }
}

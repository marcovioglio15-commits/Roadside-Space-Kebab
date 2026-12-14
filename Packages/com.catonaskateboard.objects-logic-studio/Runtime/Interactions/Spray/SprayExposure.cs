using System;
using System.Collections.Generic;
using CatOnASkateboard.StudioIdentity;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Records sauce on hit items and times their surface rules.</summary>
    internal sealed class SprayExposure
    {
        #region State
        /// <summary>Tracks the chosen rule and the hit times for one item.</summary>
        private sealed class Contact
        {
            internal SpraySurfaceRule Rule;
            internal float Started;
            internal float Last;
            internal bool Applied;
            internal bool Failed;
        }
        private readonly Dictionary<ObjectItem, Contact> contacts = new Dictionary<ObjectItem, Contact>();
        private readonly List<ObjectItem> expired = new List<ObjectItem>();
        private float cleanup;
        private ObjectIdentity identity;
        private ObjectFlag[] flags = Array.Empty<ObjectFlag>();
        private bool refreshFlags = true;
        #endregion
        #region Methods
        #region Sauce Identity

        /// <summary>Updates the drop flag cache when the bottle's identity changes.</summary>
        /// <param name="source">Bottle identity.</param>
        internal void Bind(ObjectIdentity source)
        {
            // Rebinding also covers Play sessions that retain their scene objects.
            Release();
            identity = source;
            refreshFlags = true;
            ObjectIdentity.Changed += IdentityChanged;
        }

        /// <summary>Stops listening when the bottle is disabled. Airborne drops keep their flags.</summary>
        internal void Release()
        {
            ObjectIdentity.Changed -= IdentityChanged;
        }

        /// <summary>Shares a copy of the bottle's flags across drops until the flags change.</summary>
        /// <returns>Flags to store on the next drop.</returns>
        internal ObjectFlag[] CaptureFlags()
        {
            if (!refreshFlags)
                return flags;
            refreshFlags = false;
            if (identity == null)
                return flags = Array.Empty<ObjectFlag>();
            IReadOnlyCollection<ObjectFlag> current = identity.ActiveFlags;
            flags = current.Count > 0 ? new ObjectFlag[current.Count] : Array.Empty<ObjectFlag>();
            int index = 0;
            foreach (ObjectFlag flag in current)
                flags[index++] = flag;
            return flags;
        }

        /// <summary>Marks the flag cache for refresh if this bottle changed.</summary>
        /// <param name="changed">Identity whose flags changed.</param>
        private void IdentityChanged(ObjectIdentity changed)
        {
            if (changed == identity)
                refreshFlags = true;
        }

        /// <summary>Records sauce on the hit item, including drops whose bottle has despawned.</summary>
        /// <param name="renderer">Renderer hit by the drop.</param>
        /// <param name="source">Bottle to exclude from its own hits.</param>
        /// <param name="applied">Bottle flags copied at launch.</param>
        /// <param name="emission">Spray shared by the droplets launched together.</param>
        /// <returns>The item that received the sauce, or null for scenery or a blocked item.</returns>
        internal static ObjectItem ApplyFlags(Renderer renderer, ObjectItem source, ObjectFlag[] applied, SprayEmission emission)
        {
            // Sauce on an attached ingredient counts for the assembled product.
            ObjectAssemblyProduct product = renderer.GetComponentInParent<ObjectAssemblyProduct>();
            ObjectItem item = product != null ? product.Item : renderer.GetComponentInParent<ObjectItem>();
            if (item == null || item == source || item.IsConsumed || !item.isActiveAndEnabled)
                return null;
            item.ApplySauce(applied, emission);
            return item;
        }

        #endregion
        #region Contact
        /// <summary>Clears the bottle's exposure records for a new Play session.</summary>
        internal void Clear()
        {
            contacts.Clear();
            expired.Clear();
            cleanup = 0f;
        }

        /// <summary>Tracks repeated hits and applies the first matching surface rule once it has enough exposure.</summary>
        /// <param name="source">Bottle that owns the surface rules.</param>
        /// <param name="item">Item hit by the drop.</param>
        /// <returns>The applied rule, or null if no rule is ready.</returns>
        internal SpraySurfaceRule Hit(ObjectSpraySauce source, ObjectItem item)
        {
            // The drop has already recorded the sauce for recipes and dialogue.
            if (item == null || item == source.Item || item.IsConsumed || !item.isActiveAndEnabled)
                return null;
            if (!source.Settings.ChangeAppearance)
                return null;
            // Clear old items at most once per second while hits arrive.
            if (Time.time >= cleanup)
            {
                expired.Clear();
                foreach (KeyValuePair<ObjectItem, Contact> pair in contacts)
                    if (pair.Key == null || !pair.Key.isActiveAndEnabled || pair.Key.IsConsumed)
                        expired.Add(pair.Key);
                foreach (ObjectItem key in expired)
                    contacts.Remove(key);
                cleanup = Time.time + 1f;
            }
            if (!contacts.TryGetValue(item, out Contact contact))
            {
                if (contacts.Count >= 128)
                    return null;
                foreach (SpraySurfaceRule rule in source.Settings.Rules)
                    if (item.Identity.Matches(rule.Flags, rule.Match))
                    {
                        contact = new Contact { Rule = rule, Started = Time.time, Last = Time.time };
                        contacts.Add(item, contact);
                        break;
                    }
                if (contact == null)
                    return null;
            }
            if (!item.Identity.Matches(contact.Rule.Flags, contact.Rule.Match))
            {
                contacts.Remove(item);
                return null;
            }
            if (contact.Applied || contact.Failed)
                return contact.Applied ? contact.Rule : null;
            if (Time.time - contact.Last > contact.Rule.ContactGap)
                contact.Started = Time.time;
            contact.Last = Time.time;
            if (Time.time - contact.Started < contact.Rule.Exposure || !item.Acquire(source, InteractionChannels.None))
                return null;
            try
            {
                if (ItemAppearanceChanges.TryPrepare(item, contact.Rule.Appearance, out ItemAppearanceChanges changes, out string warning))
                {
                    changes.Commit();
                    // Apply tint after the material change so it uses the new base color.
                    if (ContactEffectRun.TryPrepare(item, contact.Rule.Tint, out ContactEffectRun tint, out warning))
                    {
                        tint.Animate(1f);
                        tint.Commit(source.Item);
                        contact.Applied = true;
                    }
                    else
                        changes.Restore();
                }
                if (!contact.Applied)
                {
                    Debug.LogWarning("Spray Sauce: " + warning, item);
                    contact.Failed = true;
                }
            }
            finally
            {
                item.Release(source);
            }
            return contact.Applied ? contact.Rule : null;
        }
        #endregion
        #endregion
    }
}

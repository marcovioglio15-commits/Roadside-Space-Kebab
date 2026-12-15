using System.Collections.Generic;
using CatOnASkateboard.StudioIdentity;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Matches fresh contacts against the trigger assets used by one dialogue.</summary>
    internal sealed class DialogueContactEvents
    {
        #region State

        private readonly HashSet<DialogueTriggerPreset> triggers = new HashSet<DialogueTriggerPreset>();
        private readonly Dictionary<DialogueTriggerPreset, int> matches = new Dictionary<DialogueTriggerPreset, int>();
        private readonly Dictionary<DialogueTriggerPreset, (int frame, SprayEmission emission)> interruptions =
            new Dictionary<DialogueTriggerPreset, (int frame, SprayEmission emission)>();
        private ObjectItem owner;

        #endregion

        #region Methods

        /// <summary>Listens for contact only when the active tree contains a Contact trigger.</summary>
        /// <param name="item">Dialogue owner that receives contacts.</param>
        /// <param name="tree">Validated tree, or null when the dialogue is disabled.</param>
        internal void Configure(ObjectItem item, DialogueTree tree)
        {
            if (owner != null)
                owner.DialogueContact -= Record;
            owner = null;
            triggers.Clear();
            matches.Clear();
            interruptions.Clear();
            if (item == null || tree == null)
                return;
            foreach (DialogueNode block in tree.Nodes)
                if (!block.End)
                    foreach (DialogueRow row in block.Entries)
                        if (row.Trigger.Type == DialogueTrigger.Contact)
                            triggers.Add(row.Trigger);
            if (triggers.Count == 0)
                return;
            owner = item;
            owner.DialogueContact += Record;
        }

        /// <summary>Checks whether the trigger received a recent matching contact.</summary>
        /// <param name="trigger">Preset being evaluated by a row or route.</param>
        /// <param name="interrupting">Whether the contact would open an interruption.</param>
        /// <returns>True during this frame and the next, so a late hit can reach the observer.</returns>
        internal bool Has(DialogueTriggerPreset trigger, bool interrupting)
        {
            if (!interrupting)
                return matches.TryGetValue(trigger, out int frame) && Time.frameCount - frame <= 1;
            return interruptions.TryGetValue(trigger, out (int frame, SprayEmission emission) contact)
                && Time.frameCount - contact.frame <= 1 && (contact.emission == null || contact.emission.CanInterrupt(owner));
        }

        /// <summary>Clears the contact and marks its spray when an interruption takes over.</summary>
        /// <param name="interruptionTrigger">Trigger that started the interruption, or null for an ordinary entry.</param>
        internal void Accept(DialogueTriggerPreset interruptionTrigger)
        {
            if (interruptionTrigger != null && interruptions.TryGetValue(interruptionTrigger, out (int frame, SprayEmission emission) contact))
                contact.emission?.AcceptInterruption(owner);
            matches.Clear();
            interruptions.Clear();
        }

        /// <summary>Checks flags at impact, before the source can change or disappear.</summary>
        /// <param name="collider">Solid contact source, or null for a droplet.</param>
        /// <param name="sprayFlags">Flags captured at spray launch, or null for a collider.</param>
        /// <param name="emission">Spray shared by the droplets, or null for a collider.</param>
        private void Record(Transform collider, ObjectFlag[] sprayFlags, SprayEmission emission)
        {
            int frame = Time.frameCount;
            bool canInterrupt = emission == null || emission.CanInterrupt(owner);
            foreach (DialogueTriggerPreset trigger in triggers)
            {
                bool newContact = !matches.TryGetValue(trigger, out int previous) || frame != previous;
                bool newInterruption = canInterrupt && (!interruptions.TryGetValue(trigger, out (int frame, SprayEmission emission) current)
                    || frame != current.frame || current.emission != null && !current.emission.CanInterrupt(owner));
                if ((!newContact && !newInterruption) || !trigger.Contact.Matches(collider, sprayFlags))
                    continue;
                matches[trigger] = frame;
                if (newInterruption)
                    interruptions[trigger] = (frame, emission);
            }
        }

        #endregion
    }
}

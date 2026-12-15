using System;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Chooses the local dialogue that lets a contact rule consume items.</summary>
    [Serializable]
    public sealed class ContactDialogueGate
    {
        #region Fields

        [Header("Consumption Activation")]
        [Tooltip("Wait for the chosen dialogue before consuming an item. Matching contacts can show an Awaiting Orders line first.")]
        public bool Enabled;
        [Tooltip("Dialogue on this object that unlocks consumption for this spawn.")]
        public string DialogueName = string.Empty;
        [Tooltip("Index used by the dialogue menu to tell apart dialogues with the same name.")]
        public int Occurrence;
        [Tooltip("Optional dialogue entry that unlocks consumption before the dialogue ends.")]
        public DialogueStepReference Step = new DialogueStepReference();

        #endregion
        #region Methods
        #region Binding

        /// <summary>Finds the chosen dialogue by name and index on the object.</summary>
        /// <param name="owner">Object that owns the contact rule and dialogue.</param>
        /// <returns>The selected dialogue, or null when the choice no longer matches.</returns>
        internal ObjectDialogue Resolve(GameObject owner)
        {
            // Count only dialogues with the selected name.
            int occurrence = 0;
            foreach (ObjectDialogue dialogue in owner.GetComponents<ObjectDialogue>())
                if (dialogue.InteractionName == DialogueName && occurrence++ == Occurrence)
                    return dialogue;
            return null;
        }

        #endregion
        #endregion
    }
}

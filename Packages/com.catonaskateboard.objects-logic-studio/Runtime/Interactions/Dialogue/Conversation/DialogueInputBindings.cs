using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Validates dialogue controls and binds the buttons referenced by the chosen tree.</summary>
    internal static class DialogueInputBindings
    {
        #region Methods

        #region Validation

        /// <summary>Checks trees and actions before applying a dialogue card.</summary>
        /// <param name="destination">Object that supplies local interactions used by triggers.</param>
        /// <param name="settings">Dialogue trees and settings to check.</param>
        /// <param name="start">Default trigger button.</param>
        /// <param name="advance">Page advance button.</param>
        /// <param name="arrivalOnly">Whether Day Flow handles the first block's activation.</param>
        /// <param name="warning">First invalid setting or missing action.</param>
        /// <returns>True if every tree can run with these controls.</returns>
        internal static bool Validate(GameObject destination, DialogueSettings settings, InputActionReference start, InputActionReference advance,
            bool arrivalOnly, out string warning)
        {
            warning = "Dialogue needs Object Item, a complete tree and an advance Button.";
            if (destination.GetComponent<ObjectItem>() == null || settings == null
                || !settings.TryValidate(out warning, destination.GetComponent<ObjectAvailableOrders>()?.Settings, true, destination))
                return false;
            if (advance == null || advance.action is not { type: InputActionType.Button })
            {
                warning = "Assign an advance Button action.";
                return false;
            }
            if (start == null || start.action is not { type: InputActionType.Button })
                foreach (DialogueTree tree in Trees(settings))
                    foreach (DialogueNode block in tree.Nodes)
                    {
                        if (block.End || arrivalOnly && block.Id == tree.Start)
                            continue;
                        foreach (DialogueRow row in block.Entries)
                            if (row.Trigger.Type == DialogueTrigger.InputAction && row.Trigger.Action == null)
                            {
                                warning = "Assign a default start Button or an action on every Input Action trigger.";
                                return false;
                            }
                    }
            warning = string.Empty;
            return true;
        }

        /// <summary>Lists the trees to check on the object.</summary>
        /// <param name="settings">Default tree and enabled spawn rules.</param>
        /// <returns>The default tree followed by any spawn overrides.</returns>
        private static IEnumerable<DialogueTree> Trees(DialogueSettings settings)
        {
            yield return settings.Tree;
            if (settings.UseSpawnTrees)
                foreach (DialogueSpawnTree rule in settings.SpawnTrees)
                    yield return rule.Tree;
        }

        #endregion

        #region Bindings

        /// <summary>Binds every trigger button used by the tree selected for the current spawn.</summary>
        /// <param name="tree">Tree chosen by the dialogue card.</param>
        /// <param name="start">Default start button when a trigger supplies none.</param>
        /// <param name="router">Observer's input router.</param>
        /// <param name="buttons">Lookup to fill with this tree's buttons.</param>
        internal static void Bind(DialogueTree tree, InputActionReference start, InteractionInputRouter router,
            Dictionary<InputActionReference, InteractionButton> buttons)
        {
            foreach (DialogueNode block in tree.Nodes)
            {
                if (block.End)
                    continue;
                foreach (DialogueRow row in block.Entries)
                    if (row.Trigger.Type == DialogueTrigger.InputAction)
                    {
                        InputActionReference action = Resolve(row.Trigger, start);
                        if (action != null && !buttons.ContainsKey(action) && router.Bind(action) is InteractionButton button)
                            buttons.Add(action, button);
                    }
            }
        }

        /// <summary>Uses the trigger's button when set, or falls back to the card's Start Action.</summary>
        /// <param name="trigger">Input Action trigger.</param>
        /// <param name="start">Default Start Action on the card.</param>
        /// <returns>Reference used by the input router.</returns>
        internal static InputActionReference Resolve(DialogueTriggerPreset trigger, InputActionReference start)
        {
            return trigger.Action != null ? trigger.Action : start;
        }

        #endregion

        #endregion
    }
}

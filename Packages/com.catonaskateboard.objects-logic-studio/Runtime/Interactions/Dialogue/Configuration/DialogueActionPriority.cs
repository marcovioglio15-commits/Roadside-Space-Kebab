using System;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Actions that can get first use of a button shared with Dialogue.</summary>
    [Flags]
    public enum DialogueActionPriority
    {
        None = 0, Grab = 1, Drop = 2, Throw = 4, Container = 8, Dispenser = 16,
        TriggerAnimation = 32, Eject = 64, ModifyByContact = 128, Slice = 256,
        GravityGenerator = 512, SpraySauce = 1024, AssemblyProduct = 2048, Radio = 4096, All = 8191
    }

    /// <summary>Matches each input card to the actions that can go before Dialogue.</summary>
    internal static class DialogueActionRules
    {
        #region Methods
        #region Selection

        /// <summary>Checks whether the input card can try the shared press before Dialogue.</summary>
        /// <param name="feature">Interaction connected to the button.</param>
        /// <param name="allowed">Actions set to go first, or All for normal input routing.</param>
        /// <returns>True if the card is allowed to try the press.</returns>
        internal static bool Allows(ObjectInteraction feature, DialogueActionPriority allowed)
        {
            // An assembly product can handle Grab while the finished item is still on the station.
            DialogueActionPriority kind = feature switch
            {
                ObjectGrab => DialogueActionPriority.Grab,
                ObjectDrop => DialogueActionPriority.Drop,
                ObjectThrow => DialogueActionPriority.Throw,
                ObjectContainer => DialogueActionPriority.Container,
                ObjectDispenser => DialogueActionPriority.Dispenser,
                ObjectTriggerAnimation => DialogueActionPriority.TriggerAnimation,
                ObjectEject => DialogueActionPriority.Eject,
                ObjectContactModifier => DialogueActionPriority.ModifyByContact,
                ObjectSlice => DialogueActionPriority.Slice,
                ObjectGravityGenerator => DialogueActionPriority.GravityGenerator,
                ObjectSpraySauce => DialogueActionPriority.SpraySauce,
                ObjectAmbient { UsesInput: true } => DialogueActionPriority.Radio,
                ObjectAssemblyProduct product => DialogueActionPriority.AssemblyProduct
                    | (product.Pickup?.Grab != null ? DialogueActionPriority.Grab : DialogueActionPriority.None),
                _ => DialogueActionPriority.None
            };
            return (allowed & kind) != 0;
        }

        #endregion
        #endregion
    }
}

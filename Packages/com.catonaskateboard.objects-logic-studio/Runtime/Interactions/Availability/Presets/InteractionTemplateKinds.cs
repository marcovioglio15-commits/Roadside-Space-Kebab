namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Lists the interaction types available to preset and completion pickers.</summary>
    public enum InteractionTemplateKind { Hover, Grab, Drop, Throw, Dispenser, Container, Dialogue, Slice, Contact, Outline, Spawn, AssemblyStation, AssemblyProduct, Ambient, AvailableOrders, TriggerAnimation, Eject, ObjectDegradation, GravityGenerator, ElasticDeformation, DirtTrail, SpraySauce, Deathbox, PresenceCap, Knockback, TemporaryWeapon }

    /// <summary>Maps components to the interaction types stored by presets and local references.</summary>
    public static class InteractionTemplateKinds
    {
        #region Methods

        #region Mapping

        /// <summary>Gets the saved type for the supplied interaction.</summary>
        /// <param name="feature">Interaction to look up.</param>
        /// <returns>The preset type, or null when the component cannot be picked.</returns>
        public static InteractionTemplateKind? Of(ObjectInteraction feature)
        {
            // Keep unlock rules out of the list of selectable interactions.
            return feature switch
            {
                ObjectHover => InteractionTemplateKind.Hover,
                ObjectGrab => InteractionTemplateKind.Grab,
                ObjectDrop => InteractionTemplateKind.Drop,
                ObjectThrow => InteractionTemplateKind.Throw,
                ObjectDispenser => InteractionTemplateKind.Dispenser,
                ObjectContainer => InteractionTemplateKind.Container,
                ObjectDialogue => InteractionTemplateKind.Dialogue,
                ObjectSlice => InteractionTemplateKind.Slice,
                ObjectContactModifier => InteractionTemplateKind.Contact,
                ObjectAvailableOrders => InteractionTemplateKind.AvailableOrders,
                ObjectDegradation => InteractionTemplateKind.ObjectDegradation,
                ObjectGravityGenerator => InteractionTemplateKind.GravityGenerator,
                ObjectElasticDeformation => InteractionTemplateKind.ElasticDeformation,
                ObjectDirtTrail => InteractionTemplateKind.DirtTrail,
                ObjectDeathbox => InteractionTemplateKind.Deathbox,
                ObjectPresenceCap => InteractionTemplateKind.PresenceCap,
                ObjectKnockback => InteractionTemplateKind.Knockback,
                ObjectTemporaryWeapon => InteractionTemplateKind.TemporaryWeapon,
                ObjectSpraySauce => InteractionTemplateKind.SpraySauce,
                ObjectTriggerAnimation => InteractionTemplateKind.TriggerAnimation,
                ObjectEject => InteractionTemplateKind.Eject,
                ObjectAmbient => InteractionTemplateKind.Ambient,
                ObjectOutline => InteractionTemplateKind.Outline,
                ObjectSpawnManager => InteractionTemplateKind.Spawn,
                ObjectAssemblyStation => InteractionTemplateKind.AssemblyStation,
                ObjectAssemblyProduct => InteractionTemplateKind.AssemblyProduct,
                _ => null
            };
        }


        #endregion

        #endregion
    }
}

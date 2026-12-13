namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Defines how the input driver checks and runs a targeted command.</summary>
    public abstract class ObjectCommandInteraction : ObjectTargetedInteraction
    {
        #region Methods

        #region Execution

        /// <summary>Checks whether this command is ready to enter the input selection pass.</summary>
        /// <returns>True if the driver can consider this command for the press.</returns>
        internal abstract bool CanExecute();

        /// <summary>Runs this command after the driver checks the target's reach and visibility.</summary>
        /// <returns>True if the command used the press to perform an operation.</returns>
        internal abstract bool Execute();

        #endregion

        #endregion
    }
}

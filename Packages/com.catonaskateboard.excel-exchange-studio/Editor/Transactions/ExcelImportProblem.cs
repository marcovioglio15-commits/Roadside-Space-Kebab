using System;

namespace CatOnASkateboard.ExcelExchangeStudio.Editor
{
    /// <summary>Stops a failed list import and carries its cell error back to the preview.</summary>
    internal sealed class ExcelImportProblem : FormatException
    {
        #region Fields

        internal readonly ExcelPreviewRow Row;

        #endregion
        #region Methods

        /// <summary>Creates an import error with the affected cell and preset field.</summary>
        /// <param name="row">Error row to show in the import preview.</param>
        internal ExcelImportProblem(ExcelPreviewRow row) : base(row.Message)
        {
            Row = row;
        }

        #endregion
    }
}

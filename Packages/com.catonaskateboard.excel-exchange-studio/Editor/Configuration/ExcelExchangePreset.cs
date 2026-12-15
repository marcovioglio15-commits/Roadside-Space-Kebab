using System;
using UnityEngine;

namespace CatOnASkateboard.ExcelExchangeStudio.Editor
{
    /// <summary>Chooses whether a mapping runs on import, export, or both.</summary>
    public enum ExcelDirection { Both, Import, Export }
    /// <summary>Chooses a preset field, a parent key, or export-only text or formula.</summary>
    public enum ExcelMappingKind { Data = 0, ParentKey = 1, Literal = 3, Formula = 4 }
    /// <summary>Matches spreadsheet rows to list items by position or key.</summary>
    public enum ExcelMatchMode { Position, Key }
    /// <summary>Controls whether import updates, adds, or replaces list items.</summary>
    public enum ExcelCollectionPolicy { UpdateExisting, Merge, ReplaceCollection }
    /// <summary>Chooses where the import stops reading a list.</summary>
    public enum ExcelRowExtent { FirstBlankKey, LastRow, ExcelTable }

    /// <summary>Saves the workbook layout for one preset and settings section.</summary>
    public sealed class ExcelExchangePreset : ScriptableObject
    {
        #region Fields

        [Header("Target")]
        [Tooltip("Preset these mappings read from or write to.")]
        public ScriptableObject Target;
        [Tooltip("Settings section these mappings belong to.")]
        public string Scope = string.Empty;
        [Header("Workbook")]
        [Tooltip("Workbook to read on import.")]
        public string WorkbookPath = string.Empty;
        [Tooltip("Worksheet that contains all mapped cells.")]
        public string Worksheet = "Sheet1";
        [Tooltip("Optional export template. Unmapped cells keep their contents and formatting.")]
        public string TemplatePath = string.Empty;
        [Tooltip("Cap each exported column's width at this multiple of its shortest non-empty text.")]
        [Range(1f, 20f)]
        public float ColumnWidthRatio = 5f;
        [Tooltip("Read saved formula results. Recalculate and save the workbook first.")]
        public bool UseFormulaResults;
        [Header("Layout")]
        [Tooltip("Number of rows to display in Layout.")]
        [Range(1, 200)]
        public int Rows = 12;
        [Tooltip("Columns displayed in the mapping grid.")]
        [Range(1, 30)]
        public int Columns = 10;
        [Tooltip("Starting cells for preset fields, keys, or export values.")]
        public ExcelCellMapping[] Mappings = Array.Empty<ExcelCellMapping>();
        [Tooltip("How spreadsheet rows update or replace each list.")]
        public ExcelCollectionGroup[] Groups = Array.Empty<ExcelCollectionGroup>();

        #endregion
    }

    /// <summary>Connects one preset field or export value to a starting cell.</summary>
    [Serializable]
    public sealed class ExcelCellMapping
    {
        #region Fields

        [Header("Cell")]
        [Tooltip("First cell for this field, such as C2. List values continue below it.")]
        public string Cell = "A2";
        [Tooltip("Choose a preset field, a parent key, export text, or a formula.")]
        public ExcelMappingKind Kind;
        [Tooltip("Preset field to read or write for this mapping.")]
        public string Path = string.Empty;
        [Tooltip("List filled by this column. Leave empty to map one cell.")]
        public string Group = string.Empty;
        [Tooltip("Item indices to use when mapping one cell inside a list.")]
        public int[] Indices = Array.Empty<int>();
        [Tooltip("Use this cell for import, export or both.")]
        public ExcelDirection Direction;
        [Tooltip("Text or formula written when exporting.")]
        public string Text = string.Empty;
        [Tooltip("Keep the preset value if the imported cell is empty.")]
        public bool KeepEmpty;
        [Tooltip("Character between items stored in one cell. Quote items that contain it.")]
        public string Separator = ";";

        #endregion
    }

    /// <summary>Sets how the columns for one list find rows and update its items.</summary>
    [Serializable]
    public sealed class ExcelCollectionGroup
    {
        #region Fields

        [Header("Collection")]
        [Tooltip("Group name to choose on each column for this list.")]
        public string Name = "Rows";
        [Tooltip("Preset list updated by these columns.")]
        public string Path = string.Empty;
        [Tooltip("Match rows by position or by a key such as Name.")]
        public ExcelMatchMode Match;
        [Tooltip("Preset field used as the key when matching items by name or ID.")]
        public string KeyPath = "Name";
        [Tooltip("Update existing items, add new ones or replace the list.")]
        public ExcelCollectionPolicy Policy;
        [Tooltip("First cell to check for filled rows. Leave empty to use the key column or first mapped field.")]
        public string GuideCell = string.Empty;
        [Tooltip("Stop at a blank key, a fixed row, or the end of an Excel table.")]
        public ExcelRowExtent Extent;
        [Tooltip("Last row to import when Read Until is set to Last Row.")]
        [Range(2, 1000)]
        public int LastRow = 100;
        [Tooltip("Table to use when Read Until is set to Excel Table.")]
        public string TableName = string.Empty;

        #endregion
    }
}

using UnityEngine;

namespace CatOnASkateboard.ExcelExchangeStudio.Editor
{
    /// <summary>Keeps the layout grid's cells, buttons, and click areas aligned.</summary>
    internal readonly struct ExcelGridGeometry
    {
        #region Fields

        internal const float Gutter = 60f;
        internal const float Header = 44f;
        internal const float Gap = 18f;
        internal const float CellHeight = 68f;
        internal readonly float Width;
        /// <summary>Distance between neighboring cell columns.</summary>
        internal float ColumnStride => Width + Gap;
        /// <summary>Distance between neighboring cell rows.</summary>
        internal float RowStride => CellHeight + Gap;

        #endregion
        #region Methods
        #region Coordinates

        /// <summary>Sets the cell width used by all grid controls.</summary>
        /// <param name="width">Cell width in GUI points.</param>
        internal ExcelGridGeometry(float width)
        {
            Width = width;
        }

        /// <summary>Finds the area used to draw and select a cell.</summary>
        /// <param name="row">One-based row.</param>
        /// <param name="column">One-based column.</param>
        /// <returns>Cell rectangle inside the surrounding gaps.</returns>
        internal Rect Cell(int row, int column)
        {
            return new Rect(Gutter + (column - 1) * ColumnStride, Header + (row - 1) * RowStride, Width, CellHeight);
        }

        /// <summary>Finds the center of a gap for its insert button and context menu.</summary>
        /// <param name="row">Whether to measure a row gap.</param>
        /// <param name="before">One-based following row or column.</param>
        /// <returns>The gap's center coordinate.</returns>
        internal float Boundary(bool row, int before)
        {
            return (row ? Header : Gutter) + (before - 1) * (row ? RowStride : ColumnStride) - Gap * 0.5f;
        }

        #endregion
        #endregion
    }
}

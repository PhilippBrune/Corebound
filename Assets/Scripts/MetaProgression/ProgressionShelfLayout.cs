using System;
using System.Collections.Generic;

namespace Heartforge.MetaProgression
{
    // The Unlocks and Upgrades tabs as a shelf of cards (owner decision 2026-11-30). Rows become
    // grid cells in their own order; a row without a card face (an Upgrades weapon/tower name, the
    // "N owned" switch) is a full-width label line that starts a new grid line. The controller
    // moves the stick with Step and the presenter places the cells, so both read one grid.
    public static class ProgressionShelfLayout
    {
        // Across the list area beside the details column (1036 px of the 1800 px panel). Four since
        // 2026-11-30: with five the small card lines could not be read at 1280 x 720 (owner).
        public const int Columns = 4;

        public readonly struct Cell
        {
            public Cell(int line, int column, bool isCard)
            {
                Line = line;
                Column = column;
                IsCard = isCard;
            }

            public int Line { get; }

            public int Column { get; }

            public bool IsCard { get; }
        }

        public static Cell[] Layout(IReadOnlyList<bool> isCard, int columns)
        {
            var cells = new Cell[isCard.Count];
            var line = 0;
            var column = 0;

            for (var index = 0; index < cells.Length; index++)
            {
                if (isCard[index])
                {
                    if (column >= columns)
                    {
                        line++;
                        column = 0;
                    }

                    cells[index] = new Cell(line, column++, true);
                    continue;
                }

                if (column > 0)
                {
                    line++;
                }

                cells[index] = new Cell(line++, 0, false);
                column = 0;
            }

            return cells;
        }

        // dx: -1/+1 is the previous/next selectable cell in reading order. dy: -1/+1 is the nearest
        // selectable cell (by column) on the closest line above/below that has one; a label line
        // spans every column. -1 when there is nothing in that direction.
        public static int Step(Cell[] cells, IReadOnlyList<bool> selectable, int from, int dx, int dy)
        {
            if (cells == null || from < 0 || from >= cells.Length)
            {
                return -1;
            }

            if (dx != 0)
            {
                for (var index = from + dx; index >= 0 && index < cells.Length; index += dx)
                {
                    if (selectable[index])
                    {
                        return index;
                    }
                }

                return -1;
            }

            if (dy == 0)
            {
                return -1;
            }

            var lastLine = cells[cells.Length - 1].Line;

            for (var line = cells[from].Line + dy; line >= 0 && line <= lastLine; line += dy)
            {
                var best = -1;
                var bestDistance = int.MaxValue;

                for (var index = 0; index < cells.Length; index++)
                {
                    if (cells[index].Line != line || !selectable[index])
                    {
                        continue;
                    }

                    var distance = cells[index].IsCard ? Math.Abs(cells[index].Column - cells[from].Column) : 0;

                    if (distance < bestDistance)
                    {
                        bestDistance = distance;
                        best = index;
                    }
                }

                if (best >= 0)
                {
                    return best;
                }
            }

            return -1;
        }
    }
}

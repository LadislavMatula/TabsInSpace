using System;

namespace TabsInSpace
{
    internal readonly struct EditSpan
    {
        public EditSpan(int startColumn, int length)
        {
            StartColumn = startColumn;
            Length = length;
        }

        public int StartColumn { get; }
        public int Length { get; }
    }

    internal static class TabStopCalculator
    {
        public static bool TryGetBackspaceSpan(string lineText, int column, int tabSize, out EditSpan span)
        {
            span = default;
            if (tabSize <= 0 || column <= 0 || column > lineText.Length)
                return false;

            int runStart = column;
            while (runStart > 0 && lineText[runStart - 1] == ' ')
                runStart--;

            int spaceRun = column - runStart;
            if (spaceRun < 2)
                return false;

            // Only snap indentation runs (leading spaces or spaces after whitespace).
            if (runStart > 0 && !char.IsWhiteSpace(lineText[runStart - 1]))
                return false;

            int remainder = column % tabSize;
            int deleteCount = remainder == 0
                ? Math.Min(tabSize, spaceRun)
                : Math.Min(remainder, spaceRun);

            if (deleteCount <= 1)
                return false;

            span = new EditSpan(column - deleteCount, deleteCount);
            return true;
        }

        public static bool TryGetDeleteSpan(string lineText, int column, int tabSize, out EditSpan span)
        {
            span = default;
            if (tabSize <= 0 || column < 0 || column >= lineText.Length)
                return false;

            int runEnd = column;
            while (runEnd < lineText.Length && lineText[runEnd] == ' ')
                runEnd++;

            int spaceRun = runEnd - column;
            if (spaceRun < 2)
                return false;

            // Only snap indentation runs (leading spaces or spaces after whitespace).
            int runStart = column;
            while (runStart > 0 && lineText[runStart - 1] == ' ')
                runStart--;

            if (runStart > 0 && !char.IsWhiteSpace(lineText[runStart - 1]))
                return false;

            int nextStop = ((column / tabSize) + 1) * tabSize;
            int deleteCount = Math.Min(nextStop - column, spaceRun);

            if (deleteCount <= 1)
                return false;

            span = new EditSpan(column, deleteCount);
            return true;
        }

        public static bool TryGetMoveColumn(string lineText, int column, int tabSize, int direction, out int targetColumn)
        {
            targetColumn = column;
            if (tabSize <= 0 || direction == 0)
                return false;

            if (direction < 0)
            {
                if (column <= 0 || column > lineText.Length || lineText[column - 1] != ' ')
                    return false;

                int start = column;
                while (start > 0 && lineText[start - 1] == ' ')
                    start--;

                if (column - start < tabSize)
                    return false;

                int candidate = Math.Max(start, ((column - 1) / tabSize) * tabSize);
                if (candidate < column)
                {
                    targetColumn = candidate;
                    return true;
                }
                return false;
            }
            else
            {
                if (column < 0 || column >= lineText.Length || lineText[column] != ' ')
                    return false;

                int end = column;
                while (end < lineText.Length && lineText[end] == ' ')
                    end++;

                if (end - column < tabSize)
                    return false;

                int candidate = Math.Min(end, ((column / tabSize) + 1) * tabSize);
                if (candidate > column)
                {
                    targetColumn = candidate;
                    return true;
                }
                return false;
            }
        }
    }
}
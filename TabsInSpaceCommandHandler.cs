using System;
using System.Collections.Generic;
using System.ComponentModel.Composition;
using Microsoft.VisualStudio.Commanding;
using Microsoft.VisualStudio.Text;
using Microsoft.VisualStudio.Text.Editor;
using Microsoft.VisualStudio.Text.Editor.Commanding.Commands;
using Microsoft.VisualStudio.Text.Editor.OptionsExtensionMethods;
using Microsoft.VisualStudio.Text.Operations;
using Microsoft.VisualStudio.Utilities;

namespace TabsInSpace
{
    [Export(typeof(ICommandHandler))]
    [ContentType("text")]
    [Name(nameof(TabsInSpaceCommandHandler))]
    internal sealed class TabsInSpaceCommandHandler :
        ICommandHandler<BackspaceKeyCommandArgs>,
        ICommandHandler<DeleteKeyCommandArgs>,
        ICommandHandler<LeftKeyCommandArgs>,
        ICommandHandler<RightKeyCommandArgs>
    {
        private readonly IEditorOperationsFactoryService _opsFactory;

        [ImportingConstructor]
        public TabsInSpaceCommandHandler(IEditorOperationsFactoryService opsFactory)
        {
            _opsFactory = opsFactory;
        }

        public string DisplayName => "TabsInSpace";

        public CommandState GetCommandState(BackspaceKeyCommandArgs args) => CommandState.Available;
        public CommandState GetCommandState(DeleteKeyCommandArgs args) => CommandState.Available;
        public CommandState GetCommandState(LeftKeyCommandArgs args) => CommandState.Available;
        public CommandState GetCommandState(RightKeyCommandArgs args) => CommandState.Available;

        public bool ExecuteCommand(BackspaceKeyCommandArgs args, CommandExecutionContext context)
            => TryDeleteAcrossCarets(args.TextView, isForwardDelete: false);

        public bool ExecuteCommand(DeleteKeyCommandArgs args, CommandExecutionContext context)
            => TryDeleteAcrossCarets(args.TextView, isForwardDelete: true);

        public bool ExecuteCommand(LeftKeyCommandArgs args, CommandExecutionContext context)
            => TryMoveAcrossCarets(args.TextView, direction: -1);

        public bool ExecuteCommand(RightKeyCommandArgs args, CommandExecutionContext context)
            => TryMoveAcrossCarets(args.TextView, direction: +1);

        private static int GetTabSize(ITextView view) =>
            view.Options.IsConvertTabsToSpacesEnabled()
                ? Math.Max(1, view.Options.GetIndentSize())
                : Math.Max(1, view.Options.GetTabSize());

        private bool TryDeleteAcrossCarets(ITextView view, bool isForwardDelete)
        {
            var broker = view.GetMultiSelectionBroker();
            if (broker == null || !broker.AreSelectionsActive)
               return TryDeleteSingle(view, view.Caret.Position.BufferPosition, view.Selection.IsEmpty, isForwardDelete);

            // Skip if any selection is non-empty so standard selection deletion runs.
            foreach (var sel in broker.AllSelections)
            {
                if (!sel.IsEmpty)
                    return false;
            }

            int tabSize = GetTabSize(view);
            var snapshot = view.TextBuffer.CurrentSnapshot;
            var spansToDelete = new List<Span>();

            foreach (var sel in broker.AllSelections)
            {
                var pos = sel.ActivePoint.Position;
                var line = pos.GetContainingLine();
                int col = pos.Position - line.Start.Position;

                bool matched = isForwardDelete
                    ? TabStopCalculator.TryGetDeleteSpan(line.GetText(), col, tabSize, out var edit)
                    : TabStopCalculator.TryGetBackspaceSpan(line.GetText(), col, tabSize, out edit);

                if (!matched)
                    return false;

                spansToDelete.Add(new Span(line.Start.Position + edit.StartColumn, edit.Length));
            }

            // Sort descending so earlier edits don't shift later snapshot offsets.
            spansToDelete.Sort((a, b) => b.Start.CompareTo(a.Start));

            using (var edit = view.TextBuffer.CreateEdit())
            {
                foreach (var span in spansToDelete)
                    edit.Delete(span);
                edit.Apply();
            }

            return true;
        }

        private bool TryDeleteSingle(ITextView view, SnapshotPoint caret, bool selectionIsEmpty, bool isForwardDelete)
        {
            if (!selectionIsEmpty)
                return false;

            int tabSize = GetTabSize(view);
            var line = caret.GetContainingLine();
            int col = caret.Position - line.Start.Position;

            bool matched = isForwardDelete
                ? TabStopCalculator.TryGetDeleteSpan(line.GetText(), col, tabSize, out var editSpan)
                : TabStopCalculator.TryGetBackspaceSpan(line.GetText(), col, tabSize, out editSpan);

            if (!matched)
                return false;

            var span = new Span(line.Start.Position + editSpan.StartColumn, editSpan.Length);
            view.TextBuffer.Delete(span);

            return true;
        }

        private static bool TryMoveAcrossCarets(ITextView view, int direction)
        {
            var broker = view.GetMultiSelectionBroker();
            int tabSize = GetTabSize(view);

            if (broker != null && broker.AreSelectionsActive)
            {
                var newPositions = new List<SnapshotPoint>();
                foreach (var sel in broker.AllSelections)
                {
                    if (!sel.IsEmpty)
                        return false;

                    var pos = sel.ActivePoint.Position;
                    var line = pos.GetContainingLine();
                    int col = pos.Position - line.Start.Position;

                    if (!TabStopCalculator.TryGetMoveColumn(line.GetText(), col, tabSize, direction, out int targetCol))
                        return false;

                    newPositions.Add(new SnapshotPoint(line.Snapshot, line.Start.Position + targetCol));
                }

                // Apply primary caret first or update selections cleanly via broker.
                var first = new Selection(new VirtualSnapshotPoint(newPositions[0]));
                broker.SetSelection(first);
                for (int i = 1; i < newPositions.Count; i++)
                {
                    broker.AddSelection(new Selection(new VirtualSnapshotPoint(newPositions[i])));
                }
                return true;
            }

            if (!view.Selection.IsEmpty)
                return false;

            var caret = view.Caret.Position.BufferPosition;
            var currentLine = caret.GetContainingLine();
            int currentCol = caret.Position - currentLine.Start.Position;

            if (!TabStopCalculator.TryGetMoveColumn(currentLine.GetText(), currentCol, tabSize, direction, out int nextCol))
                return false;

            view.Caret.MoveTo(new SnapshotPoint(currentLine.Snapshot, currentLine.Start.Position + nextCol));
            return true;
        }
    }
}
using Microsoft.VisualStudio.Commanding;
using Microsoft.VisualStudio.Text;
using Microsoft.VisualStudio.Text.Editor;
using Microsoft.VisualStudio.Text.Editor.Commanding.Commands;
using Microsoft.VisualStudio.Text.Editor.OptionsExtensionMethods;
using Microsoft.VisualStudio.Text.Operations;
using Microsoft.VisualStudio.Utilities;
using System;
using System.ComponentModel.Composition;

[Export(typeof(ICommandHandler))]
[ContentType("text")]
[Name(nameof(TabsInSpaceCommandHandler))]
internal sealed class TabsInSpaceCommandHandler 
    : ICommandHandler<BackspaceKeyCommandArgs>
    , ICommandHandler<LeftKeyCommandArgs>
    , ICommandHandler<RightKeyCommandArgs>
    , ICommandHandler<DeleteKeyCommandArgs>
{
    private readonly IEditorOperationsFactoryService _opsFactory;

    [ImportingConstructor]
    public TabsInSpaceCommandHandler(IEditorOperationsFactoryService opsFactory)
    {
        _opsFactory = opsFactory;
    }
    public string DisplayName => "Tabs In Spaces";
    private static int GetIndentSize(ITextView view) =>
        view.Options.IsConvertTabsToSpacesEnabled()
            ? Math.Max(1, view.Options.GetIndentSize())
            : Math.Max(1, view.Options.GetTabSize());
    public CommandState GetCommandState(BackspaceKeyCommandArgs args) => CommandState.Available;
    public CommandState GetCommandState(LeftKeyCommandArgs args) => CommandState.Available;
    public CommandState GetCommandState(RightKeyCommandArgs args) => CommandState.Available;
    public CommandState GetCommandState(DeleteKeyCommandArgs args) => CommandState.Available;
    public bool ExecuteCommand(BackspaceKeyCommandArgs args, CommandExecutionContext context)
    {
        var view = args.TextView;
        if (!view.Selection.IsEmpty)
            return false; // let VS handle selection delete

        var caret = view.Caret.Position.BufferPosition;
        var line = caret.GetContainingLine();
        int startCol = caret.Position - line.Start.Position;
        int tabWidth = GetIndentSize(view);

        // Only snap leading indentation (or contiguous spaces immediately left of caret)
        int runStartCol = startCol;
        string text = line.GetText();
        while (runStartCol > 0 && text[runStartCol - 1] == ' ')
            runStartCol--;

        int spaceRun = startCol - runStartCol;
        if (spaceRun < 2)
            return false;

        int remainder = startCol % tabWidth;
        int deleteCount = remainder == 0
            ? Math.Min(tabWidth, spaceRun)
            : Math.Min(remainder, spaceRun);

        if (deleteCount <= 1)
            return false;

        using (ITextEdit edit = view.TextBuffer.CreateEdit())
        {
            var span = new Span(caret.Position - deleteCount, deleteCount);
            edit.Delete(span);
            edit.Apply();
        }

        return true; // handled
    }
    public bool ExecuteCommand(DeleteKeyCommandArgs args, CommandExecutionContext context)
    {
        var view = args.TextView;
        if (!view.Selection.IsEmpty)
            return false; // let VS handle selection delete

        var caret = view.Caret.Position.BufferPosition;
        var line = caret.GetContainingLine();
        int startCol = caret.Position - line.Start.Position;
        int tabWidth = GetIndentSize(view);

        // Only snap leading indentation (or contiguous spaces immediately left of caret)
        int runEndCol = startCol;
        string text = line.GetText();
        while (runEndCol < text.Length && text[runEndCol] == ' ')
            runEndCol++;

        int spaceRun = runEndCol - startCol;
        if (spaceRun < 2)
            return false;

        int remainder = startCol % tabWidth;
        int deleteCount = remainder == 0
            ? Math.Min(tabWidth, spaceRun)
            : Math.Min(remainder, spaceRun);

        if (deleteCount <= 1)
            return false;

        using (ITextEdit edit = view.TextBuffer.CreateEdit())
        {
            var span = new Span(caret.Position - deleteCount, deleteCount);
            edit.Delete(span);
            edit.Apply();
        }

        return true; // handled
    }
    public bool ExecuteCommand(LeftKeyCommandArgs args, CommandExecutionContext context)
        => MoveAcrossSpaces(args.TextView, direction: -1);
    public bool ExecuteCommand(RightKeyCommandArgs args, CommandExecutionContext context)
        => MoveAcrossSpaces(args.TextView, direction: +1); 
    private static bool MoveAcrossSpaces(ITextView view, int direction)
    {
        if (!view.Selection.IsEmpty)
            return false;

        var caret = view.Caret.Position.BufferPosition;
        var line = caret.GetContainingLine();
        int col = caret.Position - line.Start.Position;
        int tabWidth = GetIndentSize(view);
        string text = line.GetText();

        if (direction < 0 && col > 0 && text[col - 1] == ' ')
        {
            int start = col;
            while (start > 0 && text[start - 1] == ' ') start--;
            if (col - start >= tabWidth)
            {
                int targetCol = Math.Max(start, ((col - 1) / tabWidth) * tabWidth);
                if (targetCol < col)
                {
                    view.Caret.MoveTo(new SnapshotPoint(line.Snapshot, line.Start + targetCol));
                    return true;
                }
            }
        }
        else if (direction > 0 && col < line.Length && text[col] == ' ')
        {
            int end = col;
            while (end < line.Length && text[end] == ' ') end++;
            if (end - col >= tabWidth)
            {
                int targetCol = Math.Min(end, ((col / tabWidth) + 1) * tabWidth);
                if (targetCol > col)
                {
                    view.Caret.MoveTo(new SnapshotPoint(line.Snapshot, line.Start + targetCol));
                    return true;
                }
            }
        }

        return false;
    }
}
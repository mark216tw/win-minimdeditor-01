using VibeCode.MdEditor.Core.Models;

namespace VibeCode.MdEditor.Services;

public sealed record EditorContentChangedEventArgs(string DocumentId, string? Text);

public sealed record EditorSelectionChangedEventArgs(string DocumentId, int Line, int Column, int SelectionLength);

public sealed record EditorScrollEventArgs(
    string DocumentId,
    double Percent,
    double Line = 0,
    bool Restoring = false);

public interface IEditorHost
{
    event EventHandler<EditorContentChangedEventArgs>? ContentChanged;

    event EventHandler<EditorSelectionChangedEventArgs>? SelectionChanged;

    event EventHandler<EditorScrollEventArgs>? ScrollChanged;

    event EventHandler<string>? ShortcutRequested;

    event EventHandler<double>? FontSizeChanged;

    event EventHandler<EditorImagePasteEventArgs>? ImagePasted;

    event EventHandler<SearchResultSummary>? SearchResultChanged;

    bool IsReady { get; }

    Task InitializeAsync();

    Task SetContentAsync(string text, string documentId, double scrollLine = 0, double scrollPercent = 0);

    Task RestoreScrollAsync(string documentId, double scrollLine, double scrollPercent);

    Task SyncScrollAsync(string documentId, double scrollLine, double scrollPercent);

    Task GoToLineAsync(string documentId, int line);

    Task<string> GetContentAsync(string documentId);

    Task DisposeDocumentAsync(string documentId);

    Task InsertTextAsync(string documentId, string text);

    Task ToggleTaskLineAsync(string documentId, int line, bool isChecked);

    Task ExecuteCommandAsync(string command);

    Task SetThemeAsync(string theme);

    Task SetWordWrapAsync(bool enabled);

    Task SetFontFamilyAsync(string family);

    Task SetFontSizeAsync(double size);

    Task SetIncludeTextInChangeAsync(bool enabled);

    Task SetReadOnlyAsync(bool enabled);

    Task SearchAsync(SearchOptions options, string? replaceText = null, bool jumpToMatch = false);

    Task FindNextAsync();

    Task FindPreviousAsync();

    Task ReplaceNextAsync(string replaceText);

    Task ReplaceAllAsync(string replaceText);

    Task ClearSearchAsync();

    Task<string> GetSelectedTextAsync();

    Task FocusAsync();
}

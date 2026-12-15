using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;
using Microsoft.UI.Xaml;
using VibeCode.MdEditor.Core.Helpers;
using VibeCode.MdEditor.Core.Models;
using VibeCode.MdEditor.Models;
using VibeCode.MdEditor.Services;

namespace VibeCode.MdEditor.ViewModels;

public sealed partial class SearchViewModel : ObservableObject, IDisposable
{
    private readonly ILogger _logger;
    private IEditorHost? _editor;
    private IPreviewHost? _preview;
    private Func<EditorViewMode>? _getViewMode;
    private Func<string?>? _getActiveDocumentId;
    private Func<bool>? _isClosing;
    private CancellationTokenSource? _searchCancellation;
    private bool _disposed;

    public SearchViewModel(ILogger logger)
    {
        _logger = logger;
    }

    public event EventHandler<bool>? FocusRequested;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SearchBarVisibility))]
    [NotifyPropertyChangedFor(nameof(ReplaceRowVisibility))]
    public partial bool IsOpen { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ReplaceRowVisibility))]
    [NotifyPropertyChangedFor(nameof(ReplaceToggleGlyph))]
    public partial bool IsReplaceVisible { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(MatchText))]
    [NotifyPropertyChangedFor(nameof(CanReplace))]
    public partial string Query { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string ReplaceText { get; set; } = string.Empty;

    [ObservableProperty]
    public partial bool CaseSensitive { get; set; }

    [ObservableProperty]
    public partial bool WholeWord { get; set; }

    [ObservableProperty]
    public partial bool UseRegex { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(MatchText))]
    public partial int CurrentIndex { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(MatchText))]
    [NotifyPropertyChangedFor(nameof(HasMatches))]
    [NotifyPropertyChangedFor(nameof(CanReplace))]
    public partial int TotalCount { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(MatchText))]
    [NotifyPropertyChangedFor(nameof(HasMatches))]
    [NotifyPropertyChangedFor(nameof(CanReplace))]
    public partial bool IsRegexValid { get; set; } = true;

    public Visibility SearchBarVisibility => IsOpen ? Visibility.Visible : Visibility.Collapsed;

    public Visibility ReplaceRowVisibility => IsOpen && IsReplaceVisible ? Visibility.Visible : Visibility.Collapsed;

    public Visibility PreviewReplaceHintVisibility => CurrentViewMode == EditorViewMode.Preview ? Visibility.Visible : Visibility.Collapsed;

    public string ReplaceToggleGlyph => IsReplaceVisible ? "\uE70D" : "\uE76C";

    public bool HasMatches => IsRegexValid && TotalCount > 0;

    public bool IsReplaceInputEnabled => CurrentViewMode != EditorViewMode.Preview;

    public bool CanReplace => IsReplaceInputEnabled && HasMatches && !string.IsNullOrEmpty(Query);

    public string MatchText => SearchStatusFormatter.FormatMatchStatus(
        Query,
        CurrentIndex,
        TotalCount,
        IsRegexValid);

    private EditorViewMode CurrentViewMode => _getViewMode?.Invoke() ?? EditorViewMode.Split;

    private bool IsClosing => _isClosing?.Invoke() ?? false;

    public void Attach(
        IEditorHost editor,
        IPreviewHost preview,
        Func<EditorViewMode> getViewMode,
        Func<string?> getActiveDocumentId,
        Func<bool> isClosing)
    {
        if (_editor is not null)
        {
            _editor.SearchResultChanged -= OnEditorSearchResultChanged;
        }

        if (_preview is not null)
        {
            _preview.SearchResultChanged -= OnPreviewSearchResultChanged;
        }

        _editor = editor;
        _preview = preview;
        _getViewMode = getViewMode;
        _getActiveDocumentId = getActiveDocumentId;
        _isClosing = isClosing;

        _editor.SearchResultChanged += OnEditorSearchResultChanged;
        _preview.SearchResultChanged += OnPreviewSearchResultChanged;
    }

    public void NotifyViewModeChanged()
    {
        OnPropertyChanged(nameof(CanReplace));
        OnPropertyChanged(nameof(IsReplaceInputEnabled));
        OnPropertyChanged(nameof(PreviewReplaceHintVisibility));
    }

    public Task ReapplyIfOpenAsync(bool jumpToMatch = false)
    {
        return IsOpen ? ApplySearchAsync(jumpToMatch) : Task.CompletedTask;
    }

    [RelayCommand]
    public async Task OpenFindAsync()
    {
        if (IsClosing)
        {
            return;
        }

        IsOpen = true;
        var selected = await TryGetSelectedTextAsync();
        if (!string.IsNullOrEmpty(selected))
        {
            Query = selected;
        }
        else if (!string.IsNullOrEmpty(Query))
        {
            await ApplySearchAsync(jumpToMatch: false);
        }

        FocusRequested?.Invoke(this, false);
    }

    [RelayCommand]
    public async Task OpenReplaceAsync()
    {
        if (IsClosing)
        {
            return;
        }

        IsOpen = true;
        IsReplaceVisible = true;
        var selected = await TryGetSelectedTextAsync();
        if (!string.IsNullOrEmpty(selected))
        {
            Query = selected;
        }
        else if (!string.IsNullOrEmpty(Query))
        {
            await ApplySearchAsync(jumpToMatch: false);
        }

        FocusRequested?.Invoke(this, !string.IsNullOrEmpty(Query));
    }

    [RelayCommand]
    private void ToggleReplaceVisibility()
    {
        IsReplaceVisible = !IsReplaceVisible;
        if (IsReplaceVisible && IsOpen)
        {
            FocusRequested?.Invoke(this, !string.IsNullOrEmpty(Query));
        }
    }

    [RelayCommand]
    private void ToggleCaseSensitive()
    {
        CaseSensitive = !CaseSensitive;
    }

    [RelayCommand]
    private void ToggleWholeWord()
    {
        WholeWord = !WholeWord;
    }

    [RelayCommand]
    private void ToggleUseRegex()
    {
        UseRegex = !UseRegex;
    }

    [RelayCommand]
    public async Task CloseAsync()
    {
        if (!IsOpen)
        {
            return;
        }

        CancelPendingSearch();
        IsOpen = false;
        CurrentIndex = 0;
        TotalCount = 0;
        IsRegexValid = true;

        if (_editor is not null)
        {
            await _editor.ClearSearchAsync();
        }

        if (_preview is not null)
        {
            await _preview.ClearSearchAsync();
        }

        if (CurrentViewMode == EditorViewMode.Preview)
        {
            if (_preview is not null)
            {
                await _preview.FocusAsync();
            }
        }
        else if (_editor is not null)
        {
            await _editor.FocusAsync();
        }
    }

    [RelayCommand]
    public async Task FindNextAsync()
    {
        if (IsClosing)
        {
            return;
        }

        if (!IsOpen)
        {
            if (string.IsNullOrEmpty(Query))
            {
                await OpenFindAsync();
                return;
            }

            IsOpen = true;
            await ApplySearchAsync(jumpToMatch: true);
            return;
        }

        if (string.IsNullOrEmpty(Query))
        {
            FocusRequested?.Invoke(this, false);
            return;
        }

        if (CurrentViewMode == EditorViewMode.Preview)
        {
            if (_preview is not null)
            {
                await _preview.FindNextAsync();
            }
        }
        else if (_editor is not null)
        {
            await _editor.FindNextAsync();
        }
    }

    [RelayCommand]
    public async Task FindPreviousAsync()
    {
        if (IsClosing)
        {
            return;
        }

        if (!IsOpen)
        {
            if (string.IsNullOrEmpty(Query))
            {
                await OpenFindAsync();
                return;
            }

            IsOpen = true;
            await ApplySearchAsync(jumpToMatch: true);
            return;
        }

        if (string.IsNullOrEmpty(Query))
        {
            FocusRequested?.Invoke(this, false);
            return;
        }

        if (CurrentViewMode == EditorViewMode.Preview)
        {
            if (_preview is not null)
            {
                await _preview.FindPreviousAsync();
            }
        }
        else if (_editor is not null)
        {
            await _editor.FindPreviousAsync();
        }
    }

    [RelayCommand]
    public async Task ReplaceNextAsync()
    {
        if (IsClosing || !CanReplace || _editor is null)
        {
            return;
        }

        await _editor.ReplaceNextAsync(ReplaceText);
    }

    [RelayCommand]
    public async Task ReplaceAllAsync()
    {
        if (IsClosing || !CanReplace || _editor is null)
        {
            return;
        }

        await _editor.ReplaceAllAsync(ReplaceText);
    }

    partial void OnQueryChanged(string value)
    {
        if (IsOpen)
        {
            ScheduleSearch(jumpToMatch: true);
        }
    }

    partial void OnCaseSensitiveChanged(bool value)
    {
        if (IsOpen)
        {
            ScheduleSearch(jumpToMatch: false);
        }
    }

    partial void OnWholeWordChanged(bool value)
    {
        if (IsOpen)
        {
            ScheduleSearch(jumpToMatch: false);
        }
    }

    partial void OnUseRegexChanged(bool value)
    {
        if (IsOpen)
        {
            ScheduleSearch(jumpToMatch: false);
        }
    }

    partial void OnReplaceTextChanged(string value)
    {
        if (IsOpen && !string.IsNullOrEmpty(Query))
        {
            ScheduleSearch(jumpToMatch: false);
        }
    }

    private void CancelPendingSearch()
    {
        var previous = _searchCancellation;
        _searchCancellation = null;
        previous?.Cancel();
        previous?.Dispose();
    }

    private void ScheduleSearch(bool jumpToMatch)
    {
        CancelPendingSearch();

        if (string.IsNullOrEmpty(Query))
        {
            _ = ApplySearchAsync(jumpToMatch: false);
            return;
        }

        var cancellation = new CancellationTokenSource();
        _searchCancellation = cancellation;
        _ = RunSearchDebouncedAsync(jumpToMatch, cancellation.Token);
    }

    private async Task RunSearchDebouncedAsync(bool jumpToMatch, CancellationToken cancellationToken)
    {
        try
        {
            await Task.Delay(80, cancellationToken);
        }
        catch (TaskCanceledException)
        {
            return;
        }

        if (cancellationToken.IsCancellationRequested || !IsOpen)
        {
            return;
        }

        await ApplySearchAsync(jumpToMatch);
    }

    private async Task ApplySearchAsync(bool jumpToMatch)
    {
        var options = new SearchOptions(
            Query,
            CaseSensitive,
            WholeWord,
            UseRegex);

        if (string.IsNullOrEmpty(options.Query))
        {
            CurrentIndex = 0;
            TotalCount = 0;
            IsRegexValid = true;

            if (_editor is not null)
            {
                await _editor.ClearSearchAsync();
            }

            if (_preview is not null)
            {
                await _preview.ClearSearchAsync();
            }

            return;
        }

        var viewMode = CurrentViewMode;
        if (viewMode != EditorViewMode.Preview && _editor is not null)
        {
            await _editor.SearchAsync(options, ReplaceText, jumpToMatch);
        }

        if (viewMode != EditorViewMode.Edit && _preview is not null)
        {
            await _preview.SearchAsync(options, jumpToFirst: viewMode == EditorViewMode.Preview && jumpToMatch);
        }
    }

    private async Task<string> TryGetSelectedTextAsync()
    {
        try
        {
            var raw = CurrentViewMode == EditorViewMode.Preview
                ? (_preview is not null ? await _preview.GetSelectedTextAsync() : string.Empty)
                : (_editor is not null ? await _editor.GetSelectedTextAsync() : string.Empty);
            return SearchStatusFormatter.NormalizeInitialQuery(raw);
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "讀取選取文字失敗。");
            return string.Empty;
        }
    }

    private void OnEditorSearchResultChanged(object? sender, SearchResultSummary summary)
    {
        if (CurrentViewMode == EditorViewMode.Preview)
        {
            return;
        }

        ApplySearchResultSummary(summary);
    }

    private void OnPreviewSearchResultChanged(object? sender, SearchResultSummary summary)
    {
        if (CurrentViewMode != EditorViewMode.Preview)
        {
            return;
        }

        ApplySearchResultSummary(summary);
    }

    private void ApplySearchResultSummary(SearchResultSummary summary)
    {
        if (!IsOpen)
        {
            return;
        }

        var activeId = _getActiveDocumentId?.Invoke();
        if (!string.IsNullOrEmpty(activeId) &&
            !string.IsNullOrEmpty(summary.DocumentId) &&
            !string.Equals(activeId, summary.DocumentId, StringComparison.Ordinal))
        {
            return;
        }

        CurrentIndex = summary.CurrentIndex;
        TotalCount = summary.TotalCount;
        IsRegexValid = summary.IsValidRegex;
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        if (_editor is not null)
        {
            _editor.SearchResultChanged -= OnEditorSearchResultChanged;
        }

        if (_preview is not null)
        {
            _preview.SearchResultChanged -= OnPreviewSearchResultChanged;
        }

        CancelPendingSearch();
    }
}

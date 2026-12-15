using System.Text.Json;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.Web.WebView2.Core;
using VibeCode.MdEditor.Core.Models;
using VibeCode.MdEditor.Models;
using VibeCode.MdEditor.Services;

namespace VibeCode.MdEditor.Views;

public sealed partial class EditorHostView : UserControl, IEditorHost
{
    private readonly Dictionary<string, TaskCompletionSource<string>> _contentRequests = new();
    private readonly Dictionary<string, TaskCompletionSource<string>> _selectedTextRequests = new();
    private readonly Dictionary<string, TaskCompletionSource> _setContentRequests = new();
    private Task? _initializeTask;
    private TaskCompletionSource? _readySource;
    private string _theme = "light";
    private bool _wordWrap = true;
    private string _fontFamily = "Cascadia Mono";
    private double _fontSize = 14;
    private bool _includeTextInChange = true;
    private bool _readOnly;

    public EditorHostView()
    {
        InitializeComponent();
    }

    public event EventHandler<EditorContentChangedEventArgs>? ContentChanged;

    public event EventHandler<EditorSelectionChangedEventArgs>? SelectionChanged;

    public event EventHandler<EditorScrollEventArgs>? ScrollChanged;

    public event EventHandler<string>? ShortcutRequested;

    public event EventHandler<double>? FontSizeChanged;

    public event EventHandler<EditorImagePasteEventArgs>? ImagePasted;

    public event EventHandler<SearchResultSummary>? SearchResultChanged;

    public bool IsReady => _initializeTask is { IsCompletedSuccessfully: true };

    public Task InitializeAsync()
    {
        return _initializeTask ??= InitializeCoreAsync();
    }

    public async Task SetContentAsync(
        string text,
        string documentId,
        double scrollLine = 0,
        double scrollPercent = 0)
    {
        await InitializeAsync();
        var requestId = Guid.NewGuid().ToString("N");
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _setContentRequests[requestId] = completion;

        Post(new
        {
            type = "setContent",
            text,
            documentId,
            scrollLine,
            scrollPercent,
            id = requestId,
        });

        try
        {
            await completion.Task.WaitAsync(TimeSpan.FromSeconds(5));
        }
        finally
        {
            _setContentRequests.Remove(requestId);
        }
    }

    public async Task RestoreScrollAsync(string documentId, double scrollLine, double scrollPercent)
    {
        if (_initializeTask is null)
        {
            return;
        }

        await InitializeAsync();
        Post(new
        {
            type = "restoreScroll",
            documentId,
            scrollLine,
            scrollPercent,
        });
    }

    public Task SyncScrollAsync(string documentId, double scrollLine, double scrollPercent)
    {
        if (IsReady)
        {
            Post(new
            {
                type = "syncScroll",
                documentId,
                scrollLine,
                scrollPercent,
            });
        }

        return Task.CompletedTask;
    }

    public Task GoToLineAsync(string documentId, int line)
    {
        if (IsReady)
        {
            Post(new
            {
                type = "goToLine",
                documentId,
                line,
            });
        }

        return Task.CompletedTask;
    }

    public async Task<string> GetContentAsync(string documentId)
    {
        await InitializeAsync();

        var requestId = Guid.NewGuid().ToString("N");
        var completion = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        _contentRequests[requestId] = completion;

        Post(new
        {
            type = "getContent",
            id = requestId,
            documentId,
        });

        try
        {
            return await completion.Task.WaitAsync(TimeSpan.FromSeconds(5));
        }
        finally
        {
            _contentRequests.Remove(requestId);
        }
    }

    public async Task DisposeDocumentAsync(string documentId)
    {
        if (_initializeTask is null)
        {
            return;
        }

        await InitializeAsync();
        Post(new
        {
            type = "disposeDocument",
            documentId,
        });
    }

    public async Task InsertTextAsync(string documentId, string text)
    {
        await InitializeAsync();
        Post(new
        {
            type = "insertText",
            documentId,
            text,
        });
    }

    public async Task ToggleTaskLineAsync(string documentId, int line, bool isChecked)
    {
        await InitializeAsync();
        Post(new
        {
            type = "toggleTask",
            documentId,
            line,
            @checked = isChecked,
        });
    }

    public async Task ExecuteCommandAsync(string command)
    {
        await InitializeAsync();
        Post(new
        {
            type = "command",
            name = command,
        });
    }

    public Task SetThemeAsync(string theme)
    {
        _theme = AppThemeCatalog.FromWebTheme(theme).WebTheme;
        SetBackground(_theme);

        if (IsReady)
        {
            Post(new
            {
                type = "theme",
                theme = _theme,
            });
        }

        return Task.CompletedTask;
    }

    public Task SetWordWrapAsync(bool enabled)
    {
        _wordWrap = enabled;

        if (IsReady)
        {
            Post(new
            {
                type = "wordWrap",
                enabled,
            });
        }

        return Task.CompletedTask;
    }

    public Task SetFontSizeAsync(double size)
    {
        _fontSize = Math.Clamp(size, 10, 28);

        if (IsReady)
        {
            Post(new
            {
                type = "font",
                size = _fontSize,
            });
        }

        return Task.CompletedTask;
    }

    public Task SetFontFamilyAsync(string family)
    {
        _fontFamily = string.IsNullOrWhiteSpace(family) ? "Cascadia Mono" : family.Trim();

        if (IsReady)
        {
            Post(new
            {
                type = "fontFamily",
                family = _fontFamily,
            });
        }

        return Task.CompletedTask;
    }

    public Task SetIncludeTextInChangeAsync(bool enabled)
    {
        _includeTextInChange = enabled;

        if (IsReady)
        {
            Post(new
            {
                type = "changeMode",
                includeText = _includeTextInChange,
            });
        }

        return Task.CompletedTask;
    }

    public Task SetReadOnlyAsync(bool enabled)
    {
        _readOnly = enabled;
        if (IsReady)
        {
            Post(new
            {
                type = "readOnly",
                enabled,
            });
        }

        return Task.CompletedTask;
    }

    public async Task SearchAsync(SearchOptions options, string? replaceText = null, bool jumpToMatch = false)
    {
        if (!IsReady)
        {
            return;
        }

        Post(new
        {
            type = "search",
            query = options.Query,
            caseSensitive = options.CaseSensitive,
            wholeWord = options.WholeWord,
            regexp = options.UseRegex,
            replaceText = replaceText ?? string.Empty,
            jumpToMatch,
        });

        await Task.CompletedTask;
    }

    public Task FindNextAsync()
    {
        if (IsReady)
        {
            Post(new { type = "findNext" });
        }

        return Task.CompletedTask;
    }

    public Task FindPreviousAsync()
    {
        if (IsReady)
        {
            Post(new { type = "findPrevious" });
        }

        return Task.CompletedTask;
    }

    public Task ReplaceNextAsync(string replaceText)
    {
        if (IsReady)
        {
            Post(new
            {
                type = "replaceNext",
                replaceText,
            });
        }

        return Task.CompletedTask;
    }

    public Task ReplaceAllAsync(string replaceText)
    {
        if (IsReady)
        {
            Post(new
            {
                type = "replaceAll",
                replaceText,
            });
        }

        return Task.CompletedTask;
    }

    public Task ClearSearchAsync()
    {
        if (IsReady)
        {
            Post(new { type = "clearSearch" });
        }

        return Task.CompletedTask;
    }

    public async Task<string> GetSelectedTextAsync()
    {
        if (!IsReady)
        {
            return string.Empty;
        }

        var requestId = Guid.NewGuid().ToString("N");
        var completion = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        _selectedTextRequests[requestId] = completion;

        Post(new
        {
            type = "getSelectedText",
            id = requestId,
        });

        try
        {
            return await completion.Task.WaitAsync(TimeSpan.FromMilliseconds(500));
        }
        catch (TimeoutException)
        {
            return string.Empty;
        }
        finally
        {
            _selectedTextRequests.Remove(requestId);
        }
    }

    public async Task FocusAsync()
    {
        if (_initializeTask is { IsFaulted: true } or { IsCanceled: true })
        {
            return;
        }

        await InitializeAsync();
        WebView.Focus(FocusState.Programmatic);
        Post(new { type = "focus" });
    }

    public void Close()
    {
        if (WebView.CoreWebView2 is not null)
        {
            WebView.Close();
        }
    }

    private async Task InitializeCoreAsync()
    {
        try
        {
            _readySource = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            await WaitForLoadedAsync();
            var environment = await WebViewEnvironmentProvider.GetAsync()
                .WaitAsync(TimeSpan.FromSeconds(20));
            await WebView.EnsureCoreWebView2Async(environment).AsTask()
                .WaitAsync(TimeSpan.FromSeconds(20));

            var core = WebView.CoreWebView2;
            core.Settings.AreDevToolsEnabled = false;
            core.Settings.AreDefaultContextMenusEnabled = true;
            core.Settings.AreBrowserAcceleratorKeysEnabled = false;
            core.Settings.IsStatusBarEnabled = false;
            core.Settings.IsZoomControlEnabled = false;

            core.WebMessageReceived += OnWebMessageReceived;
            core.NavigationStarting += OnNavigationStarting;

            var assets = Path.Combine(AppContext.BaseDirectory, "Assets");
            core.SetVirtualHostNameToFolderMapping(
                "app.local",
                assets,
                CoreWebView2HostResourceAccessKind.Allow);

            SetBackground(_theme);
            WebView.Source = new Uri("https://app.local/Editor/editor.html");

            await _readySource.Task.WaitAsync(TimeSpan.FromSeconds(15));
            LoadingPanel.Visibility = Visibility.Collapsed;

            Post(new
            {
                type = "configure",
                theme = _theme,
                wordWrap = _wordWrap,
                fontFamily = _fontFamily,
                fontSize = _fontSize,
                includeText = _includeTextInChange,
                readOnly = _readOnly,
            });
        }
        catch (Exception ex)
        {
            ShowError(
                ex is TimeoutException
                    ? "WebView2 初始化逾時。使用者資料夾可能被其他程序鎖定，請關閉殘留的 msedgewebview2.exe 後再試。"
                    : "請確認已安裝 Microsoft Edge WebView2 Runtime，且應用程式 Assets 資料夾完整。\n\n" +
                      ex.Message);
            throw new InvalidOperationException("編輯器初始化失敗。", ex);
        }
    }

    private Task WaitForLoadedAsync()
    {
        if (IsLoaded)
        {
            return Task.CompletedTask;
        }

        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        RoutedEventHandler handler = null!;
        handler = (_, _) =>
        {
            Loaded -= handler;
            completion.TrySetResult();
        };

        Loaded += handler;
        return completion.Task;
    }

    private void OnNavigationStarting(CoreWebView2 sender, CoreWebView2NavigationStartingEventArgs args)
    {
        if (!args.Uri.StartsWith("https://app.local/", StringComparison.OrdinalIgnoreCase))
        {
            args.Cancel = true;
        }
    }

    private void OnWebMessageReceived(CoreWebView2 sender, CoreWebView2WebMessageReceivedEventArgs args)
    {
        try
        {
            using var document = JsonDocument.Parse(args.WebMessageAsJson);
            var root = document.RootElement;
            if (!root.TryGetProperty("type", out var typeProperty))
            {
                return;
            }

            switch (typeProperty.GetString())
            {
                case "ready":
                    _readySource?.TrySetResult();
                    break;

                case "change":
                    ContentChanged?.Invoke(this, new EditorContentChangedEventArgs(
                        GetString(root, "documentId"),
                        GetNullableString(root, "text")));
                    break;

                case "selection":
                    SelectionChanged?.Invoke(this, new EditorSelectionChangedEventArgs(
                        GetString(root, "documentId"),
                        GetInt32(root, "line"),
                        GetInt32(root, "column"),
                        GetInt32(root, "selectionLength")));
                    break;

                case "scroll":
                    ScrollChanged?.Invoke(this, new EditorScrollEventArgs(
                        GetString(root, "documentId"),
                        GetDouble(root, "percent"),
                        GetDouble(root, "line"),
                        GetBoolean(root, "restoring")));
                    break;

                case "pasteImage":
                    ImagePasted?.Invoke(this, new EditorImagePasteEventArgs(
                        GetString(root, "documentId"),
                        GetString(root, "mimeType"),
                        GetString(root, "base64"),
                        GetBoolean(root, "tooLarge")));
                    break;

                case "shortcut":
                    ShortcutRequested?.Invoke(this, GetString(root, "name"));
                    break;

                case "fontSize":
                    FontSizeChanged?.Invoke(this, GetDouble(root, "size"));
                    break;

                case "content":
                    {
                        var requestId = GetString(root, "id");
                        if (_contentRequests.TryGetValue(requestId, out var completion))
                        {
                            completion.TrySetResult(GetString(root, "text"));
                        }

                        break;
                    }

                case "contentSet":
                    {
                        var requestId = GetString(root, "id");
                        if (_setContentRequests.TryGetValue(requestId, out var completion))
                        {
                            completion.TrySetResult();
                        }

                        break;
                    }

                case "searchResult":
                    SearchResultChanged?.Invoke(this, new SearchResultSummary(
                        GetString(root, "documentId"),
                        GetInt32(root, "currentIndex"),
                        GetInt32(root, "totalCount"),
                        GetBoolean(root, "validRegex")));
                    break;

                case "selectedText":
                    {
                        var requestId = GetString(root, "id");
                        if (_selectedTextRequests.TryGetValue(requestId, out var completion))
                        {
                            completion.TrySetResult(GetString(root, "text"));
                        }

                        break;
                    }
            }
        }
        catch (JsonException ex)
        {
            ShowError("編輯器訊息格式錯誤。\n\n" + ex.Message);
        }
    }

    private void Post(object message)
    {
        var core = WebView.CoreWebView2;
        if (core is null)
        {
            return;
        }

        core.PostWebMessageAsJson(JsonSerializer.Serialize(message));
    }

    private void SetBackground(string theme)
    {
        WebView.DefaultBackgroundColor = AppThemeCatalog.FromWebTheme(theme).EditorBackground;
    }

    private void ShowError(string message)
    {
        LoadingPanel.Visibility = Visibility.Collapsed;
        ErrorText.Text = message;
        ErrorPanel.Visibility = Visibility.Visible;
    }

    private static string GetString(JsonElement element, string name)
    {
        return element.TryGetProperty(name, out var property) && property.ValueKind == JsonValueKind.String
            ? property.GetString() ?? string.Empty
            : string.Empty;
    }

    private static string? GetNullableString(JsonElement element, string name)
    {
        return element.TryGetProperty(name, out var property) && property.ValueKind == JsonValueKind.String
            ? property.GetString()
            : null;
    }

    private static int GetInt32(JsonElement element, string name)
    {
        return element.TryGetProperty(name, out var property) && property.TryGetInt32(out var value)
            ? value
            : 0;
    }

    private static double GetDouble(JsonElement element, string name)
    {
        return element.TryGetProperty(name, out var property) && property.TryGetDouble(out var value)
            ? value
            : 0;
    }

    private static bool GetBoolean(JsonElement element, string name)
    {
        return element.TryGetProperty(name, out var property) &&
               property.ValueKind is JsonValueKind.True or JsonValueKind.False &&
               property.GetBoolean();
    }
}

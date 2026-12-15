using System.Text.Json;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.Web.WebView2.Core;
using VibeCode.MdEditor.Core.Models;
using VibeCode.MdEditor.Models;
using VibeCode.MdEditor.Services;
using Windows.ApplicationModel.DataTransfer;

namespace VibeCode.MdEditor.Views;

public sealed partial class PreviewHostView : UserControl, IPreviewHost
{
    private (string Id, TaskCompletionSource Completion)? _pendingRender;
    private (string Id, TaskCompletionSource<string> Completion)? _pendingExportHtml;
    private readonly Dictionary<string, TaskCompletionSource<string>> _selectedTextRequests = new();
    private TaskCompletionSource? _pendingPrint;
    private Task? _initializeTask;
    private TaskCompletionSource? _readySource;
    private string _theme = "light";
    private double _fontSize = 15;
    private string? _documentFolder;

    public PreviewHostView()
    {
        InitializeComponent();
    }

    public event EventHandler<string>? LinkRequested;

    public event EventHandler<string>? ShortcutRequested;

    public event EventHandler<double>? FontSizeChanged;

    public event EventHandler<PreviewTaskToggledEventArgs>? TaskToggled;

    public event EventHandler<PreviewScrollEventArgs>? ScrollChanged;

    public event EventHandler<SearchResultSummary>? SearchResultChanged;

    public string? WebViewUserDataFolder { get; set; }

    public bool IsReady => _initializeTask is { IsCompletedSuccessfully: true };

    public Task InitializeAsync()
    {
        return _initializeTask ??= InitializeCoreAsync();
    }

    public Task SetDocumentFolderAsync(string? folder)
    {
        var normalized = string.IsNullOrWhiteSpace(folder) ? null : folder;
        if (string.Equals(_documentFolder, normalized, StringComparison.OrdinalIgnoreCase))
        {
            return Task.CompletedTask;
        }

        _documentFolder = normalized;

        if (_initializeTask is not null)
        {
            MapDocumentFolder();
        }

        return Task.CompletedTask;
    }

    public async Task RenderAsync(
        string html,
        string theme,
        string renderId,
        string documentId,
        double previewScrollLine = 0,
        double previewScrollPercent = 0)
    {
        await InitializeAsync();

        _theme = AppThemeCatalog.FromWebTheme(theme).WebTheme;
        SetBackground(_theme);
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var previous = _pendingRender;
        _pendingRender = (renderId, completion);
        previous?.Completion.TrySetResult();

        Post(new
        {
            type = "render",
            html,
            theme = _theme,
            id = renderId,
            documentId,
            previewScrollLine,
            previewScrollPercent,
        });

        try
        {
            await completion.Task.WaitAsync(TimeSpan.FromSeconds(60));
        }
        finally
        {
            if (_pendingRender?.Completion == completion)
            {
                _pendingRender = null;
            }
        }
    }

    public async Task<string> GetRenderedHtmlAsync()
    {
        await InitializeAsync();

        var id = Guid.NewGuid().ToString("N");
        var completion = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        var previous = _pendingExportHtml;
        _pendingExportHtml = (id, completion);
        previous?.Completion.TrySetCanceled();

        Post(new
        {
            type = "exportHtml",
            id,
        });

        try
        {
            return await completion.Task.WaitAsync(TimeSpan.FromSeconds(30));
        }
        finally
        {
            if (_pendingExportHtml?.Completion == completion)
            {
                _pendingExportHtml = null;
            }
        }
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

    public Task SetScrollPercentAsync(double percent, double line = 0, string? documentId = null)
    {
        if (IsReady)
        {
            Post(new
            {
                type = "scroll",
                percent,
                line,
                documentId,
            });
        }

        return Task.CompletedTask;
    }

    public Task SearchAsync(SearchOptions options, bool jumpToFirst = true)
    {
        if (IsReady)
        {
            Post(new
            {
                type = "search",
                query = options.Query,
                caseSensitive = options.CaseSensitive,
                wholeWord = options.WholeWord,
                regexp = options.UseRegex,
                jumpToFirst,
            });
        }

        return Task.CompletedTask;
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

    public Task FocusAsync()
    {
        if (IsReady)
        {
            WebView.Focus(FocusState.Programmatic);
            Post(new { type = "focus" });
        }

        return Task.CompletedTask;
    }

    public IDisposable BeginHiddenExportSession()
    {
        var previousVisibility = Visibility;
        if (previousVisibility != Visibility.Visible)
        {
            Visibility = Visibility.Visible;
        }

        return new HiddenExportSession(this, previousVisibility);
    }

    public void Close()
    {
        _pendingExportHtml?.Completion.TrySetCanceled();

        if (WebView.CoreWebView2 is not null)
        {
            WebView.Close();
        }
    }

    public async Task PrintToPdfAsync(string outputPath, string title)
    {
        await InitializeAsync();
        await PrepareForPrintAsync();

        var core = WebView.CoreWebView2;
        WebView.DefaultBackgroundColor = Windows.UI.Color.FromArgb(255, 255, 255, 255);
        var pdfTitle = string.IsNullOrWhiteSpace(title)
            ? Path.GetFileNameWithoutExtension(outputPath)
            : title;
        var titleUpdated = false;

        try
        {
            await core.ExecuteScriptAsync($"document.title = {JsonSerializer.Serialize(pdfTitle)};");
            titleUpdated = true;

            var settings = core.Environment.CreatePrintSettings();
            settings.PageWidth = 8.27;
            settings.PageHeight = 11.69;
            settings.MarginTop = 0.71;
            settings.MarginBottom = 0.63;
            settings.MarginLeft = 0.63;
            settings.MarginRight = 0.63;
            settings.ShouldPrintBackgrounds = true;
            settings.ShouldPrintHeaderAndFooter = false;
            settings.Orientation = CoreWebView2PrintOrientation.Portrait;

            var success = await core.PrintToPdfAsync(outputPath, settings);
            if (!success)
            {
                throw new InvalidOperationException("PDF 輸出失敗。");
            }
        }
        finally
        {
            if (titleUpdated)
            {
                await core.ExecuteScriptAsync($"document.title = {JsonSerializer.Serialize("預覽")};");
            }

            SetBackground(_theme);
        }
    }

    private async Task PrepareForPrintAsync()
    {
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _pendingPrint = completion;

        Post(new
        {
            type = "preparePrint",
            id = Guid.NewGuid().ToString("N"),
        });

        try
        {
            await completion.Task.WaitAsync(TimeSpan.FromSeconds(30));
        }
        finally
        {
            if (_pendingPrint == completion)
            {
                _pendingPrint = null;
            }
        }
    }

    private async Task InitializeCoreAsync()
    {
        try
        {
            _readySource = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            await WaitForLoadedAsync();
            var environment = await WebViewEnvironmentProvider.GetAsync(WebViewUserDataFolder)
                .WaitAsync(TimeSpan.FromSeconds(20));
            await WebView.EnsureCoreWebView2Async(environment).AsTask()
                .WaitAsync(TimeSpan.FromSeconds(20));

            var core = WebView.CoreWebView2;
            core.Settings.AreDevToolsEnabled = false;
            core.Settings.AreDefaultContextMenusEnabled = true;
            core.Settings.AreBrowserAcceleratorKeysEnabled = false;
            core.Settings.IsStatusBarEnabled = false;
            core.Settings.IsZoomControlEnabled = false;

            SetBackground(_theme);
            core.WebMessageReceived += OnWebMessageReceived;
            core.NavigationStarting += OnNavigationStarting;
            core.ContextMenuRequested += OnContextMenuRequested;

            var assets = Path.Combine(AppContext.BaseDirectory, "Assets");
            core.SetVirtualHostNameToFolderMapping(
                "app.local",
                assets,
                CoreWebView2HostResourceAccessKind.Allow);
            MapDocumentFolder(core);

            WebView.Source = new Uri("https://app.local/Preview/preview.html");
            await _readySource.Task.WaitAsync(TimeSpan.FromSeconds(15));
            LoadingPanel.Visibility = Visibility.Collapsed;
            Post(new
            {
                type = "configure",
                theme = _theme,
                fontSize = _fontSize,
            });
        }
        catch (Exception ex)
        {
            ShowError(
                ex is TimeoutException
                    ? "WebView2 初始化逾時。使用者資料夾可能被其他程序鎖定，請關閉殘留的 msedgewebview2.exe 後再試。"
                    : "請確認已安裝 Microsoft Edge WebView2 Runtime，且應用程式 Assets 資料夾完整。\n\n" +
                      ex.Message);
            throw new InvalidOperationException("預覽初始化失敗。", ex);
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

    private void MapDocumentFolder()
    {
        var core = WebView.CoreWebView2;
        if (core is not null)
        {
            MapDocumentFolder(core);
        }
    }

    private void MapDocumentFolder(CoreWebView2 core)
    {
        var folder = _documentFolder;
        if (string.IsNullOrWhiteSpace(folder) || !Directory.Exists(folder))
        {
            folder = Path.Combine(AppContext.BaseDirectory, "Assets", "Preview");
        }

        try
        {
            core.ClearVirtualHostNameToFolderMapping("doc.local");
        }
        catch (Exception)
        {
        }

        core.SetVirtualHostNameToFolderMapping(
            "doc.local",
            folder,
            CoreWebView2HostResourceAccessKind.Allow);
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

                case "rendered":
                    {
                        var id = GetString(root, "id");
                        var pending = _pendingRender;
                        if (pending is not null &&
                            string.Equals(pending.Value.Id, id, StringComparison.Ordinal))
                        {
                            pending.Value.Completion.TrySetResult();
                        }

                        break;
                    }

                case "exportHtml":
                    {
                        var id = GetString(root, "id");
                        var pending = _pendingExportHtml;
                        if (pending is not null &&
                            string.Equals(pending.Value.Id, id, StringComparison.Ordinal))
                        {
                            pending.Value.Completion.TrySetResult(GetString(root, "html"));
                        }

                        break;
                    }

                case "printReady":
                    _pendingPrint?.TrySetResult();
                    break;

                case "link":
                    LinkRequested?.Invoke(this, GetString(root, "href"));
                    break;

                case "shortcut":
                    ShortcutRequested?.Invoke(this, GetString(root, "name"));
                    break;

                case "fontSize":
                    FontSizeChanged?.Invoke(this, GetDouble(root, "size"));
                    break;

                case "scroll":
                    ScrollChanged?.Invoke(this, new PreviewScrollEventArgs(
                        GetString(root, "documentId"),
                        GetDouble(root, "percent"),
                        GetDouble(root, "line")));
                    break;

                case "toggleTask":
                    TaskToggled?.Invoke(this, new PreviewTaskToggledEventArgs(
                        GetString(root, "documentId"),
                        GetInt32(root, "line"),
                        GetBoolean(root, "checked")));
                    break;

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
            ShowError("預覽訊息格式錯誤。\n\n" + ex.Message);
        }
    }

    private async void OnContextMenuRequested(
        object? sender,
        CoreWebView2ContextMenuRequestedEventArgs args)
    {
        var deferral = args.GetDeferral();
        try
        {
            var core = WebView.CoreWebView2;
            if (core is null)
            {
                args.Handled = true;
                return;
            }

            var target = await ReadContextMenuTargetAsync(core, args.ContextMenuTarget);
            var environment = core.Environment;

            for (var index = args.MenuItems.Count - 1; index >= 0; index--)
            {
                args.MenuItems.RemoveAt(index);
            }

            if (!string.IsNullOrWhiteSpace(target.Selection))
            {
                var text = target.Selection;
                AddMenuItem(args, environment, "複製", () => CopyText(text));
            }

            AddMenuItem(
                args,
                environment,
                "全選",
                () => _ = core.ExecuteScriptAsync(
                    "(() => { const content = document.getElementById('content'); " +
                    "if (!content) return; const range = document.createRange(); " +
                    "range.selectNodeContents(content); const selection = window.getSelection(); " +
                    "if (!selection) return; selection.removeAllRanges(); selection.addRange(range); })();"));

            if (!string.IsNullOrWhiteSpace(target.Link))
            {
                var link = target.Link;
                AddSeparator(args, environment);
                AddMenuItem(args, environment, "複製連結網址", () => CopyText(link));
                AddMenuItem(args, environment, "開啟連結", () => LinkRequested?.Invoke(this, link));
            }

            if (!string.IsNullOrWhiteSpace(target.Image))
            {
                var image = target.Image;
                AddSeparator(args, environment);
                AddMenuItem(args, environment, "複製圖片網址", () => CopyText(image));
            }

            if (args.MenuItems.Count == 0)
            {
                args.Handled = true;
            }
        }
        catch (Exception)
        {
            args.Handled = true;
        }
        finally
        {
            deferral.Complete();
        }
    }

    private static async Task<ContextMenuTarget> ReadContextMenuTargetAsync(
        CoreWebView2 core,
        CoreWebView2ContextMenuTarget fallback)
    {
        try
        {
            var json = await core.ExecuteScriptAsync("window.__mdeditorContextTarget ?? null");
            if (!string.IsNullOrWhiteSpace(json) &&
                !string.Equals(json, "null", StringComparison.Ordinal))
            {
                using var document = JsonDocument.Parse(json);
                var root = document.RootElement;
                return new ContextMenuTarget(
                    GetNullableString(root, "selection"),
                    GetNullableString(root, "link"),
                    GetNullableString(root, "image"));
            }
        }
        catch (Exception)
        {
        }

        return new ContextMenuTarget(
            fallback.HasSelection ? fallback.SelectionText : null,
            fallback.HasLinkUri ? fallback.LinkUri : null,
            fallback.HasSourceUri ? fallback.SourceUri : null);
    }

    private static void AddMenuItem(
        CoreWebView2ContextMenuRequestedEventArgs args,
        CoreWebView2Environment environment,
        string label,
        Action action)
    {
        var item = environment.CreateContextMenuItem(
            label,
            null,
            CoreWebView2ContextMenuItemKind.Command);
        item.CustomItemSelected += (_, _) => action();
        args.MenuItems.Add(item);
    }

    private static void AddSeparator(
        CoreWebView2ContextMenuRequestedEventArgs args,
        CoreWebView2Environment environment)
    {
        args.MenuItems.Add(environment.CreateContextMenuItem(
            string.Empty,
            null,
            CoreWebView2ContextMenuItemKind.Separator));
    }

    private static void CopyText(string text)
    {
        try
        {
            var package = new DataPackage();
            package.SetText(text);
            Clipboard.SetContent(package);
        }
        catch (Exception)
        {
        }
    }

    private static string? GetNullableString(JsonElement element, string name)
    {
        return element.TryGetProperty(name, out var property) &&
               property.ValueKind == JsonValueKind.String
            ? property.GetString()
            : null;
    }

    private readonly record struct ContextMenuTarget(
        string? Selection,
        string? Link,
        string? Image);

    private sealed class HiddenExportSession(PreviewHostView owner, Visibility previousVisibility) : IDisposable
    {
        private bool _disposed;

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            owner.Visibility = previousVisibility;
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
        WebView.DefaultBackgroundColor = AppThemeCatalog.FromWebTheme(theme).PreviewBackground;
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

    private static double GetDouble(JsonElement element, string name)
    {
        return element.TryGetProperty(name, out var property) && property.TryGetDouble(out var value)
            ? value
            : 0;
    }

    private static int GetInt32(JsonElement element, string name)
    {
        return element.TryGetProperty(name, out var property) && property.TryGetInt32(out var value)
            ? value
            : 0;
    }

    private static bool GetBoolean(JsonElement element, string name)
    {
        return element.TryGetProperty(name, out var property) &&
               (property.ValueKind == JsonValueKind.True || property.ValueKind == JsonValueKind.False) &&
               property.GetBoolean();
    }
}

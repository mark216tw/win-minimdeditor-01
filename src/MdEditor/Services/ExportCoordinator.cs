using System.Diagnostics;
using VibeCode.MdEditor.Core.Services;
using VibeCode.MdEditor.Models;
using Windows.Storage;
using Windows.System;

namespace VibeCode.MdEditor.Services;

public sealed class ExportCoordinator : IDisposable
{
    private const int ExportBannerAutoHideMilliseconds = 6000;
    private const string NeutralExportTheme = "light";

    private readonly IMarkdownRenderer _markdownRenderer;
    private readonly IDocxExportService _docxExport;
    private readonly IHtmlExportService _htmlExport;
    private readonly IDialogService _dialogs;
    private readonly IUiDispatcher _dispatcher;

    private CancellationTokenSource? _bannerCancellation;
    private string? _lastExportPath;
    private bool _isExportingPdf;
    private bool _isExportingHtml;
    private bool _disposed;

    public ExportCoordinator(
        IMarkdownRenderer markdownRenderer,
        IDocxExportService docxExport,
        IHtmlExportService htmlExport,
        IDialogService dialogs,
        IUiDispatcher dispatcher)
    {
        _markdownRenderer = markdownRenderer;
        _docxExport = docxExport;
        _htmlExport = htmlExport;
        _dialogs = dialogs;
        _dispatcher = dispatcher;
    }

    public event EventHandler<ExportBannerState>? BannerChanged;

    public bool IsExporting => _isExportingPdf || _isExportingHtml;

    public async Task ExportPdfAsync(
        DocumentViewModel document,
        IPreviewHost exportPreview,
        Func<Task> flushEditorAsync,
        Func<double> getFontSize,
        Action<bool, string> setBusy,
        Action<string, string> showError)
    {
        if (_isExportingPdf || _isExportingHtml)
        {
            return;
        }

        _isExportingPdf = true;
        HideBanner();
        setBusy(true, "正在匯出 PDF...");

        try
        {
            await flushEditorAsync();

            var suggestedName = Path.GetFileNameWithoutExtension(document.Title);
            var path = await _dialogs.PickSaveFileAsync(suggestedName, "PDF 檔案", ".pdf");
            if (string.IsNullOrEmpty(path))
            {
                return;
            }

            var text = document.Text;
            var directory = string.IsNullOrEmpty(document.FileDirectory) ? null : document.FileDirectory;
            var html = await Task.Run(() => _markdownRenderer.Render(text, directory));

            using (exportPreview.BeginHiddenExportSession())
            {
                await exportPreview.SetDocumentFolderAsync(directory);
                await exportPreview.SetFontSizeAsync(getFontSize());
                await exportPreview.InitializeAsync();
                await exportPreview.RenderAsync(
                    html,
                    NeutralExportTheme,
                    Guid.NewGuid().ToString("N"),
                    $"export-{document.Id}");
                await exportPreview.PrintToPdfAsync(path, Path.GetFileNameWithoutExtension(path));
            }

            ShowSuccess("PDF", path);
        }
        catch (Exception ex)
        {
            showError("匯出 PDF 失敗", ex.Message);
        }
        finally
        {
            _isExportingPdf = false;
            setBusy(false, string.Empty);
        }
    }

    public async Task ExportWordAsync(
        DocumentViewModel document,
        Func<Task> flushEditorAsync,
        Action<bool, string> setBusy,
        Action<string, string> showError)
    {
        HideBanner();
        setBusy(true, "正在匯出 Word...");

        try
        {
            await flushEditorAsync();

            var suggestedName = Path.GetFileNameWithoutExtension(document.Title);
            var path = await _dialogs.PickSaveFileAsync(suggestedName, "Word 文件", ".docx");
            if (string.IsNullOrEmpty(path))
            {
                return;
            }

            await _docxExport.ExportAsync(
                document.Text,
                path,
                string.IsNullOrEmpty(document.FileDirectory) ? null : document.FileDirectory);
            ShowSuccess("Word", path);
        }
        catch (Exception ex)
        {
            showError("匯出 Word 失敗", ex.Message);
        }
        finally
        {
            setBusy(false, string.Empty);
        }
    }

    public async Task ExportHtmlAsync(
        DocumentViewModel document,
        IPreviewHost exportPreview,
        Func<Task> flushEditorAsync,
        Func<double> getFontSize,
        Action<bool, string> setBusy,
        Action<string, string> showError)
    {
        if (_isExportingHtml || _isExportingPdf)
        {
            return;
        }

        _isExportingHtml = true;
        HideBanner();
        setBusy(true, "正在匯出 HTML...");

        try
        {
            await flushEditorAsync();

            var suggestedName = Path.GetFileNameWithoutExtension(document.Title);
            var path = await _dialogs.PickSaveFileAsync(suggestedName, "HTML 檔案", ".html");
            if (string.IsNullOrEmpty(path))
            {
                return;
            }

            var text = document.Text;
            var directory = string.IsNullOrEmpty(document.FileDirectory) ? null : document.FileDirectory;
            var html = await Task.Run(() => _markdownRenderer.Render(text, directory));

            string contentHtml;
            using (exportPreview.BeginHiddenExportSession())
            {
                await exportPreview.SetDocumentFolderAsync(directory);
                await exportPreview.SetFontSizeAsync(getFontSize());
                await exportPreview.InitializeAsync();
                await exportPreview.RenderAsync(
                    html,
                    NeutralExportTheme,
                    Guid.NewGuid().ToString("N"),
                    $"export-{document.Id}");
                contentHtml = await exportPreview.GetRenderedHtmlAsync();
            }

            await _htmlExport.ExportAsync(
                contentHtml,
                document.Title,
                directory,
                path);

            ShowSuccess("HTML", path);
        }
        catch (Exception ex)
        {
            showError("匯出 HTML 失敗", ex.Message);
        }
        finally
        {
            _isExportingHtml = false;
            setBusy(false, string.Empty);
        }
    }

    public async Task OpenLastExportedFileAsync(Action<string, string> showError)
    {
        var path = _lastExportPath;
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
        {
            showError("無法開啟匯出檔案", "找不到匯出檔案。");
            return;
        }

        try
        {
            var file = await StorageFile.GetFileFromPathAsync(path);
            if (!await Launcher.LaunchFileAsync(file))
            {
                showError("無法開啟匯出檔案", "系統沒有可開啟此檔案的應用程式。");
            }
        }
        catch (Exception ex)
        {
            showError("無法開啟匯出檔案", ex.Message);
        }
    }

    public void RevealLastExportedFile(Action<string, string> showError)
    {
        var path = _lastExportPath;
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
        {
            showError("無法顯示匯出檔案", "找不到匯出檔案。");
            return;
        }

        try
        {
            Process.Start(new ProcessStartInfo("explorer.exe", $"/select,\"{path}\"")
            {
                UseShellExecute = true,
            });
        }
        catch (Exception ex)
        {
            showError("無法顯示匯出檔案", ex.Message);
        }
    }

    public void HideBanner()
    {
        CancelBannerTimer();
        BannerChanged?.Invoke(this, new ExportBannerState(false, string.Empty));
    }

    private void ShowSuccess(string format, string path)
    {
        _lastExportPath = path;
        var message = $"已匯出 {format}：{Path.GetFileName(path)}";
        BannerChanged?.Invoke(this, new ExportBannerState(true, message));
        ScheduleBannerAutoHide();
    }

    private void ScheduleBannerAutoHide()
    {
        CancelBannerTimer();
        var cancellation = new CancellationTokenSource();
        _bannerCancellation = cancellation;
        _ = HideBannerAfterDelayAsync(cancellation.Token);
    }

    private void CancelBannerTimer()
    {
        var previous = _bannerCancellation;
        _bannerCancellation = null;
        previous?.Cancel();
        previous?.Dispose();
    }

    private async Task HideBannerAfterDelayAsync(CancellationToken cancellationToken)
    {
        try
        {
            await Task.Delay(ExportBannerAutoHideMilliseconds, cancellationToken).ConfigureAwait(false);
            _dispatcher.TryEnqueue(() =>
            {
                if (!cancellationToken.IsCancellationRequested)
                {
                    BannerChanged?.Invoke(this, new ExportBannerState(false, string.Empty));
                }
            });
        }
        catch (OperationCanceledException)
        {
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        CancelBannerTimer();
    }
}

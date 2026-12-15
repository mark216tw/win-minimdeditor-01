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
        IDocxExportService docxExport,
        IHtmlExportService htmlExport,
        IDialogService dialogs,
        IUiDispatcher dispatcher)
    {
        _docxExport = docxExport;
        _htmlExport = htmlExport;
        _dialogs = dialogs;
        _dispatcher = dispatcher;
    }

    public event EventHandler<ExportBannerState>? BannerChanged;

    public bool IsExporting => _isExportingPdf || _isExportingHtml;

    public async Task ExportPdfAsync(
        DocumentViewModel document,
        IPreviewHost preview,
        Func<Task> flushEditorAsync,
        Action cancelPendingPreview,
        Func<EditorViewMode> getViewMode,
        Action<EditorViewMode> setViewMode,
        Func<DocumentViewModel, bool, string?, Task<bool>> renderPreviewNowAsync,
        Func<string> getCurrentWebTheme,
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

        var previousViewMode = getViewMode();
        var switchedViewMode = false;
        var themeOverridden = false;

        try
        {
            await flushEditorAsync();

            var suggestedName = Path.GetFileNameWithoutExtension(document.Title);
            var path = await _dialogs.PickSaveFileAsync(suggestedName, "PDF 檔案", ".pdf");
            if (string.IsNullOrEmpty(path))
            {
                return;
            }

            if (getViewMode() == EditorViewMode.Edit)
            {
                setViewMode(EditorViewMode.Preview);
                switchedViewMode = true;
            }

            await preview.InitializeAsync();
            cancelPendingPreview();

            themeOverridden = true;
            var rendered = await renderPreviewNowAsync(document, true, NeutralExportTheme);
            if (!rendered)
            {
                throw new InvalidOperationException("預覽尚未就緒，無法匯出 PDF。");
            }

            await preview.PrintToPdfAsync(path);
            ShowSuccess("PDF", path);
        }
        catch (Exception ex)
        {
            showError("匯出 PDF 失敗", ex.Message);
        }
        finally
        {
            if (themeOverridden)
            {
                try
                {
                    await preview.SetThemeAsync(getCurrentWebTheme());
                }
                catch (Exception)
                {
                }
            }

            if (switchedViewMode)
            {
                setViewMode(previousViewMode);
            }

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
        IPreviewHost preview,
        Func<Task> flushEditorAsync,
        Action cancelPendingPreview,
        Func<DocumentViewModel, bool, string?, Task<bool>> renderPreviewNowAsync,
        Func<string> getCurrentWebTheme,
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
        var themeOverridden = false;

        try
        {
            await flushEditorAsync();
            cancelPendingPreview();

            var suggestedName = Path.GetFileNameWithoutExtension(document.Title);
            var path = await _dialogs.PickSaveFileAsync(suggestedName, "HTML 檔案", ".html");
            if (string.IsNullOrEmpty(path))
            {
                return;
            }

            themeOverridden = true;
            var rendered = await renderPreviewNowAsync(document, true, NeutralExportTheme);
            if (!rendered)
            {
                throw new InvalidOperationException("預覽尚未就緒，無法匯出 HTML。");
            }

            var contentHtml = await preview.GetRenderedHtmlAsync();
            var directory = string.IsNullOrEmpty(document.FileDirectory) ? null : document.FileDirectory;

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
            if (themeOverridden)
            {
                try
                {
                    await preview.SetThemeAsync(getCurrentWebTheme());
                }
                catch (Exception)
                {
                }
            }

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

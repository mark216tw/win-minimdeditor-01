using Microsoft.Extensions.Logging;
using VibeCode.MdEditor.Core.Helpers;
using VibeCode.MdEditor.Core.Models;
using VibeCode.MdEditor.Core.Services;
using VibeCode.MdEditor.Models;

namespace VibeCode.MdEditor.Services;

public sealed class TranslationCoordinator : IDisposable
{
    private readonly IDocumentTranslationService _documentTranslation;
    private readonly ISettingsService _settings;
    private readonly IUiDispatcher _dispatcher;
    private readonly ILogger<TranslationCoordinator> _logger;

    private CancellationTokenSource? _cancellation;
    private bool _disposed;

    public TranslationCoordinator(
        IDocumentTranslationService documentTranslation,
        ISettingsService settings,
        IUiDispatcher dispatcher,
        ILogger<TranslationCoordinator> logger)
    {
        _documentTranslation = documentTranslation;
        _settings = settings;
        _dispatcher = dispatcher;
        _logger = logger;
    }

    public bool IsTranslating { get; private set; }

    public async Task TranslateAsync(
        DocumentViewModel document,
        Func<Task> flushEditorAsync,
        Action<bool> setTranslating,
        Action<bool, string> setBusy,
        Action<string> setStatus,
        Action<string, string> showError,
        Action requestPreferences,
        Func<DocumentViewModel, Task> openTranslatedDocumentAsync)
    {
        if (IsTranslating)
        {
            return;
        }

        var settings = _settings.Settings.Translation;

        try
        {
            if (!await _documentTranslation.IsConfiguredAsync(settings))
            {
                showError("無法翻譯", "請先在「偏好設定 → 翻譯」設定端點、模型與 API Key。");
                requestPreferences();
                return;
            }
        }
        catch (Exception ex)
        {
            showError("無法翻譯", ex.Message);
            return;
        }

        await flushEditorAsync();

        if (string.IsNullOrWhiteSpace(document.Text))
        {
            setStatus("目前文件沒有可翻譯的內容");
            return;
        }

        var cancellation = new CancellationTokenSource();
        _cancellation?.Cancel();
        _cancellation?.Dispose();
        _cancellation = cancellation;

        IsTranslating = true;
        setTranslating(true);
        setBusy(true, "正在準備翻譯...");

        try
        {
            var progress = new Progress<TranslationProgress>(value =>
            {
                _dispatcher.TryEnqueue(() =>
                {
                    if (!ReferenceEquals(_cancellation, cancellation))
                    {
                        return;
                    }

                    setBusy(true, $"正在翻譯...（{value.CompletedSegments}/{value.TotalSegments} 段）");
                });
            });

            var result = await _documentTranslation.TranslateMarkdownAsync(
                document.Text,
                settings,
                progress,
                cancellationToken: cancellation.Token);

            if (result.UnitCount == 0)
            {
                setStatus("文件中沒有可翻譯的文字");
                return;
            }

            var title = BuildTranslatedTitle(document.Title, settings.TargetLanguage);
            var translated = new DocumentViewModel(title)
            {
                Text = result.Text,
            };
            translated.RefreshDirtyState();

            await openTranslatedDocumentAsync(translated);
            setStatus($"已建立譯文：{title}");
        }
        catch (OperationCanceledException)
        {
            setStatus("已取消翻譯");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "整篇翻譯失敗。");
            showError("翻譯失敗", ex.Message);
        }
        finally
        {
            if (ReferenceEquals(_cancellation, cancellation))
            {
                _cancellation = null;
            }

            cancellation.Dispose();
            IsTranslating = false;
            setTranslating(false);
            setBusy(false, string.Empty);
        }
    }

    public void Cancel()
    {
        _cancellation?.Cancel();
    }

    public async Task<string?> TestSettingsAsync(
        string endpoint,
        string model,
        string sourceLanguage,
        string targetLanguage,
        string? apiKey)
    {
        var settings = new TranslationSettings
        {
            Endpoint = endpoint,
            Model = model,
            SourceLanguage = sourceLanguage,
            TargetLanguage = targetLanguage,
        };

        try
        {
            if (!await _documentTranslation.IsConfiguredAsync(settings, apiKey))
            {
                return "請先設定端點、模型與 API Key。";
            }

            var result = await _documentTranslation.TranslateMarkdownAsync(
                "Hello, world.",
                settings,
                apiKeyOverride: apiKey);

            return result.UnitCount == 0 ? "翻譯服務沒有處理任何內容。" : null;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "翻譯設定測試失敗。");
            return ex.Message;
        }
    }

    public static string BuildTranslatedTitle(string title, string targetLanguage)
    {
        var targetName = TranslationLanguageCatalog.GetDisplayName(targetLanguage);
        var extension = Path.GetExtension(title);
        var baseName = Path.GetFileNameWithoutExtension(title);
        if (string.IsNullOrWhiteSpace(baseName))
        {
            baseName = title;
        }

        return $"{baseName}（{targetName}）{extension}";
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _cancellation?.Cancel();
        _cancellation?.Dispose();
        _cancellation = null;
    }
}

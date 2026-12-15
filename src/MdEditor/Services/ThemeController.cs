using VibeCode.MdEditor.Core.Services;
using VibeCode.MdEditor.Models;
using Windows.UI.ViewManagement;

namespace VibeCode.MdEditor.Services;

public sealed class ThemeController
{
    private readonly ISettingsService _settings;
    private readonly UISettings _uiSettings = new();
    private IEditorHost? _editor;
    private IPreviewHost? _preview;
    private string _activeDisplayMode = "System";
    private string _activeThemeColor = "Sepia";

    public ThemeController(ISettingsService settings)
    {
        _settings = settings;
    }

    public event EventHandler<AppThemeDefinition>? ThemeChanged;

    public string CurrentWebTheme { get; private set; } = "light";

    public string CurrentDisplayMode => _settings.Settings.Theme;

    public string CurrentThemeColor => _settings.Settings.ThemeColor;

    public void AttachHosts(IEditorHost editor, IPreviewHost preview)
    {
        _editor = editor;
        _preview = preview;
    }

    public async Task ApplyAsync(string displayMode, string themeColor, bool save)
    {
        _activeDisplayMode = displayMode;
        _activeThemeColor = themeColor;

        var resolved = AppThemeCatalog.Resolve(
            displayMode,
            themeColor,
            IsSystemDark());

        CurrentWebTheme = resolved.WebTheme;
        ThemeChanged?.Invoke(this, resolved);

        if (_editor is not null)
        {
            await _editor.SetThemeAsync(resolved.WebTheme);
        }

        if (_preview is not null)
        {
            await _preview.SetThemeAsync(resolved.WebTheme);
        }

        if (save)
        {
            await _settings.SaveAsync();
        }
    }

    public Task PreviewAsync(string displayMode, string themeColor)
    {
        return ApplyAsync(displayMode, themeColor, save: false);
    }

    public async Task RefreshSystemThemeAsync()
    {
        if (!string.Equals(_activeDisplayMode, "System", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        await ApplyAsync(_activeDisplayMode, _activeThemeColor, save: false);
    }

    public bool IsSystemDark()
    {
        var background = _uiSettings.GetColorValue(UIColorType.Background);
        return (background.R + background.G + background.B) < 384;
    }
}

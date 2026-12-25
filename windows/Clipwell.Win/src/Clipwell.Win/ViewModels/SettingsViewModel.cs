using System.Net.Http;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Clipwell.Core.AI;
using Clipwell.Core.Pipeline;
using Clipwell.Core.Settings;
using Clipwell.Win.Services;

namespace Clipwell.Win.ViewModels;

public partial class SettingsViewModel : ObservableObject
{
    private readonly SettingsStore _settings;
    private readonly StartupService _startupService;
    private readonly ITextAIService _aiService;

    [ObservableProperty] private int _historyMaxCount;
    [ObservableProperty] private bool _monitoringPaused;
    [ObservableProperty] private bool _launchAtLoginEnabled;
    [ObservableProperty] private bool _dedupConsecutiveEnabled;
    [ObservableProperty] private bool _autoCloseDrawerEnabled;
    [ObservableProperty] private bool _autoPasteEnabled;
    [ObservableProperty] private string _ignoredAppListText = "";
    [ObservableProperty] private string _ignoredFileExtensionsText = "";
    [ObservableProperty] private string _drawerEdge = "right";
    [ObservableProperty] private double _drawerWidth = 420;
    [ObservableProperty] private string _hotkeyDisplayText = "";
    [ObservableProperty] private string _hotkeyStatusMessage = "";

    public IReadOnlyList<string> Languages => CopyTranslation.Languages;
    [ObservableProperty] private bool _translateOnCopy;
    [ObservableProperty] private bool _pasteTranslation;
    [ObservableProperty] private bool _reverseAutomatically;
    [ObservableProperty] private string _copySource = "";
    [ObservableProperty] private string _copyTarget = "";
    [ObservableProperty] private string _copyShortcut = "";
    [ObservableProperty] private string _pasteShortcut = "";

    [RelayCommand]
    private void SwapLanguages() => (CopySource, CopyTarget) = (CopyTarget, CopySource);

    // Pro / AI
    [ObservableProperty] private bool _proEnabled;
    [ObservableProperty] private bool _proAIEnabled;
    [ObservableProperty] private string _proAIBaseUrl = "";
    [ObservableProperty] private string _proAIApiKey = "";
    [ObservableProperty] private string _proAIModel = "";
    [ObservableProperty] private string _proTranslationTargetLanguage = "";
    [ObservableProperty] private string _proOcrLanguagesText = "";
    [ObservableProperty] private bool _autoOcrImagesEnabled;
    [ObservableProperty] private bool _proVocabularyEnabled;
    [ObservableProperty] private string _aiConnectionStatus = "";

    public SettingsViewModel(
        SettingsStore settings,
        StartupService startupService,
        HotkeyService hotkeyService,
        ITextAIService aiService)
    {
        _settings = settings;
        _startupService = startupService;
        _aiService = aiService;
        hotkeyService.RegistrationFailed += (_, hotkey) =>
            HotkeyStatusMessage = $"Hotkey {hotkey.DisplayText} is in use by another app.";
        settings.SettingsChanged += (_, _) => {
            TranslateOnCopy = settings.Current.TranslateOnCopy;
            PasteTranslation = settings.Current.PasteTranslation;
            MonitoringPaused = settings.Current.MonitoringPaused;
        };
        LoadFromSettings();
    }

    private void LoadFromSettings()
    {
        var current = _settings.Current;
        TranslateOnCopy = current.TranslateOnCopy;
        PasteTranslation = current.PasteTranslation;
        ReverseAutomatically = current.ReverseAutomatically;
        CopySource = current.CopySource;
        CopyTarget = current.CopyTarget;
        CopyShortcut = current.CopyTranslationHotkey.DisplayText;
        PasteShortcut = current.PasteTranslationHotkey.DisplayText;
        HistoryMaxCount = current.HistoryMaxCount;
        MonitoringPaused = current.MonitoringPaused;
        LaunchAtLoginEnabled = _startupService.IsEnabled;
        DedupConsecutiveEnabled = current.DedupConsecutiveEnabled;
        AutoCloseDrawerEnabled = current.AutoCloseDrawerEnabled;
        AutoPasteEnabled = current.AutoPasteEnabled;
        IgnoredAppListText = current.IgnoredAppListText;
        IgnoredFileExtensionsText = current.IgnoredFileExtensionsText;
        DrawerEdge = current.DrawerEdge;
        DrawerWidth = current.DrawerWidth;
        HotkeyDisplayText = current.ToggleDrawerHotkey.DisplayText;
        ProEnabled = current.ProEnabled;
        ProAIEnabled = current.ProAIEnabled;
        ProAIBaseUrl = current.ProAIBaseUrl;
        ProAIApiKey = current.ProAIApiKey;
        ProAIModel = current.ProAIModel;
        ProTranslationTargetLanguage = current.ProTranslationTargetLanguage;
        ProOcrLanguagesText = current.ProOcrLanguagesText;
        AutoOcrImagesEnabled = current.AutoOcrImagesEnabled;
        ProVocabularyEnabled = current.ProVocabularyEnabled;
    }

    public bool Save()
    {
        if (CopySource == CopyTarget || !Languages.Contains(CopySource) || !Languages.Contains(CopyTarget))
        {
            HotkeyStatusMessage = "Choose two different languages.";
            return false;
        }
        if (TranslateOnCopy && (!ProEnabled || !ProAIEnabled || !CopyTranslation.ValidEndpoint(ProAIBaseUrl) || string.IsNullOrWhiteSpace(ProAIModel)))
        {
            HotkeyStatusMessage = "Enable AI and set an HTTPS or local endpoint and model.";
            return false;
        }
        HotkeyStatusMessage = "";
        _settings.Update(settings =>
        {
            settings.HistoryMaxCount = Math.Max(1, HistoryMaxCount);
            settings.MonitoringPaused = MonitoringPaused;
            settings.TranslateOnCopy = TranslateOnCopy;
            settings.PasteTranslation = PasteTranslation;
            settings.ReverseAutomatically = ReverseAutomatically;
            settings.CopySource = CopySource;
            settings.CopyTarget = CopyTarget;
            settings.LaunchAtLoginEnabled = LaunchAtLoginEnabled;
            settings.DedupConsecutiveEnabled = DedupConsecutiveEnabled;
            settings.AutoCloseDrawerEnabled = AutoCloseDrawerEnabled;
            settings.AutoPasteEnabled = AutoPasteEnabled;
            settings.IgnoredAppListText = IgnoredAppListText;
            settings.IgnoredFileExtensionsText = IgnoredFileExtensionsText;
            settings.DrawerEdge = DrawerEdge;
            settings.DrawerWidth = DrawerWidth;
            settings.ProEnabled = ProEnabled;
            settings.ProAIEnabled = ProAIEnabled;
            settings.ProAIBaseUrl = ProAIBaseUrl;
            settings.ProAIApiKey = ProAIApiKey;
            settings.ProAIModel = ProAIModel;
            settings.ProTranslationTargetLanguage = ProTranslationTargetLanguage;
            settings.ProOcrLanguagesText = ProOcrLanguagesText;
            settings.AutoOcrImagesEnabled = AutoOcrImagesEnabled;
            settings.ProVocabularyEnabled = ProVocabularyEnabled;

            // Auto-OCR maps onto the post-capture pipeline's image-OCR stage, like on macOS.
            var ocrStage = settings.PostCapturePipelineStages
                .FirstOrDefault(stage => stage.PluginId == BuiltInPluginIds.ImageOcr);
            if (ocrStage is not null)
            {
                ocrStage.Enabled = AutoOcrImagesEnabled;
            }
        });
        _startupService.SetEnabled(LaunchAtLoginEnabled);
        return HotkeyStatusMessage == "";
    }

    [RelayCommand]
    private async Task TestAIConnection()
    {
        AiConnectionStatus = "Testing...";
        try
        {
            var service = new OpenAICompatibleTextAIService(
                () => new OpenAICompatibleConfig(ProAIBaseUrl, ProAIApiKey, ProAIModel));
            await service.ValidateConnectionAsync();
            AiConnectionStatus = "Connection OK";
        }
        catch (Exception ex) when (ex is TextAIException or HttpRequestException or TaskCanceledException)
        {
            AiConnectionStatus = ex.Message;
        }
    }

    public void SetHotkey(HotkeyDefinition hotkey, string slot)
    {
        var s = _settings.Current;
        if (CopyTranslation.IsReserved(hotkey) || hotkey == s.ScreenshotOcrHotkey ||
            (slot != "copy" && hotkey == s.CopyTranslationHotkey) ||
            (slot != "paste" && hotkey == s.PasteTranslationHotkey) ||
            (slot != "drawer" && hotkey == s.ToggleDrawerHotkey))
        {
            HotkeyStatusMessage = "Reserved or duplicate shortcut.";
            return;
        }
        HotkeyStatusMessage = "";
        if (slot == "copy") s.CopyTranslationHotkey = hotkey;
        else if (slot == "paste") s.PasteTranslationHotkey = hotkey;
        else s.ToggleDrawerHotkey = hotkey;
        CopyShortcut = s.CopyTranslationHotkey.DisplayText;
        PasteShortcut = s.PasteTranslationHotkey.DisplayText;
        HotkeyDisplayText = s.ToggleDrawerHotkey.DisplayText;
        var edited = (TranslateOnCopy, PasteTranslation, MonitoringPaused);
        _settings.Save();
        (TranslateOnCopy, PasteTranslation, MonitoringPaused) = edited;
    }
}

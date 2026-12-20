using System.Collections.ObjectModel;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Microsoft.Win32;
using Runnel.Helpers;
using Runnel.Models;
using Runnel.Services;

namespace Runnel;

public partial class MainWindow : Window
{
    private sealed class HistoryRowView
    {
        public required HistoryItem Item { get; init; }
        public string Title => Item.Title;
        public string FormatBadge => Item.FormatBadge;
        public string Subtitle
        {
            get
            {
                var parts = new List<string>();
                if (!string.IsNullOrWhiteSpace(Item.QualityLabel))
                    parts.Add(Item.QualityLabel);
                if (!string.IsNullOrWhiteSpace(Item.PlatformName))
                    parts.Add(Item.PlatformName);
                parts.Add(Item.GetLocalizedTimeLabel(Strings.IsTurkish));
                return string.Join(" · ", parts);
            }
        }
        public string ShowInFolderTooltip => Strings.ShowInFolder;
        public string OpenTooltip => Strings.Open;
        public string RemoveTooltip => Strings.RemoveFromHistoryTooltip;
    }

    private readonly YtDlpService _ytDlp = new();
    private readonly AppSettings _settings;
    private readonly List<HistoryItem> _historyItems;
    private readonly ObservableCollection<HistoryRowView> _historyRows = [];

    private VideoInfo? _currentVideo;
    private DownloadMode _selectedMode = DownloadMode.Video;
    private VideoContainer _selectedVideoContainer = VideoContainer.Mp4;
    private AudioContainer _selectedAudioContainer = AudioContainer.Mp3;
    private QualityOption? _selectedQuality;
    private string _lastDownloadedPath = string.Empty;
    private string _lastProgressStageKey = "preparing";
    private string _activeDownloadExtUpper = "MP4";

    private CancellationTokenSource? _fetchCts;
    private CancellationTokenSource? _downloadCts;
    private bool _isDownloading;
    private bool _isUpdatingUrlProgrammatically;

    private static readonly Geometry MoonIcon = Geometry.Parse("M21,12.79 A9,9 0 1 1 11.21,3 A7,7 0 0 0 21,12.79 Z");
    private static readonly Geometry SunIcon = Geometry.Parse(
        "M12,17 A5,5 0 1 0 12,7 A5,5 0 1 0 12,17 Z M12,1 L12,3 M12,21 L12,23 M4.22,4.22 L5.64,5.64 M18.36,18.36 L19.78,19.78 M1,12 L3,12 M21,12 L23,12 M4.22,19.78 L5.64,18.36 M18.36,5.64 L19.78,4.22");

    public MainWindow()
    {
        InitializeComponent();

        _settings = SettingsStore.Load();
        Strings.SetLanguage(_settings.Language);

        _historyItems = HistoryStore.Load();
        HistoryItemsControl.ItemsSource = _historyRows;

        UpdateMaxWindowHeight();
        ApplyTheme(_settings.IsDarkTheme, save: false);
        ApplyLocalization();
        UpdateFolderDisplays();
        SyncCookieRadios();
        RebuildHistoryView();

        DataObject.AddPastingHandler(UrlTextBox, OnUrlTextBoxPasting);

        SourceInitialized += (_, _) => WindowHelper.ApplyWindowChromeEffects(this, _settings.IsDarkTheme);
        Closed += (_, _) =>
        {
            CancelAndDispose(ref _fetchCts);
            CancelAndDispose(ref _downloadCts);
        };
    }

    // --- Window Bounds Safety ---

    private void UpdateMaxWindowHeight()
    {
        var workAreaHeight = SystemParameters.WorkArea.Height;
        MaxHeight = Math.Max(480, Math.Min(780, workAreaHeight - 48));
    }

    private void Window_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        if (!IsLoaded) return;
        UpdateMaxWindowHeight();

        var workArea = SystemParameters.WorkArea;
        if (Top + ActualHeight > workArea.Bottom - 12)
        {
            Top = Math.Max(workArea.Top + 12, workArea.Bottom - ActualHeight - 12);
        }
    }

    // --- Titlebar, Theme & Language Controls ---

    private void MinimizeBtn_Click(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;

    private void CloseBtn_Click(object sender, RoutedEventArgs e) => Close();

    private void ThemeToggleBtn_Click(object sender, RoutedEventArgs e) => ApplyTheme(!_settings.IsDarkTheme, save: true);

    private void LanguageToggleBtn_Click(object sender, RoutedEventArgs e)
    {
        var nextLang = Strings.IsTurkish ? "en" : "tr";
        _settings.Language = nextLang;
        SettingsStore.Save(_settings);

        Strings.SetLanguage(nextLang);
        ApplyLocalization();
    }

    private void SettingsToggleBtn_Click(object sender, RoutedEventArgs e)
    {
        if (SettingsPanel.Visibility == Visibility.Visible)
        {
            AnimationHelper.HideImmediate(SettingsPanel);
        }
        else
        {
            ToolLocator.Refresh();
            UpdateEngineStatus();
            AnimationHelper.ShowSmooth(SettingsPanel, slideOffsetY: -6, durationMs: 170);
        }
    }

    private void ApplyTheme(bool isDark, bool save)
    {
        _settings.IsDarkTheme = isDark;
        App.ApplyTheme(isDark);
        ThemeIconPath.Data = isDark ? SunIcon : MoonIcon;
        WindowHelper.ApplyWindowChromeEffects(this, isDark);

        if (save)
            SettingsStore.Save(_settings);
    }

    private void ApplyLocalization()
    {
        Title = Strings.AppTitle;
        AppTitleText.Text = Strings.AppTitle;

        LanguageToggleBtn.Content = Strings.IsTurkish ? "TR" : "EN";
        LanguageToggleBtn.ToolTip = Strings.LanguageTooltip;
        SettingsToggleBtn.ToolTip = Strings.SettingsTooltip;
        ThemeToggleBtn.ToolTip = Strings.ThemeTooltip;
        MinimizeBtn.ToolTip = Strings.MinimizeTooltip;
        CloseBtn.ToolTip = Strings.CloseTooltip;

        UrlPlaceholder.Text = Strings.UrlPlaceholder;
        PasteBtn.Content = Strings.Paste;
        FetchBtn.Content = Strings.Preview;
        ClearUrlBtn.ToolTip = Strings.ClearTooltip;

        EmptyTitleText.Text = Strings.EmptyTitle;
        EmptySubtitleText.Text = Strings.EmptySubtitle;
        ShortcutHintText.Text = Strings.ShortcutHint;

        LoadingLabelText.Text = Strings.LoadingMetadata;
        CancelFetchBtn.Content = Strings.Cancel;

        SettingsFolderTitleText.Text = Strings.SaveFolderTitle;
        SettingsChangeFolderBtn.Content = Strings.Change;
        CookiesTitleText.Text = Strings.CookiesTitle;
        CookiesSubtitleText.Text = Strings.CookiesSubtitle;
        CookieNoneRadio.Content = Strings.CookieOff;
        UpdateEngineStatus();

        OpenCookiesHintBtn.Content = Strings.OpenCookiesHint;
        ThumbnailContainer.ToolTip = Strings.OpenInBrowserTooltip;

        ModeTitleText.Text = Strings.ModeTitle;
        ModeSubtitleText.Text = Strings.ModeSubtitle;
        ModeVideoRadio.Content = Strings.ModeVideoTab;
        ModeAudioRadio.Content = Strings.ModeAudioTab;
        ContainerTitleText.Text = Strings.ContainerTitle;

        ChangeFolderInlineBtn.Content = Strings.Change;
        CancelDownloadBtn.Content = Strings.Cancel;

        CompletedTitleText.Text = Strings.DownloadComplete;
        RevealDownloadedBtn.Content = Strings.ShowInFolder;
        OpenDownloadedBtn.Content = Strings.Open;

        HistoryHeaderText.Text = Strings.HistoryTitle;
        ClearHistoryBtn.Content = Strings.ClearHistory;
        ClearHistoryBtn.ToolTip = Strings.ClearHistoryTooltip;

        UpdateQualitySectionLabels();
        if (_currentVideo is not null)
            RebuildQualityPills(preserveSelection: true);
        else
            UpdateDownloadButtonText();

        if (_isDownloading)
            ProgressStatusText.Text = ResolveStageText(_lastProgressStageKey, _activeDownloadExtUpper);

        RebuildHistoryView();
    }

    // --- Keyboard Shortcut (Global Ctrl+V) ---

    private void OnUrlTextBoxPasting(object sender, DataObjectPastingEventArgs e)
    {
        if (_isDownloading)
        {
            e.CancelCommand();
            return;
        }

        if (!e.SourceDataObject.GetDataPresent(DataFormats.UnicodeText, true))
            return;

        if (e.SourceDataObject.GetData(DataFormats.UnicodeText) is string pasted
            && UrlHelper.TryNormalizeHttpUrl(pasted, out var url, out _))
        {
            e.CancelCommand();
            SetUrlText(url);
            _ = FetchVideoAsync(url);
        }
    }

    private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.V && (Keyboard.Modifiers & ModifierKeys.Control) == ModifierKeys.Control)
        {
            if (_isDownloading)
            {
                e.Handled = true;
                return;
            }

            if (UrlTextBox.IsKeyboardFocused)
                return;

            e.Handled = true;
            PasteAndFetch();
        }
    }

    // --- URL Input Interactions ---

    private void UrlTextBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        bool hasText = !string.IsNullOrWhiteSpace(UrlTextBox.Text);
        UrlPlaceholder.Visibility = hasText ? Visibility.Collapsed : Visibility.Visible;
        ClearUrlBtn.Visibility = hasText ? Visibility.Visible : Visibility.Collapsed;
        PasteBtn.Visibility = hasText ? Visibility.Collapsed : Visibility.Visible;
        FetchBtn.Visibility = hasText ? Visibility.Visible : Visibility.Collapsed;

        if (!_isUpdatingUrlProgrammatically && hasText)
        {
            HideError();
        }
    }

    private async void UrlTextBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            e.Handled = true;
            await FetchFromCurrentInputAsync();
        }
        else if (e.Key == Key.Escape)
        {
            ClearUrl();
        }
    }

    private void UrlTextBox_GotFocus(object sender, RoutedEventArgs e)
    {
        UrlInputBorder.SetResourceReference(Border.BorderBrushProperty, "Accent");
    }

    private void UrlTextBox_LostFocus(object sender, RoutedEventArgs e)
    {
        UrlInputBorder.SetResourceReference(Border.BorderBrushProperty, "BorderStrong");
    }

    private void PasteBtn_Click(object sender, RoutedEventArgs e) => PasteAndFetch();

    private void ClearUrlBtn_Click(object sender, RoutedEventArgs e) => ClearUrl();

    private async void FetchBtn_Click(object sender, RoutedEventArgs e) => await FetchFromCurrentInputAsync();

    private void CancelFetchBtn_Click(object sender, RoutedEventArgs e)
    {
        CancelAndDispose(ref _fetchCts);
        AnimationHelper.HideImmediate(LoadingPanel);
        FetchBtn.IsEnabled = true;

        if (_currentVideo is null)
            AnimationHelper.ShowSmooth(EmptyStatePanel, slideOffsetY: 4, durationMs: 160);
        else
            AnimationHelper.ShowSmooth(PreviewCard, slideOffsetY: 4, durationMs: 160);
    }

    private async void PasteAndFetch()
    {
        if (_isDownloading)
        {
            ShowError(Strings.BusyDownloading, false);
            return;
        }

        try
        {
            if (!Clipboard.ContainsText())
                return;

            var raw = Clipboard.GetText();
            if (string.IsNullOrWhiteSpace(raw))
                return;

            var extracted = UrlHelper.ExtractUrl(raw);
            SetUrlText(string.IsNullOrEmpty(extracted) ? raw.Trim() : extracted);

            if (UrlHelper.TryNormalizeHttpUrl(UrlTextBox.Text, out var url, out _))
            {
                await FetchVideoAsync(url);
            }
            else
            {
                ShowError(Strings.InvalidClipboardUrl, false);
            }
        }
        catch { }
    }

    private async Task FetchFromCurrentInputAsync()
    {
        if (_isDownloading)
        {
            ShowError(Strings.BusyDownloading, false);
            return;
        }

        if (UrlHelper.TryNormalizeHttpUrl(UrlTextBox.Text, out var url, out _))
        {
            SetUrlText(url);
            await FetchVideoAsync(url);
        }
        else
        {
            ShowError(Strings.InvalidInputUrl, false);
        }
    }

    private void SetUrlText(string value)
    {
        _isUpdatingUrlProgrammatically = true;
        UrlTextBox.Text = value;
        UrlTextBox.CaretIndex = value.Length;
        _isUpdatingUrlProgrammatically = false;
    }

    private void ClearUrl()
    {
        if (_isDownloading) return;

        CancelAndDispose(ref _fetchCts);
        SetUrlText(string.Empty);
        _currentVideo = null;
        _selectedQuality = null;

        HideError();
        AnimationHelper.HideImmediate(LoadingPanel);
        AnimationHelper.HideImmediate(PreviewCard);
        AnimationHelper.HideImmediate(CompletedBanner);
        AnimationHelper.ShowSmooth(EmptyStatePanel, slideOffsetY: 4, durationMs: 170);
        UrlTextBox.Focus();
    }

    // --- Metadata & Preview Loading ---

    private async Task FetchVideoAsync(string url)
    {
        if (_isDownloading)
        {
            ShowError(Strings.BusyDownloading, false);
            return;
        }

        CancelAndDispose(ref _fetchCts);
        var cts = new CancellationTokenSource();
        _fetchCts = cts;
        var ct = cts.Token;

        HideError();
        AnimationHelper.HideImmediate(EmptyStatePanel);
        AnimationHelper.HideImmediate(PreviewCard);
        AnimationHelper.HideImmediate(CompletedBanner);
        AnimationHelper.ShowSmooth(LoadingPanel, slideOffsetY: 5, durationMs: 170);
        FetchBtn.IsEnabled = false;

        try
        {
            var info = await _ytDlp.FetchMetadataAsync(url, _settings.CookieBrowser, ct);
            ct.ThrowIfCancellationRequested();

            _currentVideo = info;
            PopulatePreview(info);

            AnimationHelper.HideImmediate(LoadingPanel);
            AnimationHelper.ShowSmooth(PreviewCard, slideOffsetY: 8, durationMs: 210);

            _ = LoadThumbnailAsync(info, ct);
        }
        catch (OperationCanceledException)
        {
            // Superseded or cancelled
        }
        catch (Exception ex)
        {
            if (!ReferenceEquals(_fetchCts, cts))
                return;

            AnimationHelper.HideImmediate(LoadingPanel);
            if (_currentVideo is null)
                AnimationHelper.ShowSmooth(EmptyStatePanel, slideOffsetY: 4, durationMs: 160);
            else
                AnimationHelper.ShowSmooth(PreviewCard, slideOffsetY: 4, durationMs: 160);

            bool cookieHint = ex.Message.Contains("çerez", StringComparison.OrdinalIgnoreCase)
                || ex.Message.Contains("oturum", StringComparison.OrdinalIgnoreCase)
                || ex.Message.Contains("cookie", StringComparison.OrdinalIgnoreCase)
                || ex.Message.Contains("sign-in", StringComparison.OrdinalIgnoreCase);
            ShowError(ex.Message, cookieHint);
        }
        finally
        {
            if (ReferenceEquals(_fetchCts, cts))
                FetchBtn.IsEnabled = true;
        }
    }

    private void PopulatePreview(VideoInfo info)
    {
        ThumbnailBrush.ImageSource = null;
        PlatformBadgeText.Text = info.PlatformName;
        VideoTitleText.Text = info.Title;
        VideoAuthorText.Text = string.IsNullOrWhiteSpace(info.Uploader)
            ? info.PlatformName
            : info.Uploader;

        if (!string.IsNullOrEmpty(info.FormattedDuration))
        {
            DurationText.Text = info.FormattedDuration;
            DurationBadge.Visibility = Visibility.Visible;
        }
        else
        {
            DurationBadge.Visibility = Visibility.Collapsed;
        }

        if (info.IsAudioOnlySource)
        {
            _selectedMode = DownloadMode.Audio;
            ModeAudioRadio.IsChecked = true;
            ModeVideoRadio.IsEnabled = false;
        }
        else
        {
            ModeVideoRadio.IsEnabled = true;
        }

        SyncContainerBars();
        UpdateQualitySectionLabels();
        RebuildQualityPills(preserveSelection: false);
    }

    private async Task LoadThumbnailAsync(VideoInfo info, CancellationToken ct)
    {
        try
        {
            var bmp = await ThumbnailLoader.LoadAsync(
                info.ThumbnailUrl,
                info.FallbackThumbnailUrls,
                info.SourceUrl,
                ct);

            if (bmp is not null && !ct.IsCancellationRequested && ReferenceEquals(_currentVideo, info))
            {
                ThumbnailBrush.ImageSource = bmp;
            }
        }
        catch { }
    }

    // --- Mode, Container & Quality Selection ---

    private void ModeRadio_Checked(object sender, RoutedEventArgs e)
    {
        if (!IsLoaded) return;

        _selectedMode = ModeAudioRadio.IsChecked == true ? DownloadMode.Audio : DownloadMode.Video;
        AnimationHelper.HideImmediate(CompletedBanner);

        SyncContainerBars();
        UpdateQualitySectionLabels();
        RebuildQualityPills(preserveSelection: false);
    }

    private void VideoContainer_Checked(object sender, RoutedEventArgs e)
    {
        if (!IsLoaded) return;
        if (sender is RadioButton { Tag: string tag })
        {
            _selectedVideoContainer = tag switch
            {
                "mkv" => VideoContainer.Mkv,
                "webm" => VideoContainer.Webm,
                "mov" => VideoContainer.Mov,
                _ => VideoContainer.Mp4
            };
            AnimationHelper.HideImmediate(CompletedBanner);
            UpdateDownloadButtonText();
        }
    }

    private void AudioContainer_Checked(object sender, RoutedEventArgs e)
    {
        if (!IsLoaded) return;
        if (sender is RadioButton { Tag: string tag })
        {
            _selectedAudioContainer = tag switch
            {
                "m4a" => AudioContainer.M4a,
                "wav" => AudioContainer.Wav,
                "flac" => AudioContainer.Flac,
                "opus" => AudioContainer.Opus,
                _ => AudioContainer.Mp3
            };
            AnimationHelper.HideImmediate(CompletedBanner);
            RebuildQualityPills(preserveSelection: false);
        }
    }

    private void SyncContainerBars()
    {
        bool isAudio = _selectedMode == DownloadMode.Audio;
        VideoContainerBar.Visibility = isAudio ? Visibility.Collapsed : Visibility.Visible;
        AudioContainerBar.Visibility = isAudio ? Visibility.Visible : Visibility.Collapsed;
    }

    private void UpdateQualitySectionLabels()
    {
        QualityHeaderText.Text = _selectedMode == DownloadMode.Audio
            ? Strings.AudioQualityHeader
            : Strings.ResolutionHeader;

        if (_selectedMode == DownloadMode.Audio
            && _currentVideo is not null
            && !string.IsNullOrWhiteSpace(_currentVideo.SourceAudioSummary))
        {
            SourceAudioInfoText.Text = Strings.SourceAudioLabel(_currentVideo.SourceAudioSummary);
            SourceAudioInfoText.Visibility = Visibility.Visible;
        }
        else
        {
            SourceAudioInfoText.Visibility = Visibility.Collapsed;
        }
    }

    private void RebuildQualityPills(bool preserveSelection)
    {
        var previousSelection = preserveSelection ? _selectedQuality : null;

        QualityOptionsPanel.Children.Clear();
        _selectedQuality = null;

        if (_currentVideo is null)
            return;

        var options = _selectedMode == DownloadMode.Audio
            ? YtDlpService.BuildAudioQualitiesForContainer(_currentVideo, _selectedAudioContainer)
            : _currentVideo.VideoQualities;

        int selectedIndex = 0;
        if (previousSelection is not null)
        {
            int idx = options.FindIndex(o =>
                o.Label == previousSelection.Label && o.IsOriginalAudio == previousSelection.IsOriginalAudio);
            if (idx >= 0)
                selectedIndex = idx;
        }

        for (int i = 0; i < options.Count; i++)
        {
            var opt = options[i];
            var stack = new StackPanel();

            var mainText = new TextBlock
            {
                Text = ResolveQualityPrimaryLabel(opt),
                FontSize = 13,
                FontWeight = FontWeights.SemiBold,
                Typography = { NumeralAlignment = FontNumeralAlignment.Tabular }
            };
            stack.Children.Add(mainText);

            var detailText = ResolveQualityDetail(opt);
            var subParts = new List<string>();
            if (!string.IsNullOrEmpty(detailText))
                subParts.Add(detailText);
            if (!string.IsNullOrEmpty(opt.FormattedSize))
                subParts.Add(opt.FormattedSize);

            if (subParts.Count > 0)
            {
                var subText = new TextBlock
                {
                    Text = string.Join(" · ", subParts),
                    FontFamily = (FontFamily)FindResource("AppSmallFont"),
                    FontSize = 11,
                    Opacity = 0.74,
                    Margin = new Thickness(0, 1.5, 0, 0),
                    Typography = { NumeralAlignment = FontNumeralAlignment.Tabular }
                };
                stack.Children.Add(subText);
            }

            bool isSelected = i == selectedIndex;
            var radio = new RadioButton
            {
                Style = (Style)FindResource("AppleQualityPill"),
                GroupName = "QualityChoice",
                Content = stack,
                Tag = opt,
                IsChecked = isSelected
            };

            radio.Checked += (_, _) =>
            {
                _selectedQuality = opt;
                UpdateDownloadButtonText();
            };

            if (isSelected)
                _selectedQuality = opt;

            QualityOptionsPanel.Children.Add(radio);
        }

        UpdateDownloadButtonText();
    }

    private static string ResolveQualityPrimaryLabel(QualityOption opt)
    {
        if (opt.IsOriginalAudio)
            return $"{Strings.QualityOriginal} ({opt.Label})";
        if (opt.IsLosslessAudio)
            return Strings.QualityLossless;
        if (opt.DetailKey == "best_video")
            return Strings.QualityBest;
        return opt.Label;
    }

    private static string ResolveQualityDetail(QualityOption opt)
    {
        if (!string.IsNullOrEmpty(opt.DetailRaw))
            return opt.DetailRaw;

        return opt.DetailKey switch
        {
            "original_fast" => Strings.QualityOriginalFast,
            "lossless_pcm" => Strings.QualityLosslessPcm,
            "lossless_flac" => Strings.QualityLosslessFlac,
            "highest" => Strings.QualityHighest,
            "high" => Strings.QualityHigh,
            "standard" => Strings.QualityStandard,
            "compact" => Strings.QualityCompact,
            "low" => Strings.QualityLow,
            "smallest" => Strings.QualitySmallest,
            "best_video" => Strings.QualityOriginalVideo,
            _ => string.Empty
        };
    }

    private string CurrentExtensionUpper =>
        YtDlpService.GetExtension(_selectedMode, _selectedVideoContainer, _selectedAudioContainer).ToUpperInvariant();

    private void UpdateDownloadButtonText()
    {
        string extUpper = CurrentExtensionUpper;
        if (_selectedQuality is not null)
        {
            string label = _selectedQuality.IsOriginalAudio
                ? Strings.QualityOriginal
                : _selectedQuality.IsLosslessAudio
                    ? Strings.QualityLossless
                    : (_selectedQuality.DetailKey == "best_video" ? Strings.QualityBest : _selectedQuality.Label);

            DownloadBtn.Content = Strings.DownloadButtonText(extUpper, label);
        }
        else
        {
            DownloadBtn.Content = Strings.DownloadDefault(extUpper);
        }
    }

    // --- Download Execution ---

    private async void DownloadBtn_Click(object sender, RoutedEventArgs e)
    {
        if (_currentVideo is null || _selectedQuality is null || _isDownloading)
            return;

        HideError();
        AnimationHelper.HideImmediate(CompletedBanner);

        _isDownloading = true;
        _lastProgressStageKey = "preparing";
        _activeDownloadExtUpper = CurrentExtensionUpper;
        SetDownloadUiState(true);

        CancelAndDispose(ref _downloadCts);
        var cts = new CancellationTokenSource();
        _downloadCts = cts;
        var ct = cts.Token;

        var video = _currentVideo;
        var mode = _selectedMode;
        var videoContainer = _selectedVideoContainer;
        var audioContainer = _selectedAudioContainer;
        var quality = _selectedQuality;
        var extUpper = _activeDownloadExtUpper;

        var progress = new Progress<DownloadProgressInfo>(info =>
        {
            if (!_isDownloading || ct.IsCancellationRequested)
                return;

            _lastProgressStageKey = info.StageKey;
            ProgressStatusText.Text = ResolveStageText(info.StageKey, extUpper);
            DownloadProgressBar.IsIndeterminate = info.IsIndeterminate;

            if (!info.IsIndeterminate)
                AnimationHelper.AnimateProgressValue(DownloadProgressBar, info.Percent, durationMs: 130);

            var metricParts = new List<string>();
            if (!info.IsIndeterminate && info.Percent > 0)
                metricParts.Add(Strings.IsTurkish ? $"%{info.Percent:0}" : $"{info.Percent:0}%");
            if (!string.IsNullOrEmpty(info.SpeedText))
                metricParts.Add(info.SpeedText);
            if (!string.IsNullOrEmpty(info.EtaRaw))
                metricParts.Add(Strings.EtaPrefix(info.EtaRaw));

            ProgressMetricsText.Text = string.Join(" · ", metricParts);
        });

        try
        {
            var result = await _ytDlp.DownloadAsync(
                video,
                mode,
                videoContainer,
                audioContainer,
                quality,
                _settings.DownloadDirectory,
                _settings.CookieBrowser,
                progress,
                ct);

            if (result.Success)
            {
                _lastDownloadedPath = result.FilePath;
                CompletedFileNameText.Text = string.IsNullOrEmpty(result.FilePath)
                    ? _settings.DownloadDirectory
                    : Path.GetFileName(result.FilePath);
                AnimationHelper.ShowSmooth(CompletedBanner, slideOffsetY: 5, durationMs: 190);

                AddToHistory(video, extUpper, quality, result.FilePath);
            }
            else
            {
                ShowError(result.ErrorMessage, result.RequiresCookiesHint);
            }
        }
        catch (OperationCanceledException)
        {
            // User cancelled cleanly
        }
        catch (Exception ex)
        {
            ShowError(ex.Message, false);
        }
        finally
        {
            _isDownloading = false;
            SetDownloadUiState(false);
            if (ReferenceEquals(_downloadCts, cts))
            {
                _downloadCts.Dispose();
                _downloadCts = null;
            }
        }
    }

    private void CancelDownloadBtn_Click(object sender, RoutedEventArgs e)
    {
        _downloadCts?.Cancel();
    }

    private void SetDownloadUiState(bool downloading)
    {
        if (downloading)
        {
            AnimationHelper.HideImmediate(DownloadBtn);
            AnimationHelper.ShowSmooth(ProgressPanel, slideOffsetY: 4, durationMs: 160);
            AnimationHelper.ResetProgressValue(DownloadProgressBar);
            DownloadProgressBar.IsIndeterminate = true;
            ProgressStatusText.Text = Strings.StagePreparing;
            ProgressMetricsText.Text = string.Empty;
        }
        else
        {
            AnimationHelper.HideImmediate(ProgressPanel);
            AnimationHelper.ShowSmooth(DownloadBtn, slideOffsetY: 3, durationMs: 150);
        }

        UrlTextBox.IsEnabled = !downloading;
        ClearUrlBtn.IsEnabled = !downloading;
        PasteBtn.IsEnabled = !downloading;
        FetchBtn.IsEnabled = !downloading;
        ChangeFolderInlineBtn.IsEnabled = !downloading;
        SettingsChangeFolderBtn.IsEnabled = !downloading;

        ModeVideoRadio.IsEnabled = !downloading && (_currentVideo is null || !_currentVideo.IsAudioOnlySource);
        ModeAudioRadio.IsEnabled = !downloading;
        VideoContainerBar.IsEnabled = !downloading;
        AudioContainerBar.IsEnabled = !downloading;
        QualityOptionsPanel.IsEnabled = !downloading;
    }

    private static string ResolveStageText(string stageKey, string extUpper) => stageKey switch
    {
        "starting" => Strings.StageStarting,
        "downloading" => Strings.StageDownloading,
        "converting_audio" => Strings.StageConvertingAudio(extUpper),
        "finalizing_audio" => Strings.StageFinalizingAudio(extUpper),
        "merging_video" => Strings.StageMergingVideo(extUpper),
        "metadata" => Strings.StageMetadata,
        "completed" => Strings.StageCompleted,
        _ => Strings.StagePreparing
    };

    // --- Persistent History & File Actions ---

    private void AddToHistory(VideoInfo video, string extUpper, QualityOption quality, string filePath)
    {
        var qualityLabel = quality.IsOriginalAudio
            ? Strings.QualityOriginal
            : quality.IsLosslessAudio
                ? Strings.QualityLossless
                : (quality.DetailKey == "best_video" ? Strings.QualityBest : quality.Label);

        var entry = new HistoryItem
        {
            Title = video.Title,
            PlatformName = video.PlatformName,
            FormatBadge = extUpper,
            QualityLabel = qualityLabel,
            FilePath = filePath,
            SourceUrl = video.SourceUrl,
            DownloadedAt = DateTime.Now
        };

        _historyItems.Insert(0, entry);
        if (_historyItems.Count > 100)
            _historyItems.RemoveRange(100, _historyItems.Count - 100);

        HistoryStore.Save(_historyItems);
        RebuildHistoryView(animateSection: HistorySection.Visibility != Visibility.Visible);
    }

    private void RebuildHistoryView(bool animateSection = false)
    {
        _historyRows.Clear();
        foreach (var item in _historyItems)
        {
            _historyRows.Add(new HistoryRowView { Item = item });
        }

        HistoryCountText.Text = _historyItems.Count > 0 ? $"({_historyItems.Count})" : string.Empty;

        if (_historyItems.Count == 0)
        {
            AnimationHelper.HideImmediate(HistorySection);
        }
        else if (animateSection)
        {
            AnimationHelper.ShowSmooth(HistorySection, slideOffsetY: 6, durationMs: 190);
        }
        else
        {
            HistorySection.Visibility = Visibility.Visible;
        }
    }

    private void HistoryRemoveBtn_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: HistoryItem item })
        {
            _historyItems.Remove(item);
            HistoryStore.Save(_historyItems);
            RebuildHistoryView();
        }
    }

    private void ClearHistoryBtn_Click(object sender, RoutedEventArgs e)
    {
        _historyItems.Clear();
        HistoryStore.Save(_historyItems);
        RebuildHistoryView();
    }

    private void RevealDownloadedBtn_Click(object sender, RoutedEventArgs e)
    {
        var path = string.IsNullOrEmpty(_lastDownloadedPath)
            ? _settings.DownloadDirectory
            : _lastDownloadedPath;
        WindowHelper.RevealInExplorer(path);
    }

    private void OpenDownloadedBtn_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrEmpty(_lastDownloadedPath) || !File.Exists(_lastDownloadedPath))
        {
            ShowError(Strings.FileMovedWarning, false);
            return;
        }
        WindowHelper.OpenFile(_lastDownloadedPath);
    }

    private void HistoryRevealBtn_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: HistoryItem item })
        {
            if (File.Exists(item.FilePath))
            {
                WindowHelper.RevealInExplorer(item.FilePath);
            }
            else
            {
                var dir = Path.GetDirectoryName(item.FilePath);
                if (!string.IsNullOrEmpty(dir) && Directory.Exists(dir))
                    WindowHelper.RevealInExplorer(dir);
                else
                    ShowError(Strings.FileMovedWarning, false);
            }
        }
    }

    private void HistoryOpenBtn_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: HistoryItem item })
        {
            if (!File.Exists(item.FilePath))
            {
                ShowError(Strings.FileMovedWarning, false);
                return;
            }
            WindowHelper.OpenFile(item.FilePath);
        }
    }

    private void Thumbnail_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (_currentVideo is not null)
            WindowHelper.OpenUrl(_currentVideo.SourceUrl);
    }

    // --- Folder & Settings ---

    private void ChooseFolderBtn_Click(object sender, RoutedEventArgs e)
    {
        if (_isDownloading) return;

        var dialog = new OpenFolderDialog
        {
            Title = Strings.SelectFolderDialogTitle,
            InitialDirectory = _settings.DownloadDirectory
        };

        if (dialog.ShowDialog(this) == true && !string.IsNullOrWhiteSpace(dialog.FolderName))
        {
            _settings.DownloadDirectory = dialog.FolderName;
            SettingsStore.Save(_settings);
            UpdateFolderDisplays();
        }
    }

    private void UpdateFolderDisplays()
    {
        SaveFolderText.Text = _settings.DownloadDirectory;
        SettingsFolderText.Text = _settings.DownloadDirectory;
    }

    private void SyncCookieRadios()
    {
        var browser = _settings.CookieBrowser.ToLowerInvariant();
        CookieNoneRadio.IsChecked = browser == "none";
        CookieChromeRadio.IsChecked = browser == "chrome";
        CookieEdgeRadio.IsChecked = browser == "edge";
        CookieFirefoxRadio.IsChecked = browser == "firefox";
        CookieBraveRadio.IsChecked = browser == "brave";
    }

    private void CookieRadio_Click(object sender, RoutedEventArgs e)
    {
        if (sender is RadioButton { Tag: string browser })
        {
            _settings.CookieBrowser = browser;
            SettingsStore.Save(_settings);
        }
    }

    private void UpdateEngineStatus()
    {
        var ytOk = !string.IsNullOrEmpty(ToolLocator.YtDlpPath);
        var ffOk = !string.IsNullOrEmpty(ToolLocator.FfmpegPath);

        if (ytOk && ffOk)
        {
            EngineStatusText.Text = Strings.EngineReady;
        }
        else
        {
            var missing = new List<string>();
            if (!ytOk) missing.Add("yt-dlp");
            if (!ffOk) missing.Add("FFmpeg");
            EngineStatusText.Text = Strings.EngineMissing(string.Join(", ", missing));
        }
    }

    // --- Error Banner ---

    private void ShowError(string message, bool showCookieHint)
    {
        ErrorMessageText.Text = message;
        OpenCookiesHintBtn.Visibility = showCookieHint ? Visibility.Visible : Visibility.Collapsed;
        AnimationHelper.ShowSmooth(ErrorBanner, slideOffsetY: -4, durationMs: 170);
    }

    private void HideError()
    {
        AnimationHelper.HideImmediate(ErrorBanner);
    }

    private void DismissErrorBtn_Click(object sender, RoutedEventArgs e) => HideError();

    private void OpenCookiesHintBtn_Click(object sender, RoutedEventArgs e)
    {
        AnimationHelper.ShowSmooth(SettingsPanel, slideOffsetY: -6, durationMs: 170);
    }

    // --- Helpers ---

    private static void CancelAndDispose(ref CancellationTokenSource? cts)
    {
        if (cts is null) return;
        try { cts.Cancel(); } catch { }
        try { cts.Dispose(); } catch { }
        cts = null;
    }
}

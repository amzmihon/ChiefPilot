using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using System.Diagnostics;
using System.Management;
using ChiefPilot.Services;

namespace ChiefPilot.Pages;

public sealed partial class SettingsPage : Page
{
    private bool _isLoading = true;
    private DispatcherTimer? _monitorTimer;
    private PerformanceCounter? _cpuCounter;
    private double _totalRamGB = 0;

    public SettingsPage()
    {
        this.InitializeComponent();
        Loaded += SettingsPage_Loaded;
        Unloaded += SettingsPage_Unloaded;
        
        // Initialize language ComboBox
        InitializeLanguageComboBox();
    }
    
    private void InitializeLanguageComboBox()
    {
        AppLanguageComboBox.Items.Clear();
        foreach (var language in LocalizationService.GetAllLanguages())
        {
            // Use plain string content - let Windows handle font fallback
            var item = new ComboBoxItem
            {
                Content = LocalizationService.GetNativeLanguageName(language),
                Tag = language.ToString()
            };
            AppLanguageComboBox.Items.Add(item);
        }
    }

    private void SettingsPage_Loaded(object sender, RoutedEventArgs e)
    {
        _isLoading = true;
        LoadSettings();
        _isLoading = false;
        
        // Sync LocalizationService with saved settings and update UI
        if (Enum.TryParse<AppLanguage>(App.SettingsService.AppLanguage, out var savedLanguage))
        {
            LocalizationService.Instance.CurrentLanguage = savedLanguage;
        }
        UpdateLocalizedText();
        
        // Start system monitor
        StartSystemMonitor();
    }
    
    
    private void SettingsPage_Unloaded(object sender, RoutedEventArgs e)
    {
        StopSystemMonitor();
    }
    
    private void StartSystemMonitor()
    {
        try
        {
            _cpuCounter = new PerformanceCounter("Processor", "% Processor Time", "_Total");
            _cpuCounter.NextValue(); // First call returns 0, need to prime it
            
            // Get total RAM once
            _totalRamGB = GetTotalPhysicalMemoryGB();
        }
        catch { }
        
        _monitorTimer = new DispatcherTimer();
        _monitorTimer.Interval = TimeSpan.FromSeconds(1);
        _monitorTimer.Tick += MonitorTimer_Tick;
        _monitorTimer.Start();
        
        // Initial update
        UpdateSystemMonitor();
    }
    
    private void StopSystemMonitor()
    {
        _monitorTimer?.Stop();
        _monitorTimer = null;
        _cpuCounter?.Dispose();
        _cpuCounter = null;
    }
    
    private void MonitorTimer_Tick(object? sender, object e)
    {
        UpdateSystemMonitor();
    }
    
    private double GetTotalPhysicalMemoryGB()
    {
        try
        {
            using var searcher = new ManagementObjectSearcher("SELECT TotalVisibleMemorySize FROM Win32_OperatingSystem");
            foreach (var obj in searcher.Get())
            {
                var totalKB = Convert.ToDouble(obj["TotalVisibleMemorySize"]);
                return totalKB / (1024.0 * 1024.0);
            }
        }
        catch { }
        return 0;
    }
    
    private double GetAvailableMemoryGB()
    {
        try
        {
            using var searcher = new ManagementObjectSearcher("SELECT FreePhysicalMemory FROM Win32_OperatingSystem");
            foreach (var obj in searcher.Get())
            {
                var freeKB = Convert.ToDouble(obj["FreePhysicalMemory"]);
                return freeKB / (1024.0 * 1024.0);
            }
        }
        catch { }
        return 0;
    }
    
    private void UpdateSystemMonitor()
    {
        try
        {
            // CPU Usage
            if (_cpuCounter != null)
            {
                var cpuUsage = _cpuCounter.NextValue();
                CpuUsageText.Text = $"{cpuUsage:F0}%";
            }
            
            // RAM Usage
            var availRamGB = GetAvailableMemoryGB();
            var usedRamGB = _totalRamGB - availRamGB;
            
            RamUsageText.Text = $"{usedRamGB:F1} GB";
            RamTotalText.Text = $"/ {_totalRamGB:F0} GB";
            
            // GPU info (basic - just show type)
            GpuText.Text = "iGPU";
            PowerText.Text = "--W";
        }
        catch
        {
            // Silently handle errors
        }
    }

    private void LoadSettings()
    {
        var s = App.SettingsService;
        
        // Basic Settings
        BotNameTextBox.Text = s.BotName;
        UserNameTextBox.Text = s.UserName;
        SystemPromptTextBox.Text = s.SystemPrompt;
        SetComboBoxSelection(ThemeComboBox, s.Theme);
        
        // App Language
        SetComboBoxSelectionByTag(AppLanguageComboBox, s.AppLanguage);
        
        // Performance
        ThreadCountSlider.Value = s.ThreadCount;
        MaxTokensSlider.Value = s.MaxTokens;
        ContextSizeSlider.Value = s.ContextSize;
        
        // Security
        PasswordProtectionToggle.IsOn = s.PasswordProtection;
        DataStoragePathTextBox.Text = s.DataStoragePath;
        
        // Update current user text
        if (App.UserService?.CurrentUser != null)
        {
            CurrentUserText.Text = $"Logged in as: {App.UserService.CurrentUser.DisplayName}";
        }
        else
        {
            CurrentUserText.Text = "Manage multiple user profiles";
        }
        
        // Application Features
        ImageUploadToggle.IsOn = s.EnableImageUpload;
        FileUploadToggle.IsOn = s.EnableFileUpload;
        TerminalAccessToggle.IsOn = s.EnableTerminalAccess;
        ScreenAccessToggle.IsOn = s.EnableScreenAccess;
        
        // Voice & Language
        VoiceActivationToggle.IsOn = s.VoiceActivation;
        SpeechToTextToggle.IsOn = s.SpeechToText;
        TextToSpeechToggle.IsOn = s.TextToSpeech;
        SeamlessVoiceToggle.IsOn = s.VoiceEnabled;
        SetComboBoxSelection(LanguageComboBox, s.Language);
        
        // Populate TTS voices and speed
        PopulateTTSVoices();
        VoiceSpeedSlider.Value = s.VoiceSpeed;
        VoiceSpeedValue.Text = $"{s.VoiceSpeed:F1}x";
        
        // Server Connection
        ServerUrlTextBox.Text = s.ServerUrl;
        DefaultPortToggle.IsOn = s.UseDefaultPort;
        ApiKeyBox.Password = s.ApiKey;
        
        // External LLM
        UseExternalLLMToggle.IsOn = s.UseExternalLLM;
        SetComboBoxSelectionByTag(LLMProviderComboBox, s.ExternalLLMProvider);
        LLMModelTextBox.Text = s.ExternalLLMModel;
        LLMEndpointTextBox.Text = s.ExternalLLMEndpoint;
        UpdateExternalLLMVisibility(s.UseExternalLLM);
        
        // Developer Options - Sampling
        TemperatureSlider.Value = s.Temperature;
        TopKSlider.Value = s.TopK;
        TopPSlider.Value = s.TopP;
        MinPSlider.Value = s.MinP;
        TfsZSlider.Value = s.TfsZ;
        TypicalPSlider.Value = s.TypicalP;
        
        // Developer Options - Penalties
        RepeatPenaltySlider.Value = s.RepeatPenalty;
        RepeatLastNSlider.Value = s.RepeatLastN;
        FrequencyPenaltySlider.Value = s.FrequencyPenalty;
        PresencePenaltySlider.Value = s.PresencePenalty;
        PenalizeNewlinesToggle.IsOn = s.PenalizeNewlines;
        
        // Developer Options - Mirostat
        SetComboBoxSelection(MirostatModeComboBox, s.MirostatMode.ToString());
        MirostatTauSlider.Value = s.MirostatTau;
        MirostatEtaSlider.Value = s.MirostatEta;
        
        // Developer Options - Advanced
        PromptTemplateTextBox.Text = s.PromptTemplate;
        ChatHistoryTemplateTextBox.Text = s.ChatHistoryTemplate;
        GrammarTextBox.Text = s.Grammar;
        PredictionsSlider.Value = s.Predictions;
        ShowProbabilitiesToggle.IsOn = s.ShowProbabilities;
        MinProbabilitySlider.Value = s.MinProbability;
        
        
        // Appearance
        SetComboBoxSelection(ThemeComboBox, s.Theme);
        
        UpdateValueDisplays();
    }

    private void SetComboBoxSelection(ComboBox comboBox, string tag)
    {
        for (int i = 0; i < comboBox.Items.Count; i++)
        {
            if (comboBox.Items[i] is ComboBoxItem item && item.Tag?.ToString() == tag)
            {
                comboBox.SelectedIndex = i;
                return;
            }
        }
        comboBox.SelectedIndex = 0;
    }
    
    private void SetComboBoxSelectionByTag(ComboBox comboBox, string tag)
    {
        for (int i = 0; i < comboBox.Items.Count; i++)
        {
            if (comboBox.Items[i] is ComboBoxItem item && item.Tag?.ToString() == tag)
            {
                comboBox.SelectedIndex = i;
                return;
            }
        }
        comboBox.SelectedIndex = 0; // Default to first item (English)
    }

    private void PopulateTTSVoices()
    {
        TTSVoiceComboBox.Items.Clear();
        
        var voices = App.SpeechService.GetAvailableVoiceNames();
        var savedVoice = App.SettingsService.SelectedVoice;
        int selectedIndex = 0;
        int naturalIndex = -1;
        
        for (int i = 0; i < voices.Count; i++)
        {
            var voiceName = voices[i];
            var item = new ComboBoxItem 
            { 
                Content = voiceName,
                Tag = voiceName
            };
            
            // Mark Natural voices with a star
            if (voiceName.Contains("Natural") || voiceName.Contains("Neural"))
            {
                item.Content = $"? {voiceName}";
                if (naturalIndex == -1) naturalIndex = i;
            }
            
            TTSVoiceComboBox.Items.Add(item);
            
            // Check if this is the saved voice
            if (!string.IsNullOrEmpty(savedVoice) && voiceName == savedVoice)
            {
                selectedIndex = i;
            }
        }
        
        // If no saved voice, prefer Natural voice
        if (string.IsNullOrEmpty(savedVoice) && naturalIndex >= 0)
        {
            selectedIndex = naturalIndex;
        }
        
        if (TTSVoiceComboBox.Items.Count > 0)
        {
            TTSVoiceComboBox.SelectedIndex = selectedIndex;
        }
    }

    private void TTSVoiceComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_isLoading) return;
        
        if (TTSVoiceComboBox.SelectedItem is ComboBoxItem item && item.Tag is string voiceName)
        {
            App.SettingsService.SelectedVoice = voiceName;
            App.SettingsService.Save();
            
            // Apply the voice immediately
            App.SpeechService.SetVoiceByName(voiceName);
        }
    }

    private void VoiceSpeedSlider_ValueChanged(object sender, Microsoft.UI.Xaml.Controls.Primitives.RangeBaseValueChangedEventArgs e)
    {
        if (_isLoading) return;
        
        var speed = VoiceSpeedSlider.Value;
        VoiceSpeedValue.Text = $"{speed:F1}x";
        
        App.SettingsService.VoiceSpeed = speed;
        App.SettingsService.Save();
        
        // Apply speed immediately
        App.SpeechService.SetSpeechRate(speed);
    }

    private async void PreviewVoiceButton_Click(object sender, RoutedEventArgs e)
    {
        // Check if already speaking - stop if so
        if (App.SpeechService.IsSpeaking)
        {
            App.SpeechService.StopSpeaking();
            PreviewVoiceIcon.Glyph = "\uE768"; // Play icon
            PreviewVoiceText.Text = "Preview";
            return;
        }
        
        // Update button to show "Stop"
        PreviewVoiceIcon.Glyph = "\uE71A"; // Stop icon
        PreviewVoiceText.Text = "Stop";
        
        try
        {
            // Get bot name for personalized preview
            var botName = App.SettingsService.BotName ?? "ChiefPilot";
            var previewText = $"Hello! I'm {botName}, your AI assistant. This is how I will sound when I speak to you.";
            
            await App.SpeechService.SpeakAsync(previewText);
        }
        finally
        {
            // Reset button
            PreviewVoiceIcon.Glyph = "\uE768"; // Play icon
            PreviewVoiceText.Text = "Preview";
        }
    }

    private async void AddVoicesButton_Click(object sender, RoutedEventArgs e)
    {
        // Open Windows Speech Settings to add more voices
        try
        {
            await Windows.System.Launcher.LaunchUriAsync(new Uri("ms-settings:speech"));
        }
        catch
        {
            // Fallback to general settings if speech settings URI doesn't work
            try
            {
                await Windows.System.Launcher.LaunchUriAsync(new Uri("ms-settings:"));
            }
            catch { }
        }
    }

    private void UpdateValueDisplays()
    {
        // Sampling
        TemperatureValue.Text = TemperatureSlider.Value.ToString("F2");
        TopKValue.Text = ((int)TopKSlider.Value).ToString();
        TopPValue.Text = TopPSlider.Value.ToString("F2");
        MinPValue.Text = MinPSlider.Value.ToString("F2");
        TfsZValue.Text = TfsZSlider.Value.ToString("F2");
        TypicalPValue.Text = TypicalPSlider.Value.ToString("F2");
        
        // Penalties
        RepeatPenaltyValue.Text = RepeatPenaltySlider.Value.ToString("F2");
        RepeatLastNValue.Text = ((int)RepeatLastNSlider.Value).ToString();
        FrequencyPenaltyValue.Text = FrequencyPenaltySlider.Value.ToString("F2");
        PresencePenaltyValue.Text = PresencePenaltySlider.Value.ToString("F2");
        
        // Mirostat
        MirostatTauValue.Text = MirostatTauSlider.Value.ToString("F2");
        MirostatEtaValue.Text = MirostatEtaSlider.Value.ToString("F2");
        
        // Predictions
        MinProbabilityValue.Text = MinProbabilitySlider.Value.ToString("F2");
        PredictionsValue.Text = ((int)PredictionsSlider.Value).ToString();
        
        // Performance
        ThreadCountValue.Text = ((int)ThreadCountSlider.Value).ToString();
        MaxTokensValue.Text = ((int)MaxTokensSlider.Value).ToString();
        ContextSizeValue.Text = ((int)ContextSizeSlider.Value).ToString();
    }

    private void SaveSettings()
    {
        if (_isLoading) return;
        
        var s = App.SettingsService;
        
        // AI Configuration
        s.BotName = BotNameTextBox.Text;
        s.UserName = UserNameTextBox.Text;
        s.SystemPrompt = SystemPromptTextBox.Text;
        s.PromptTemplate = PromptTemplateTextBox.Text;
        s.ChatHistoryTemplate = ChatHistoryTemplateTextBox.Text;
        s.Grammar = GrammarTextBox.Text;
        
        // Sampling
        s.Temperature = TemperatureSlider.Value;
        s.TopK = (int)TopKSlider.Value;
        s.TopP = TopPSlider.Value;
        s.MinP = MinPSlider.Value;
        s.TfsZ = TfsZSlider.Value;
        s.TypicalP = TypicalPSlider.Value;
        
        // Penalties
        s.RepeatPenalty = RepeatPenaltySlider.Value;
        s.RepeatLastN = (int)RepeatLastNSlider.Value;
        s.FrequencyPenalty = FrequencyPenaltySlider.Value;
        s.PresencePenalty = PresencePenaltySlider.Value;
        s.PenalizeNewlines = PenalizeNewlinesToggle.IsOn;
        
        // Mirostat
        if (MirostatModeComboBox.SelectedItem is ComboBoxItem miroItem)
            s.MirostatMode = int.Parse(miroItem.Tag?.ToString() ?? "0");
        s.MirostatTau = MirostatTauSlider.Value;
        s.MirostatEta = MirostatEtaSlider.Value;
        
        // Developer Options - Advanced
        s.PromptTemplate = PromptTemplateTextBox.Text;
        s.ChatHistoryTemplate = ChatHistoryTemplateTextBox.Text;
        s.Grammar = GrammarTextBox.Text;
        s.Predictions = (int)PredictionsSlider.Value;
        s.ShowProbabilities = ShowProbabilitiesToggle.IsOn;
        s.MinProbability = MinProbabilitySlider.Value;
        
        // Performance
        s.ThreadCount = (int)ThreadCountSlider.Value;
        s.MaxTokens = (int)MaxTokensSlider.Value;
        s.ContextSize = (int)ContextSizeSlider.Value;
        
        // Security
        s.PasswordProtection = PasswordProtectionToggle.IsOn;
        s.DataStoragePath = DataStoragePathTextBox.Text;
        
        // Application Features
        s.EnableImageUpload = ImageUploadToggle.IsOn;
        s.EnableFileUpload = FileUploadToggle.IsOn;
        s.EnableTerminalAccess = TerminalAccessToggle.IsOn;
        s.EnableScreenAccess = ScreenAccessToggle.IsOn;
        
        // Voice & Language
        s.VoiceActivation = VoiceActivationToggle.IsOn;
        s.SpeechToText = SpeechToTextToggle.IsOn;
        s.TextToSpeech = TextToSpeechToggle.IsOn;
        s.VoiceEnabled = SeamlessVoiceToggle.IsOn;
        if (LanguageComboBox.SelectedItem is ComboBoxItem langItem)
            s.Language = langItem.Tag?.ToString() ?? "en-US";
        
        // Server Connection
        s.ServerUrl = ServerUrlTextBox.Text;
        s.UseDefaultPort = DefaultPortToggle.IsOn;
        s.ApiKey = ApiKeyBox.Password;
        
        // External LLM
        s.UseExternalLLM = UseExternalLLMToggle.IsOn;
        if (LLMProviderComboBox.SelectedItem is ComboBoxItem providerItem)
            s.ExternalLLMProvider = providerItem.Tag?.ToString() ?? "Grok";
        s.ExternalLLMModel = LLMModelTextBox.Text;
        s.ExternalLLMEndpoint = LLMEndpointTextBox.Text;
        
        // Theme
        if (ThemeComboBox.SelectedItem is ComboBoxItem themeItem)
            s.Theme = themeItem.Tag?.ToString() ?? "Default";
        
        s.Save();
    }

    private void Slider_ValueChanged(object sender, RangeBaseValueChangedEventArgs e)
    {
        if (_isLoading) return;
        UpdateValueDisplays();
        SaveSettings();
    }

    private void ComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_isLoading) return;
        SaveSettings();
    }



    private void Toggle_Toggled(object sender, RoutedEventArgs e)
    {
        if (_isLoading) return;
        SaveSettings();
    }


    private void TextBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (_isLoading) return;
        SaveSettings();
    }

    private void PasswordBox_PasswordChanged(object sender, RoutedEventArgs e)
    {
        if (_isLoading) return;
        SaveSettings();
        
        // Update the title bar indicator when API key changes
        MainWindow.Instance?.RefreshLLMModeIndicator();
    }

    private void UseExternalLLMToggle_Toggled(object sender, RoutedEventArgs e)
    {
        if (_isLoading) return;
        
        var isEnabled = UseExternalLLMToggle.IsOn;
        App.SettingsService.UseExternalLLM = isEnabled;
        App.SettingsService.Save();
        
        UpdateExternalLLMVisibility(isEnabled);
        
        // Update the title bar indicator
        MainWindow.Instance?.RefreshLLMModeIndicator();
    }

    private void UpdateExternalLLMVisibility(bool isEnabled)
    {
        var visibility = isEnabled ? Microsoft.UI.Xaml.Visibility.Visible : Microsoft.UI.Xaml.Visibility.Collapsed;
        ExternalLLMApiKeyBorder.Visibility = visibility;
        ExternalLLMProviderBorder.Visibility = visibility;
        ExternalLLMModelBorder.Visibility = visibility;
        
        // Show endpoint only for Custom provider
        if (isEnabled && LLMProviderComboBox.SelectedItem is ComboBoxItem item && item.Tag?.ToString() == "Custom")
        {
            ExternalLLMEndpointBorder.Visibility = Microsoft.UI.Xaml.Visibility.Visible;
        }
        else
        {
            ExternalLLMEndpointBorder.Visibility = Microsoft.UI.Xaml.Visibility.Collapsed;
        }
    }

    private void LLMProviderComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_isLoading) return;
        
        if (LLMProviderComboBox.SelectedItem is ComboBoxItem item && item.Tag is string provider)
        {
            App.SettingsService.ExternalLLMProvider = provider;
            
            // Set default endpoint and model based on provider
            switch (provider)
            {
                case "Grok":
                    App.SettingsService.ExternalLLMEndpoint = "https://api.x.ai/v1/chat/completions";
                    if (string.IsNullOrWhiteSpace(LLMModelTextBox.Text) || LLMModelTextBox.Text.StartsWith("gpt-") || LLMModelTextBox.Text.StartsWith("claude-"))
                        LLMModelTextBox.Text = "grok-3-mini";
                    break;
                case "OpenAI":
                    App.SettingsService.ExternalLLMEndpoint = "https://api.openai.com/v1/chat/completions";
                    if (string.IsNullOrWhiteSpace(LLMModelTextBox.Text) || LLMModelTextBox.Text.StartsWith("grok-") || LLMModelTextBox.Text.StartsWith("claude-"))
                        LLMModelTextBox.Text = "gpt-4o-mini";
                    break;
                case "Anthropic":
                    App.SettingsService.ExternalLLMEndpoint = "https://api.anthropic.com/v1/messages";
                    if (string.IsNullOrWhiteSpace(LLMModelTextBox.Text) || LLMModelTextBox.Text.StartsWith("gpt-") || LLMModelTextBox.Text.StartsWith("grok-"))
                        LLMModelTextBox.Text = "claude-3-haiku-20240307";
                    break;
                case "Custom":
                    // Keep existing endpoint
                    break;
            }
            
            App.SettingsService.Save();
            
            // Show/hide endpoint field for Custom provider
            ExternalLLMEndpointBorder.Visibility = provider == "Custom" 
                ? Microsoft.UI.Xaml.Visibility.Visible 
                : Microsoft.UI.Xaml.Visibility.Collapsed;
        }
    }

    private void ThemeComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_isLoading) return;
        
        if (ThemeComboBox.SelectedItem is ComboBoxItem item && item.Tag is string theme)
        {
            App.SettingsService.Theme = theme;
            App.SettingsService.Save();
            MainWindow.Instance?.SetTheme(theme);
        }
    }
    
    private void AppLanguageComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_isLoading) return;
        
        if (AppLanguageComboBox.SelectedItem is ComboBoxItem item && item.Tag is string languageStr)
        {
            // Save to settings
            App.SettingsService.AppLanguage = languageStr;
            App.SettingsService.Save();
            
            // Update LocalizationService
            if (Enum.TryParse<AppLanguage>(languageStr, out var language))
            {
                LocalizationService.Instance.CurrentLanguage = language;
                
                // Update UI elements on this page
                UpdateLocalizedText();
            }
        }
    }
    
    private void UpdateLocalizedText()
    {
        var loc = LocalizationService.Instance;
        
        // Page Title
        PageTitle.Text = loc["Nav_Settings"];
        
        // Section Headers
        SectionBasicSettings.Text = loc["Section_BasicSettings"];
        SectionPerformance.Text = loc["Section_Performance"];
        SectionSystemMonitor.Text = loc["Section_SystemMonitor"];
        SectionSecurity.Text = loc["Section_Security"];
        SectionAppFeatures.Text = loc["Section_AppFeatures"];
        SectionVoiceLanguage.Text = loc["Section_VoiceLanguage"];
        SectionServerConnection.Text = loc["Section_ServerConnection"];
        
        // Basic Settings
        LabelBotName.Text = loc["Settings_BotName"];
        DescBotName.Text = loc["Settings_BotNameDesc"];
        LabelYourName.Text = loc["Settings_YourName"];
        DescYourName.Text = loc["Settings_YourNameDesc"];
        LabelSystemPrompt.Text = loc["Settings_SystemPrompt"];
        DescSystemPrompt.Text = loc["Settings_SystemPromptDesc"];
        LabelAppTheme.Text = loc["Settings_AppTheme"];
        DescAppTheme.Text = loc["Settings_AppThemeDesc"];
        AppLanguageLabel.Text = loc["Settings_AppLanguage"];
        AppLanguageDesc.Text = loc["Settings_AppLanguageDesc"];
        
        // Theme ComboBox Items
        ThemeDefault.Content = loc["Theme_SystemDefault"];
        ThemeLight.Content = loc["Theme_Light"];
        ThemeDark.Content = loc["Theme_Dark"];
        
        // Performance
        LabelCPUThreads.Text = loc["Settings_CPUThreads"];
        DescCPUThreads.Text = loc["Settings_CPUThreadsDesc"];
        LabelMaxResponse.Text = loc["Settings_MaxResponse"];
        DescMaxResponse.Text = loc["Settings_MaxResponseDesc"];
        LabelContextWindow.Text = loc["Settings_ContextWindow"];
        DescContextWindow.Text = loc["Settings_ContextWindowDesc"];
        
        // System Monitor
        LabelCPUUsage.Text = loc["Monitor_CPUUsage"];
        LabelRAMUsage.Text = loc["Monitor_RAMUsage"];
        LabelGPUPower.Text = loc["Monitor_GPUPower"];
        
        // Security
        LabelPasswordProtection.Text = loc["Settings_PasswordProtection"];
        DescPasswordProtection.Text = loc["Settings_PasswordProtectionDesc"];
        LabelUserProfiles.Text = loc["Settings_UserProfiles"];
        ManageUsersButton.Content = loc["Settings_ManageUsers"];
        LabelDataStorage.Text = loc["Settings_DataStorage"];
        DescDataStorage.Text = loc["Settings_DataStorageDesc"];
        BrowseDataPathButton.Content = loc["Settings_Browse"];
        
        // Application Features
        LabelImageUpload.Text = loc["Settings_ImageUpload"];
        DescImageUpload.Text = loc["Settings_ImageUploadDesc"];
        LabelFileUpload.Text = loc["Settings_FileUpload"];
        DescFileUpload.Text = loc["Settings_FileUploadDesc"];
        LabelTerminalAccess.Text = loc["Settings_TerminalAccess"];
        DescTerminalAccess.Text = loc["Settings_TerminalAccessDesc"];
        LabelScreenAccess.Text = loc["Settings_ScreenAccess"];
        DescScreenAccess.Text = loc["Settings_ScreenAccessDesc"];
        
        // Voice and Language
        LabelVoiceActivation.Text = loc["Settings_VoiceActivation"];
        DescVoiceActivation.Text = loc["Settings_VoiceActivationDesc"];
        LabelSpeechToText.Text = loc["Settings_SpeechToText"];
        DescSpeechToText.Text = loc["Settings_SpeechToTextDesc"];
        LabelTextToSpeech.Text = loc["Settings_TextToSpeech"];
        DescTextToSpeech.Text = loc["Settings_TextToSpeechDesc"];
        LabelSeamlessVoice.Text = loc["Settings_SeamlessVoice"];
        DescSeamlessVoice.Text = loc["Settings_SeamlessVoiceDesc"];
        LabelVoiceLanguage.Text = loc["Settings_VoiceLanguage"];
        DescVoiceLanguage.Text = loc["Settings_VoiceLanguageDesc"];
        
        // Server Connection
        LabelServerURL.Text = loc["Settings_ServerURL"];
        DescServerURL.Text = loc["Settings_ServerURLDesc"];
        LabelDefaultPort.Text = loc["Settings_DefaultPort"];
        DescDefaultPort.Text = loc["Settings_DefaultPortDesc"];
        LabelAPIKey.Text = loc["Settings_APIKey"];
        DescAPIKey.Text = loc["Settings_APIKeyDesc"];
        
        // Developer Options
        ExpanderDeveloperOptions.Header = loc["Settings_DeveloperOptions"];
    }


    private async void ManageUsersButton_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new ContentDialog
        {
            Title = "User Profiles",
            XamlRoot = this.XamlRoot,
            CloseButtonText = "Close"
        };

        var userService = App.UserService;
        var users = userService.GetAllUsers();
        
        var content = new StackPanel { Spacing = 12, MinWidth = 350 };
        
        // Current user info
        if (userService.CurrentUser != null)
        {
            var currentUserPanel = new StackPanel 
            { 
                Orientation = Orientation.Horizontal, 
                Spacing = 12,
                Background = new Microsoft.UI.Xaml.Media.SolidColorBrush(
                    Microsoft.UI.ColorHelper.FromArgb(30, 0, 128, 0)),
                Padding = new Thickness(12),
                CornerRadius = new CornerRadius(8)
            };
            
            var avatar = new Border
            {
                Width = 40, Height = 40,
                CornerRadius = new CornerRadius(20),
                Background = new Microsoft.UI.Xaml.Media.SolidColorBrush(
                    Microsoft.UI.ColorHelper.FromArgb(255, 0, 120, 212))
            };
            avatar.Child = new TextBlock 
            { 
                Text = userService.CurrentUser.Initials,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                Foreground = new Microsoft.UI.Xaml.Media.SolidColorBrush(Microsoft.UI.Colors.White),
                FontWeight = Microsoft.UI.Text.FontWeights.Bold
            };
            
            currentUserPanel.Children.Add(avatar);
            currentUserPanel.Children.Add(new StackPanel
            {
                Children = 
                {
                    new TextBlock { Text = userService.CurrentUser.DisplayName, FontWeight = Microsoft.UI.Text.FontWeights.Bold },
                    new TextBlock { Text = "Currently logged in", Opacity = 0.6, FontSize = 12 }
                }
            });
            
            content.Children.Add(currentUserPanel);
        }
        
        // User list
        if (users.Count > 0)
        {
            var listHeader = new TextBlock 
            { 
                Text = $"All Users ({users.Count})", 
                FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
                Margin = new Thickness(0, 8, 0, 4)
            };
            content.Children.Add(listHeader);
            
            foreach (var user in users)
            {
                var userPanel = new Grid { Margin = new Thickness(0, 4, 0, 0) };
                userPanel.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                userPanel.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                userPanel.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                
                var userInfo = new StackPanel { Margin = new Thickness(8, 0, 0, 0) };
                userInfo.Children.Add(new TextBlock 
                { 
                    Text = user.DisplayName + (user.HasPassword ? " (Password)" : ""),
                    FontWeight = Microsoft.UI.Text.FontWeights.SemiBold
                });
                userInfo.Children.Add(new TextBlock 
                { 
                    Text = user.FormattedLastLogin, 
                    Opacity = 0.6, 
                    FontSize = 12 
                });
                
                Grid.SetColumn(userInfo, 1);
                userPanel.Children.Add(userInfo);
                
                var switchBtn = new Button { Content = "Switch", Tag = user.Id };
                switchBtn.Click += SwitchUserButton_Click;
                Grid.SetColumn(switchBtn, 2);
                userPanel.Children.Add(switchBtn);
                
                content.Children.Add(userPanel);
            }
        }
        
        // Add new user button
        var addButton = new Button 
        { 
            Content = "Create New User",
            HorizontalAlignment = HorizontalAlignment.Stretch,
            Margin = new Thickness(0, 12, 0, 0)
        };
        addButton.Click += async (s, args) => 
        {
            dialog.Hide();
            await ShowCreateUserDialog();
        };
        content.Children.Add(addButton);
        
        dialog.Content = content;
        await dialog.ShowAsync();
    }

    private async void SwitchUserButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button btn && btn.Tag is string userId)
        {
            var user = App.UserService.GetUser(userId);
            if (user == null) return;
            
            if (user.HasPassword)
            {
                var passwordDialog = new ContentDialog
                {
                    Title = "Enter Password",
                    XamlRoot = this.XamlRoot,
                    PrimaryButtonText = "Login",
                    CloseButtonText = "Cancel"
                };
                
                var passwordBox = new PasswordBox { PlaceholderText = "Password" };
                passwordDialog.Content = passwordBox;
                
                var result = await passwordDialog.ShowAsync();
                if (result == ContentDialogResult.Primary)
                {
                    if (App.UserService.Login(userId, passwordBox.Password))
                    {
                        App.SwitchToUser(userId);
                        _isLoading = true;
                        LoadSettings();
                        _isLoading = false;
                    }
                    else
                    {
                        await ShowErrorDialog("Incorrect password");
                    }
                }
            }
            else
            {
                App.UserService.Login(userId);
                App.SwitchToUser(userId);
                _isLoading = true;
                LoadSettings();
                _isLoading = false;
            }
        }
    }

    private async Task ShowCreateUserDialog()
    {
        var dialog = new ContentDialog
        {
            Title = "Create New User",
            XamlRoot = this.XamlRoot,
            PrimaryButtonText = "Create",
            CloseButtonText = "Cancel"
        };
        
        var content = new StackPanel { Spacing = 12, MinWidth = 300 };
        
        var nameBox = new TextBox { PlaceholderText = "Display Name", Header = "Name" };
        content.Children.Add(nameBox);
        
        var passwordBox = new PasswordBox { PlaceholderText = "Optional", Header = "Password (optional)" };
        content.Children.Add(passwordBox);
        
        dialog.Content = content;
        
        var result = await dialog.ShowAsync();
        if (result == ContentDialogResult.Primary && !string.IsNullOrWhiteSpace(nameBox.Text))
        {
            var password = string.IsNullOrEmpty(passwordBox.Password) ? null : passwordBox.Password;
            var user = App.UserService.CreateUser(nameBox.Text, password);
            
            // Auto-login to the new user
            App.UserService.Login(user.Id, password);
            App.SwitchToUser(user.Id);
            
            _isLoading = true;
            LoadSettings();
            _isLoading = false;
        }
    }

    private async Task ShowErrorDialog(string message)
    {
        var dialog = new ContentDialog
        {
            Title = "Error",
            Content = message,
            CloseButtonText = "OK",
            XamlRoot = this.XamlRoot
        };
        await dialog.ShowAsync();
    }

    private async void BrowseDataPathButton_Click(object sender, RoutedEventArgs e)
    {
        var picker = new Windows.Storage.Pickers.FolderPicker();
        picker.SuggestedStartLocation = Windows.Storage.Pickers.PickerLocationId.DocumentsLibrary;
        picker.FileTypeFilter.Add("*");
        
        // Get the window handle
        var hwnd = WinRT.Interop.WindowNative.GetWindowHandle(MainWindow.Instance);
        WinRT.Interop.InitializeWithWindow.Initialize(picker, hwnd);
        
        var folder = await picker.PickSingleFolderAsync();
        if (folder != null)
        {
            DataStoragePathTextBox.Text = folder.Path;
            SaveSettings();
        }
    }

    private async void DownloadReleaseButton_Click(object sender, RoutedEventArgs e)
    {
        // Open the download link in the default browser
        try
        {
            await Windows.System.Launcher.LaunchUriAsync(new Uri(AppInfo.DownloadLink));
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Failed to open download link: {ex.Message}");
        }
    }
}

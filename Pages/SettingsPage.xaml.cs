using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;

namespace ChiefPilot.Pages;

public sealed partial class SettingsPage : Page
{
    private bool _isLoading = true;

    public SettingsPage()
    {
        this.InitializeComponent();
        Loaded += SettingsPage_Loaded;
    }

    private void SettingsPage_Loaded(object sender, RoutedEventArgs e)
    {
        _isLoading = true;
        LoadSettings();
        _isLoading = false;
    }

    private void LoadSettings()
    {
        var s = App.SettingsService;
        
        // AI Configuration
        BotNameTextBox.Text = s.BotName;
        UserNameTextBox.Text = s.UserName;
        SystemPromptTextBox.Text = s.SystemPrompt;
        PromptTemplateTextBox.Text = s.PromptTemplate;
        ChatHistoryTemplateTextBox.Text = s.ChatHistoryTemplate;
        GrammarTextBox.Text = s.Grammar;
        
        // Sampling Parameters
        TemperatureSlider.Value = s.Temperature;
        TopKSlider.Value = s.TopK;
        TopPSlider.Value = s.TopP;
        MinPSlider.Value = s.MinP;
        TfsZSlider.Value = s.TfsZ;
        TypicalPSlider.Value = s.TypicalP;
        
        // Penalties
        RepeatPenaltySlider.Value = s.RepeatPenalty;
        RepeatLastNSlider.Value = s.RepeatLastN;
        FrequencyPenaltySlider.Value = s.FrequencyPenalty;
        PresencePenaltySlider.Value = s.PresencePenalty;
        PenalizeNewlinesToggle.IsOn = s.PenalizeNewlines;
        
        // Mirostat
        SetComboBoxSelection(MirostatModeComboBox, s.MirostatMode.ToString());
        MirostatTauSlider.Value = s.MirostatTau;
        MirostatEtaSlider.Value = s.MirostatEta;
        
        // Predictions
        ShowProbabilitiesToggle.IsOn = s.ShowProbabilities;
        MinProbabilitySlider.Value = s.MinProbability;
        PredictionsSlider.Value = s.Predictions;
        
        // Performance
        ThreadCountSlider.Value = s.ThreadCount;
        MaxTokensSlider.Value = s.MaxTokens;
        ContextSizeSlider.Value = s.ContextSize;
        
        // Security
        ApiKeyBox.Password = s.ApiKey;
        PasswordProtectionToggle.IsOn = s.PasswordProtection;
        
        // Advanced Features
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
        
        // Server
        ServerUrlTextBox.Text = s.ServerUrl;
        DefaultPortToggle.IsOn = s.UseDefaultPort;
        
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
        
        // Predictions
        s.ShowProbabilities = ShowProbabilitiesToggle.IsOn;
        s.MinProbability = MinProbabilitySlider.Value;
        s.Predictions = (int)PredictionsSlider.Value;
        
        // Performance
        s.ThreadCount = (int)ThreadCountSlider.Value;
        s.MaxTokens = (int)MaxTokensSlider.Value;
        s.ContextSize = (int)ContextSizeSlider.Value;
        
        // Security
        s.ApiKey = ApiKeyBox.Password;
        s.PasswordProtection = PasswordProtectionToggle.IsOn;
        
        // Advanced
        s.EnableImageUpload = ImageUploadToggle.IsOn;
        s.EnableFileUpload = FileUploadToggle.IsOn;
        s.EnableTerminalAccess = TerminalAccessToggle.IsOn;
        s.EnableScreenAccess = ScreenAccessToggle.IsOn;
        
        // Voice
        s.VoiceActivation = VoiceActivationToggle.IsOn;
        s.SpeechToText = SpeechToTextToggle.IsOn;
        s.TextToSpeech = TextToSpeechToggle.IsOn;
        s.VoiceEnabled = SeamlessVoiceToggle.IsOn;
        if (LanguageComboBox.SelectedItem is ComboBoxItem langItem)
            s.Language = langItem.Tag?.ToString() ?? "en-US";
        
        // Server
        s.ServerUrl = ServerUrlTextBox.Text;
        s.UseDefaultPort = DefaultPortToggle.IsOn;
        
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
}

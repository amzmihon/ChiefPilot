using System.Text.Json;

namespace ChiefPilot.Services;

/// <summary>
/// Service for managing application settings including all AI parameters
/// Supports per-user settings when UserService is active
/// </summary>
public class SettingsService
{
    private string _settingsPath;
    private AppSettings _settings;
    private string _currentUserId = "";

    // Server Settings
    public string ServerUrl { get => _settings.ServerUrl; set => _settings.ServerUrl = value; }
    public bool UseDefaultPort { get => _settings.UseDefaultPort; set => _settings.UseDefaultPort = value; }
    public string ApiKey { get => _settings.ApiKey; set => _settings.ApiKey = value; }

    // Performance Settings
    public int ThreadCount { get => _settings.ThreadCount; set => _settings.ThreadCount = Math.Clamp(value, 1, 32); }
    public int MaxTokens { get => _settings.MaxTokens; set => _settings.MaxTokens = Math.Clamp(value, 64, 32768); }
    public int ContextSize { get => _settings.ContextSize; set => _settings.ContextSize = Math.Clamp(value, 512, 131072); }
    public int BatchSize { get => _settings.BatchSize; set => _settings.BatchSize = Math.Clamp(value, 1, 2048); }

    // Model Configuration
    public string SystemPrompt { get => _settings.SystemPrompt; set => _settings.SystemPrompt = value; }
    public string BotName { get => _settings.BotName; set => _settings.BotName = value; }
    public string UserName { get => _settings.UserName; set => _settings.UserName = value; }
    public string PromptTemplate { get => _settings.PromptTemplate; set => _settings.PromptTemplate = value; }
    public string ChatHistoryTemplate { get => _settings.ChatHistoryTemplate; set => _settings.ChatHistoryTemplate = value; }
    public string Grammar { get => _settings.Grammar; set => _settings.Grammar = value; }

    // Sampling Parameters
    public double Temperature { get => _settings.Temperature; set => _settings.Temperature = Math.Clamp(value, 0.0, 2.0); }
    public int TopK { get => _settings.TopK; set => _settings.TopK = Math.Clamp(value, 0, 500); }
    public double TopP { get => _settings.TopP; set => _settings.TopP = Math.Clamp(value, 0.0, 1.0); }
    public double MinP { get => _settings.MinP; set => _settings.MinP = Math.Clamp(value, 0.0, 1.0); }
    public double TfsZ { get => _settings.TfsZ; set => _settings.TfsZ = Math.Clamp(value, 0.0, 1.0); }
    public double TypicalP { get => _settings.TypicalP; set => _settings.TypicalP = Math.Clamp(value, 0.0, 1.0); }

    // Penalty Parameters
    public double RepeatPenalty { get => _settings.RepeatPenalty; set => _settings.RepeatPenalty = Math.Clamp(value, 0.0, 2.0); }
    public int RepeatLastN { get => _settings.RepeatLastN; set => _settings.RepeatLastN = Math.Clamp(value, 0, 2048); }
    public double FrequencyPenalty { get => _settings.FrequencyPenalty; set => _settings.FrequencyPenalty = Math.Clamp(value, 0.0, 2.0); }
    public double PresencePenalty { get => _settings.PresencePenalty; set => _settings.PresencePenalty = Math.Clamp(value, 0.0, 2.0); }
    public bool PenalizeNewlines { get => _settings.PenalizeNewlines; set => _settings.PenalizeNewlines = value; }

    // Mirostat Settings
    public int MirostatMode { get => _settings.MirostatMode; set => _settings.MirostatMode = Math.Clamp(value, 0, 2); }
    public double MirostatTau { get => _settings.MirostatTau; set => _settings.MirostatTau = Math.Clamp(value, 0.0, 10.0); }
    public double MirostatEta { get => _settings.MirostatEta; set => _settings.MirostatEta = Math.Clamp(value, 0.0, 1.0); }

    // Advanced Settings
    public bool ShowProbabilities { get => _settings.ShowProbabilities; set => _settings.ShowProbabilities = value; }
    public int Seed { get => _settings.Seed; set => _settings.Seed = value; }
    public int Predictions { get => _settings.Predictions; set => _settings.Predictions = Math.Clamp(value, -1, 4096); }

    // Appearance
    public string Theme { get => _settings.Theme; set => _settings.Theme = value; }
    public string Language { get => _settings.Language; set => _settings.Language = value; }
    
    /// <summary>
    /// Application UI Language (for localization)
    /// </summary>
    public string AppLanguage 
    { 
        get => _settings.AppLanguage ?? "English"; 
        set => _settings.AppLanguage = value; 
    }

    // Security
    public bool PasswordProtection { get => _settings.PasswordProtection; set => _settings.PasswordProtection = value; }
    public string PasswordHash { get => _settings.PasswordHash; set => _settings.PasswordHash = value; }


    // Voice Settings
    public bool VoiceEnabled { get => _settings.VoiceEnabled; set => _settings.VoiceEnabled = value; }
    public bool SpeechToText { get => _settings.SpeechToText; set => _settings.SpeechToText = value; }
    public bool TextToSpeech { get => _settings.TextToSpeech; set => _settings.TextToSpeech = value; }
    public string VoiceLanguage { get => _settings.VoiceLanguage; set => _settings.VoiceLanguage = value; }
    public string SelectedVoice { get => _settings.SelectedVoice; set => _settings.SelectedVoice = value; }
    public bool VoiceActivation { get => _settings.VoiceActivation; set => _settings.VoiceActivation = value; }
    public double VoiceSpeed { get => _settings.VoiceSpeed; set => _settings.VoiceSpeed = Math.Clamp(value, 0.5, 2.0); }

    // Advanced Features
    public bool EnableFileUpload { get => _settings.EnableFileUpload; set => _settings.EnableFileUpload = value; }
    public bool EnableTerminalAccess { get => _settings.EnableTerminalAccess; set => _settings.EnableTerminalAccess = value; }
    public bool EnableScreenAccess { get => _settings.EnableScreenAccess; set => _settings.EnableScreenAccess = value; }
    public bool EnableImageUpload { get => _settings.EnableImageUpload; set => _settings.EnableImageUpload = value; }
    public bool EnableTools { get => _settings.EnableTools; set => _settings.EnableTools = value; }

    // Probability Settings
    public double MinProbability { get => _settings.MinProbability; set => _settings.MinProbability = Math.Clamp(value, 0.0, 1.0); }
    public int ProbabilityCount { get => _settings.ProbabilityCount; set => _settings.ProbabilityCount = Math.Clamp(value, 1, 20); }

    // Data Storage Settings
    public string DataStoragePath { get => _settings.DataStoragePath; set => _settings.DataStoragePath = value; }

    // External LLM Settings
    public bool UseExternalLLM { get => _settings.UseExternalLLM; set => _settings.UseExternalLLM = value; }
    public string ExternalLLMProvider { get => _settings.ExternalLLMProvider; set => _settings.ExternalLLMProvider = value; }
    public string ExternalLLMModel { get => _settings.ExternalLLMModel; set => _settings.ExternalLLMModel = value; }
    public string ExternalLLMEndpoint { get => _settings.ExternalLLMEndpoint; set => _settings.ExternalLLMEndpoint = value; }

    public SettingsService()
    {
        var appDataPath = GetDefaultAppDataPath();
        Directory.CreateDirectory(appDataPath);
        _settingsPath = Path.Combine(appDataPath, "settings.json");
        _settings = Load();
    }

    /// <summary>
    /// Get the default app data path
    /// </summary>
    public static string GetDefaultAppDataPath()
    {
        return Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "ChiefPilot");
    }

    /// <summary>
    /// Get the current data storage path (custom or default)
    /// </summary>
    public string GetDataStoragePath()
    {
        if (!string.IsNullOrEmpty(_settings.DataStoragePath) && Directory.Exists(_settings.DataStoragePath))
            return _settings.DataStoragePath;
        return GetDefaultAppDataPath();
    }

    /// <summary>
    /// Load settings for a specific user
    /// </summary>
    public void LoadForUser(string userId, string userDataPath)
    {
        _currentUserId = userId;
        _settingsPath = Path.Combine(userDataPath, "settings.json");
        _settings = Load();
    }

    /// <summary>
    /// Reset to default (non-user) settings path
    /// </summary>
    public void ResetToDefault()
    {
        _currentUserId = "";
        _settingsPath = Path.Combine(GetDefaultAppDataPath(), "settings.json");
        _settings = Load();
    }

    private AppSettings Load()
    {
        try
        {
            if (File.Exists(_settingsPath))
            {
                var json = File.ReadAllText(_settingsPath);
                return JsonSerializer.Deserialize<AppSettings>(json) ?? new AppSettings();
            }
        }
        catch { }
        
        return new AppSettings();
    }

    public void Save()
    {
        try
        {
            // Ensure directory exists
            var dir = Path.GetDirectoryName(_settingsPath);
            if (!string.IsNullOrEmpty(dir))
                Directory.CreateDirectory(dir);
            
            var json = JsonSerializer.Serialize(_settings, new JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(_settingsPath, json);
        }
        catch { }
    }

    public AppSettings GetSettings() => _settings;

    /// <summary>
    /// Reset all settings to defaults
    /// </summary>
    public void ResetToDefaults()
    {
        _settings = new AppSettings();
        Save();
    }

    /// <summary>
    /// Export settings to a file
    /// </summary>
    public void ExportSettings(string filePath)
    {
        try
        {
            var json = JsonSerializer.Serialize(_settings, new JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(filePath, json);
        }
        catch { }
    }

    /// <summary>
    /// Import settings from a file
    /// </summary>
    public bool ImportSettings(string filePath)
    {
        try
        {
            if (File.Exists(filePath))
            {
                var json = File.ReadAllText(filePath);
                var imported = JsonSerializer.Deserialize<AppSettings>(json);
                if (imported != null)
                {
                    _settings = imported;
                    Save();
                    return true;
                }
            }
        }
        catch { }
        return false;
    }
}

/// <summary>
/// Comprehensive application settings data model
/// </summary>
public class AppSettings
{
    // Server Settings
    public string ServerUrl { get; set; } = "http://127.0.0.1:9999";
    public bool UseDefaultPort { get; set; } = true;
    public string ApiKey { get; set; } = "";

    // Performance Settings
    public int ThreadCount { get; set; } = 8;
    public int MaxTokens { get; set; } = 2048;
    public int ContextSize { get; set; } = 4096;
    public int BatchSize { get; set; } = 512;

    // Model Configuration
    public string SystemPrompt { get; set; } = "You are ChiefPilot, a helpful AI assistant powered by BitNet b1.58 2B4T running locally. Be concise, accurate, and helpful.";
    public string BotName { get; set; } = "ChiefPilot";
    public string UserName { get; set; } = "User";
    public string PromptTemplate { get; set; } = "{{prompt}}\n{{history}}\n{{char}}:";
    public string ChatHistoryTemplate { get; set; } = "{{name}}: {{message}}";
    public string Grammar { get; set; } = "";

    // Sampling Parameters
    public double Temperature { get; set; } = 0.7;
    public int TopK { get; set; } = 40;
    public double TopP { get; set; } = 0.95;
    public double MinP { get; set; } = 0.05;
    public double TfsZ { get; set; } = 1.0;
    public double TypicalP { get; set; } = 1.0;

    // Penalty Parameters
    public double RepeatPenalty { get; set; } = 1.1;
    public int RepeatLastN { get; set; } = 64;
    public double FrequencyPenalty { get; set; } = 0.0;
    public double PresencePenalty { get; set; } = 0.0;
    public bool PenalizeNewlines { get; set; } = false;

    // Mirostat Settings
    public int MirostatMode { get; set; } = 0; // 0=disabled, 1=v1, 2=v2
    public double MirostatTau { get; set; } = 5.0;
    public double MirostatEta { get; set; } = 0.1;

    // Advanced Settings
    public bool ShowProbabilities { get; set; } = false;
    public int Seed { get; set; } = -1;
    public int Predictions { get; set; } = -1;

    // Appearance
    public string Theme { get; set; } = "Default";
    public string Language { get; set; } = "en-US";
    public string AppLanguage { get; set; } = "English"; // UI Language for localization

    // Security
    public bool PasswordProtection { get; set; } = false;
    public string PasswordHash { get; set; } = "";

    // Voice Settings
    public bool VoiceEnabled { get; set; } = false;
    public bool SpeechToText { get; set; } = false;
    public bool TextToSpeech { get; set; } = false;
    public string VoiceLanguage { get; set; } = "en-US";
    public string SelectedVoice { get; set; } = "";
    public bool VoiceActivation { get; set; } = false;
    public double VoiceSpeed { get; set; } = 1.0;

    // Advanced Features
    public bool EnableFileUpload { get; set; } = false;
    public bool EnableTerminalAccess { get; set; } = false;
    public bool EnableScreenAccess { get; set; } = false;
    public bool EnableImageUpload { get; set; } = false;
    public bool EnableTools { get; set; } = true; // AI Tools enabled by default

    // Probability Settings
    public double MinProbability { get; set; } = 0.0;
    public int ProbabilityCount { get; set; } = 5;

    // Data Storage Settings
    public string DataStoragePath { get; set; } = "";

    // External LLM Settings
    public bool UseExternalLLM { get; set; } = false;
    public string ExternalLLMProvider { get; set; } = "Grok"; // Grok, OpenAI, Anthropic, Custom
    public string ExternalLLMModel { get; set; } = "grok-3-mini"; // Default model
    public string ExternalLLMEndpoint { get; set; } = "https://api.x.ai/v1/chat/completions"; // Grok API endpoint
}

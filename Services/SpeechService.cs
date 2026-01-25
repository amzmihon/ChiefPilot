using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Windows.Media.Core;
using Windows.Media.Playback;
using Windows.Media.SpeechRecognition;
using Windows.Media.SpeechSynthesis;

namespace ChiefPilot.Services;

/// <summary>
/// Service for Text-to-Speech (TTS) and Speech-to-Text (STT) using Windows native APIs.
/// Works on Windows 10 and 11 without any external dependencies.
/// </summary>
public class SpeechService : IDisposable
{
    private readonly SpeechSynthesizer _synthesizer;
    private MediaPlayer? _mediaPlayer;
    private SpeechRecognizer? _recognizer;
    private bool _isListening;
    private bool _isDisposed;

    /// <summary>
    /// Event fired when speech recognition produces a result
    /// </summary>
    public event EventHandler<string>? SpeechRecognized;

    /// <summary>
    /// Event fired when speech recognition status changes
    /// </summary>
    public event EventHandler<bool>? ListeningStateChanged;

    /// <summary>
    /// Event fired when TTS starts/stops speaking
    /// </summary>
    public event EventHandler<bool>? SpeakingStateChanged;

    /// <summary>
    /// Available voices for TTS
    /// </summary>
    public IReadOnlyList<VoiceInformation> AvailableVoices => SpeechSynthesizer.AllVoices.ToList();

    /// <summary>
    /// Currently selected voice
    /// </summary>
    public VoiceInformation? SelectedVoice
    {
        get => _synthesizer.Voice;
        set
        {
            if (value != null)
                _synthesizer.Voice = value;
        }
    }

    /// <summary>
    /// Whether currently listening for speech
    /// </summary>
    public bool IsListening => _isListening;

    /// <summary>
    /// Whether currently speaking
    /// </summary>
    public bool IsSpeaking => _mediaPlayer?.PlaybackSession?.PlaybackState == MediaPlaybackState.Playing;

    public SpeechService()
    {
        _synthesizer = new SpeechSynthesizer();
        _mediaPlayer = new MediaPlayer();
        
        // Try to load saved voice from settings
        var savedVoice = App.SettingsService?.SelectedVoice;
        if (!string.IsNullOrEmpty(savedVoice))
        {
            SetVoiceByName(savedVoice);
        }
        else
        {
            // Set default voice (prefer natural voices if available)
            var preferredVoice = SpeechSynthesizer.AllVoices
                .FirstOrDefault(v => v.DisplayName.Contains("Natural") || v.DisplayName.Contains("Neural"))
                ?? SpeechSynthesizer.DefaultVoice;
            
            if (preferredVoice != null)
                _synthesizer.Voice = preferredVoice;
        }
    }


    #region Text-to-Speech (TTS)

    /// <summary>
    /// Speak text using Windows TTS
    /// </summary>
    /// <param name="text">Text to speak</param>
    /// <param name="cancelPrevious">Cancel any currently playing speech</param>
    public async Task SpeakAsync(string text, bool cancelPrevious = true)
    {
        if (string.IsNullOrWhiteSpace(text)) return;

        try
        {
            if (cancelPrevious)
            {
                StopSpeaking();
            }

            // Generate speech stream
            var stream = await _synthesizer.SynthesizeTextToStreamAsync(text);
            
            // Create media source and play
            var mediaSource = MediaSource.CreateFromStream(stream, stream.ContentType);
            
            _mediaPlayer ??= new MediaPlayer();
            _mediaPlayer.Source = mediaSource;
            
            // Notify speaking started
            SpeakingStateChanged?.Invoke(this, true);
            
            // Play and wait for completion
            var tcs = new TaskCompletionSource<bool>();
            
            void OnMediaEnded(MediaPlayer sender, object args)
            {
                _mediaPlayer.MediaEnded -= OnMediaEnded;
                SpeakingStateChanged?.Invoke(this, false);
                tcs.TrySetResult(true);
            }
            
            _mediaPlayer.MediaEnded += OnMediaEnded;
            _mediaPlayer.Play();
            
            await tcs.Task;
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"TTS Error: {ex.Message}");
            SpeakingStateChanged?.Invoke(this, false);
        }
    }

    /// <summary>
    /// Speak text with SSML markup for more control
    /// </summary>
    /// <param name="ssml">SSML formatted text</param>
    public async Task SpeakSsmlAsync(string ssml)
    {
        if (string.IsNullOrWhiteSpace(ssml)) return;

        try
        {
            StopSpeaking();

            var stream = await _synthesizer.SynthesizeSsmlToStreamAsync(ssml);
            var mediaSource = MediaSource.CreateFromStream(stream, stream.ContentType);
            
            _mediaPlayer ??= new MediaPlayer();
            _mediaPlayer.Source = mediaSource;
            
            SpeakingStateChanged?.Invoke(this, true);
            
            var tcs = new TaskCompletionSource<bool>();
            
            void OnMediaEnded(MediaPlayer sender, object args)
            {
                _mediaPlayer.MediaEnded -= OnMediaEnded;
                SpeakingStateChanged?.Invoke(this, false);
                tcs.TrySetResult(true);
            }
            
            _mediaPlayer.MediaEnded += OnMediaEnded;
            _mediaPlayer.Play();
            
            await tcs.Task;
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"TTS SSML Error: {ex.Message}");
            SpeakingStateChanged?.Invoke(this, false);
        }
    }

    /// <summary>
    /// Stop any currently playing speech
    /// </summary>
    public void StopSpeaking()
    {
        try
        {
            _mediaPlayer?.Pause();
            SpeakingStateChanged?.Invoke(this, false);
        }
        catch { }
    }

    /// <summary>
    /// Set the speech rate (0.5 = half speed, 2.0 = double speed)
    /// </summary>
    public void SetSpeechRate(double rate)
    {
        // Rate is controlled via SSML, but we can adjust playback rate
        if (_mediaPlayer != null)
        {
            _mediaPlayer.PlaybackSession.PlaybackRate = Math.Clamp(rate, 0.5, 2.0);
        }
    }

    /// <summary>
    /// Set voice by name
    /// </summary>
    public bool SetVoiceByName(string voiceName)
    {
        var voice = SpeechSynthesizer.AllVoices
            .FirstOrDefault(v => v.DisplayName.Equals(voiceName, StringComparison.OrdinalIgnoreCase)
                              || v.Id.Contains(voiceName, StringComparison.OrdinalIgnoreCase));
        
        if (voice != null)
        {
            _synthesizer.Voice = voice;
            return true;
        }
        return false;
    }

    /// <summary>
    /// Get list of available voice names
    /// </summary>
    public List<string> GetAvailableVoiceNames()
    {
        return SpeechSynthesizer.AllVoices
            .Select(v => v.DisplayName)
            .ToList();
    }

    #endregion

    #region Speech-to-Text (STT)

    /// <summary>
    /// Request microphone access permission
    /// </summary>
    public static async Task<bool> RequestMicrophonePermissionAsync()
    {
        try
        {
            // Request microphone access by checking device access status
            var deviceAccessInfo = Windows.Devices.Enumeration.DeviceAccessInformation
                .CreateFromDeviceClass(Windows.Devices.Enumeration.DeviceClass.AudioCapture);
            
            var accessStatus = deviceAccessInfo.CurrentStatus;
            
            if (accessStatus == Windows.Devices.Enumeration.DeviceAccessStatus.Allowed)
            {
                return true;
            }
            
            // Try to request access by initializing MediaCapture
            // This will prompt the user for permission if not already granted
            var capture = new Windows.Media.Capture.MediaCapture();
            var settings = new Windows.Media.Capture.MediaCaptureInitializationSettings
            {
                StreamingCaptureMode = Windows.Media.Capture.StreamingCaptureMode.Audio
            };
            
            await capture.InitializeAsync(settings);
            capture.Dispose();
            
            return true;
        }
        catch (UnauthorizedAccessException)
        {
            return false;
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Microphone permission error: {ex.Message}");
            // Even if this fails, try to continue - the speech recognizer might still work
            return true;
        }
    }

    /// <summary>
    /// Initialize speech recognizer (call once before using STT)
    /// </summary>
    public async Task<bool> InitializeSpeechRecognitionAsync(string language = "en-US")
    {
        try
        {
            // First, check/request microphone permission
            var hasPermission = await RequestMicrophonePermissionAsync();
            if (!hasPermission)
            {
                LastError = "Microphone access denied. Please allow microphone access in Windows Settings > Privacy > Microphone.";
                System.Diagnostics.Debug.WriteLine(LastError);
                return false;
            }
            
            // Dispose existing recognizer
            if (_recognizer != null)
            {
                _recognizer.Dispose();
                _recognizer = null;
            }

            // Check if Online Speech Recognition is enabled (required for dictation)
            // If not, we'll fall back to offline recognition
            
            // Create recognizer with specified language
            var supportedLanguage = SpeechRecognizer.SupportedTopicLanguages
                .FirstOrDefault(l => l.LanguageTag.StartsWith(language, StringComparison.OrdinalIgnoreCase))
                ?? SpeechRecognizer.SystemSpeechLanguage;

            if (supportedLanguage == null)
            {
                LastError = $"Language '{language}' is not supported for speech recognition.";
                return false;
            }

            _recognizer = new SpeechRecognizer(supportedLanguage);

            // Use dictation grammar for free-form speech
            var dictationConstraint = new SpeechRecognitionTopicConstraint(
                SpeechRecognitionScenario.Dictation, "dictation");
            _recognizer.Constraints.Add(dictationConstraint);

            // Set timeouts
            _recognizer.Timeouts.InitialSilenceTimeout = TimeSpan.FromSeconds(10);
            _recognizer.Timeouts.EndSilenceTimeout = TimeSpan.FromSeconds(1.5);
            _recognizer.Timeouts.BabbleTimeout = TimeSpan.FromSeconds(0); // No babble timeout

            // Compile constraints
            var compilationResult = await _recognizer.CompileConstraintsAsync();
            
            if (compilationResult.Status != SpeechRecognitionResultStatus.Success)
            {
                LastError = $"Speech recognition initialization failed: {compilationResult.Status}. " +
                           "Please ensure Online Speech Recognition is enabled in Windows Settings > Privacy > Speech.";
                System.Diagnostics.Debug.WriteLine($"STT Compilation failed: {compilationResult.Status}");
                return false;
            }

            // Set up continuous recognition events
            _recognizer.ContinuousRecognitionSession.ResultGenerated += OnSpeechResultGenerated;
            _recognizer.ContinuousRecognitionSession.Completed += OnSpeechRecognitionCompleted;

            LastError = null;
            return true;
        }
        catch (Exception ex) when (ex.HResult == unchecked((int)0x80045509))
        {
            // This error means speech recognition is not supported or privacy settings block it
            LastError = "Speech recognition is disabled. Please enable it in Windows Settings > Privacy > Speech, and turn on 'Online speech recognition'.";
            System.Diagnostics.Debug.WriteLine($"STT Privacy Error: {ex.Message}");
            return false;
        }
        catch (Exception ex)
        {
            LastError = $"Speech recognition error: {ex.Message}";
            System.Diagnostics.Debug.WriteLine($"STT Init Error: {ex.Message}");
            return false;
        }
    }

    /// <summary>
    /// Last error message (for displaying to user)
    /// </summary>
    public string? LastError { get; private set; }

    /// <summary>
    /// Start listening for speech (continuous recognition)
    /// </summary>
    public async Task<bool> StartListeningAsync()
    {
        if (_recognizer == null)
        {
            var initialized = await InitializeSpeechRecognitionAsync();
            if (!initialized) return false;
        }

        if (_isListening) return true;

        try
        {
            await _recognizer!.ContinuousRecognitionSession.StartAsync();
            _isListening = true;
            ListeningStateChanged?.Invoke(this, true);
            return true;
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"STT Start Error: {ex.Message}");
            _isListening = false;
            return false;
        }
    }

    /// <summary>
    /// Stop listening for speech
    /// </summary>
    public async Task StopListeningAsync()
    {
        if (!_isListening || _recognizer == null) return;

        try
        {
            await _recognizer.ContinuousRecognitionSession.StopAsync();
        }
        catch { }
        finally
        {
            _isListening = false;
            ListeningStateChanged?.Invoke(this, false);
        }
    }

    /// <summary>
    /// Perform single-shot speech recognition (listen for one phrase)
    /// </summary>
    /// <param name="timeoutSeconds">Timeout in seconds</param>
    /// <returns>Recognized text, or null if failed/timeout</returns>
    public async Task<string?> RecognizeOnceAsync(int timeoutSeconds = 10)
    {
        if (_recognizer == null)
        {
            var initialized = await InitializeSpeechRecognitionAsync();
            if (!initialized) return null;
        }

        try
        {
            ListeningStateChanged?.Invoke(this, true);
            
            // Set timeout
            _recognizer!.Timeouts.InitialSilenceTimeout = TimeSpan.FromSeconds(timeoutSeconds);
            _recognizer.Timeouts.EndSilenceTimeout = TimeSpan.FromSeconds(1.5);

            var result = await _recognizer.RecognizeAsync();
            
            ListeningStateChanged?.Invoke(this, false);

            if (result.Status == SpeechRecognitionResultStatus.Success && 
                result.Confidence != SpeechRecognitionConfidence.Rejected)
            {
                return result.Text;
            }

            return null;
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"STT Recognition Error: {ex.Message}");
            ListeningStateChanged?.Invoke(this, false);
            return null;
        }
    }

    private void OnSpeechResultGenerated(SpeechContinuousRecognitionSession sender, 
        SpeechContinuousRecognitionResultGeneratedEventArgs args)
    {
        if (args.Result.Status == SpeechRecognitionResultStatus.Success &&
            args.Result.Confidence != SpeechRecognitionConfidence.Rejected &&
            !string.IsNullOrWhiteSpace(args.Result.Text))
        {
            SpeechRecognized?.Invoke(this, args.Result.Text);
        }
    }

    private void OnSpeechRecognitionCompleted(SpeechContinuousRecognitionSession sender,
        SpeechContinuousRecognitionCompletedEventArgs args)
    {
        _isListening = false;
        ListeningStateChanged?.Invoke(this, false);
        
        if (args.Status != SpeechRecognitionResultStatus.Success)
        {
            System.Diagnostics.Debug.WriteLine($"STT Completed with status: {args.Status}");
        }
    }

    /// <summary>
    /// Check if speech recognition is available on this system
    /// </summary>
    public static async Task<bool> IsSpeechRecognitionAvailableAsync()
    {
        try
        {
            // Check if there's a speech recognizer available
            using var testRecognizer = new SpeechRecognizer();
            var result = await testRecognizer.CompileConstraintsAsync();
            return result.Status == SpeechRecognitionResultStatus.Success;
        }
        catch
        {
            return false;
        }
    }

    /// <summary>
    /// Get supported STT languages
    /// </summary>
    public static List<string> GetSupportedLanguages()
    {
        return SpeechRecognizer.SupportedTopicLanguages
            .Select(l => l.LanguageTag)
            .ToList();
    }

    #endregion

    public void Dispose()
    {
        if (_isDisposed) return;
        _isDisposed = true;

        try
        {
            StopSpeaking();
            _ = StopListeningAsync();
            
            _mediaPlayer?.Dispose();
            _mediaPlayer = null;
            
            _recognizer?.Dispose();
            _recognizer = null;
            
            _synthesizer?.Dispose();
        }
        catch { }

        GC.SuppressFinalize(this);
    }
}

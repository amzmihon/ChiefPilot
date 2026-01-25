using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Navigation;
using ChiefPilot.ViewModels;
using ChiefPilot.Services;
using Windows.ApplicationModel.DataTransfer;
using Windows.System;
using Windows.Storage.Pickers;
using System.Runtime.InteropServices;

namespace ChiefPilot.Pages;

/// <summary>
/// Chat Page with modern Windows 11 UI
/// </summary>
public sealed partial class ChatPage : Page
{
    // P/Invoke for simulating keyboard input (Win + H for Voice Typing)
    [DllImport("user32.dll", SetLastError = true)]
    private static extern void keybd_event(byte bVk, byte bScan, uint dwFlags, nuint dwExtraInfo);
    
    private const byte VK_LWIN = 0x5B;  // Left Windows key
    private const byte VK_H = 0x48;     // H key
    private const uint KEYEVENTF_KEYUP = 0x0002;

    public ChatViewModel ViewModel { get; }
    private bool _isServerReady;
    private bool _isFeaturesMenuOpen;
    private bool _isRecording;
    private bool _isVoiceCallActive;
    private bool _isFirstLoad = true;
    private bool _isSpeechInitialized;

    public ChatPage()
    {
        this.InitializeComponent();
        ViewModel = new ChatViewModel();
        DataContext = ViewModel;
        
        Loaded += ChatPage_Loaded;
        Unloaded += ChatPage_Unloaded;
        
        // Subscribe to tool execution events
        if (App.BitNetService?.ToolService != null)
        {
            App.BitNetService.ToolService.ToolExecutionStatusChanged += OnToolExecutionStatusChanged;
        }
    }

    private void ChatPage_Unloaded(object sender, RoutedEventArgs e)
    {
        // Unsubscribe from tool execution events
        if (App.BitNetService?.ToolService != null)
        {
            App.BitNetService.ToolService.ToolExecutionStatusChanged -= OnToolExecutionStatusChanged;
        }
    }

    private void OnToolExecutionStatusChanged(object? sender, ToolExecutionEventArgs e)
    {
        // Update UI on the dispatcher thread
        DispatcherQueue.TryEnqueue(() =>
        {
            switch (e.Status)
            {
                case ToolExecutionStatus.Starting:
                    ToolStatusText.Text = $"ChiefPilot is {e.DisplayName}...";
                    ToolStatusIndicator.Visibility = Visibility.Visible;
                    break;
                    
                case ToolExecutionStatus.Completed:
                case ToolExecutionStatus.Failed:
                    // Hide after a brief delay to show completion
                    _ = HideToolStatusAfterDelay();
                    break;
            }
        });
    }

    private async Task HideToolStatusAfterDelay()
    {
        await Task.Delay(800);
        DispatcherQueue.TryEnqueue(() =>
        {
            ToolStatusIndicator.Visibility = Visibility.Collapsed;
        });
    }

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        
        // Always refresh feature visibility when navigating to this page
        UpdateFeatureButtonsVisibility();
        
        // Check if we're loading a specific session from history
        if (e.Parameter is string sessionId && !string.IsNullOrEmpty(sessionId))
        {
            ViewModel.LoadSession(sessionId);
        }
    }

    private async void ChatPage_Loaded(object sender, RoutedEventArgs e)
    {
        // Setup feature button visibility based on settings
        UpdateFeatureButtonsVisibility();
        
        if (_isFirstLoad)
        {
            _isFirstLoad = false;
            
            // Disable send until server is ready
            SendButton.IsEnabled = false;
            MessageInput.PlaceholderText = "Waiting for server...";
            
            // Check server health
            await CheckServerReadyAsync();
        }
        
        MessageInput.Focus(FocusState.Programmatic);
    }

    private void UpdateFeatureButtonsVisibility()
    {
        var s = App.SettingsService;
        
        // Check if any attachment feature is enabled
        bool hasAttachmentFeatures = s.EnableImageUpload || s.EnableFileUpload || 
                                      s.EnableTerminalAccess || s.EnableScreenAccess;
        
        // Show/hide Plus button
        PlusButton.Visibility = hasAttachmentFeatures ? Visibility.Visible : Visibility.Collapsed;
        
        // Show/hide individual menu items
        UploadImageMenuItem.Visibility = s.EnableImageUpload ? Visibility.Visible : Visibility.Collapsed;
        UploadFileMenuItem.Visibility = s.EnableFileUpload ? Visibility.Visible : Visibility.Collapsed;
        TerminalMenuItem.Visibility = s.EnableTerminalAccess ? Visibility.Visible : Visibility.Collapsed;
        ScreenAccessMenuItem.Visibility = s.EnableScreenAccess ? Visibility.Visible : Visibility.Collapsed;
        
        // Show/hide voice buttons
        MicButton.Visibility = s.SpeechToText ? Visibility.Visible : Visibility.Collapsed;
        VoiceCallButton.Visibility = s.VoiceEnabled ? Visibility.Visible : Visibility.Collapsed;
    }

    private void PlusButton_Click(object sender, RoutedEventArgs e)
    {
        _isFeaturesMenuOpen = !_isFeaturesMenuOpen;
        FeaturesMenu.Visibility = _isFeaturesMenuOpen ? Visibility.Visible : Visibility.Collapsed;
        
        // Rotate the plus icon
        if (PlusButton.Content is FontIcon icon)
        {
            icon.Glyph = _isFeaturesMenuOpen ? "\uE711" : "\uE710"; // X or +
        }
    }

    private void CloseFeaturesMenu()
    {
        _isFeaturesMenuOpen = false;
        FeaturesMenu.Visibility = Visibility.Collapsed;
        if (PlusButton.Content is FontIcon icon)
        {
            icon.Glyph = "\uE710"; // +
        }
    }

    private async void UploadImage_Click(object sender, RoutedEventArgs e)
    {
        CloseFeaturesMenu();
        
        var picker = new FileOpenPicker();
        picker.SuggestedStartLocation = PickerLocationId.PicturesLibrary;
        picker.FileTypeFilter.Add(".jpg");
        picker.FileTypeFilter.Add(".jpeg");
        picker.FileTypeFilter.Add(".png");
        picker.FileTypeFilter.Add(".gif");
        picker.FileTypeFilter.Add(".bmp");
        picker.FileTypeFilter.Add(".webp");
        
        // Get the window handle for the picker
        var hwnd = WinRT.Interop.WindowNative.GetWindowHandle(MainWindow.Instance);
        WinRT.Interop.InitializeWithWindow.Initialize(picker, hwnd);
        
        var file = await picker.PickSingleFileAsync();
        if (file != null)
        {
            // TODO: Process image and add to context
            MessageInput.Text += $"[Image: {file.Name}] ";
            MessageInput.Focus(FocusState.Programmatic);
        }
    }

    private async void UploadFile_Click(object sender, RoutedEventArgs e)
    {
        CloseFeaturesMenu();
        
        var picker = new FileOpenPicker();
        picker.SuggestedStartLocation = PickerLocationId.DocumentsLibrary;
        picker.FileTypeFilter.Add(".txt");
        picker.FileTypeFilter.Add(".pdf");
        picker.FileTypeFilter.Add(".doc");
        picker.FileTypeFilter.Add(".docx");
        picker.FileTypeFilter.Add(".md");
        picker.FileTypeFilter.Add(".json");
        picker.FileTypeFilter.Add(".xml");
        picker.FileTypeFilter.Add(".csv");
        picker.FileTypeFilter.Add("*");
        
        var hwnd = WinRT.Interop.WindowNative.GetWindowHandle(MainWindow.Instance);
        WinRT.Interop.InitializeWithWindow.Initialize(picker, hwnd);
        
        var file = await picker.PickSingleFileAsync();
        if (file != null)
        {
            // TODO: Read file content and add to context
            MessageInput.Text += $"[File: {file.Name}] ";
            MessageInput.Focus(FocusState.Programmatic);
        }
    }

    private void Terminal_Click(object sender, RoutedEventArgs e)
    {
        CloseFeaturesMenu();
        MessageInput.Text = "/terminal ";
        MessageInput.Focus(FocusState.Programmatic);
        MessageInput.SelectionStart = MessageInput.Text.Length;
    }

    private void ScreenAccess_Click(object sender, RoutedEventArgs e)
    {
        CloseFeaturesMenu();
        MessageInput.Text = "/screen ";
        MessageInput.Focus(FocusState.Programmatic);
        MessageInput.SelectionStart = MessageInput.Text.Length;
    }

    private void MoreOptions_Click(object sender, RoutedEventArgs e)
    {
        CloseFeaturesMenu();
        // Navigate to settings
        MainWindow.Instance?.NavigateToSettings();
    }

    private void MicButton_Click(object sender, RoutedEventArgs e)
    {
        // Check if STT is enabled in settings
        if (!App.SettingsService.SpeechToText)
        {
            ViewModel.Messages.Add(new ChatMessageViewModel(
                "?? Speech-to-Text is disabled. Enable it in Settings ? Voice & Language ? Speech-to-Text.",
                "assistant"));
            return;
        }
        
        // Focus the message input first so voice typing goes there
        MessageInput.Focus(FocusState.Programmatic);
        
        // Small delay to ensure focus is set
        _ = Task.Delay(50).ContinueWith(_ =>
        {
            DispatcherQueue.TryEnqueue(() =>
            {
                // Simulate Win + H to open Windows Voice Typing
                // This opens the voice typing overlay seamlessly
                OpenWindowsVoiceTyping();
            });
        });
    }

    /// <summary>
    /// Opens Windows Voice Typing by simulating Win + H keyboard shortcut
    /// This provides a seamless voice typing experience using Windows built-in feature
    /// </summary>
    private void OpenWindowsVoiceTyping()
    {
        try
        {
            // Press Win key down
            keybd_event(VK_LWIN, 0, 0, 0);
            // Press H key down
            keybd_event(VK_H, 0, 0, 0);
            // Release H key
            keybd_event(VK_H, 0, KEYEVENTF_KEYUP, 0);
            // Release Win key
            keybd_event(VK_LWIN, 0, KEYEVENTF_KEYUP, 0);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Voice typing error: {ex.Message}");
            ViewModel.Messages.Add(new ChatMessageViewModel(
                "?? Could not start voice typing. Please try pressing Win + H manually.",
                "assistant"));
        }
    }

    private async void VoiceCall_Click(object sender, RoutedEventArgs e)
    {
        // Check if TTS is enabled
        if (!App.SettingsService.TextToSpeech)
        {
            ViewModel.Messages.Add(new ChatMessageViewModel(
                "?? Text-to-Speech is disabled. Enable it in Settings ? Voice & Language ? Text-to-Speech.",
                "assistant"));
            return;
        }
        
        _isVoiceCallActive = !_isVoiceCallActive;


        
        if (_isVoiceCallActive)
        {
            // Start voice conversation
            VoiceCallButton.Background = new SolidColorBrush(Microsoft.UI.Colors.Green);
            
            var welcomeMessage = "Voice conversation started. I'll speak my responses. Click the button again to stop.";
            ViewModel.Messages.Add(new ChatMessageViewModel(welcomeMessage, "assistant"));
            
            // Speak the welcome message
            await App.SpeechService.SpeakAsync(welcomeMessage);
        }
        else
        {
            // End voice conversation
            VoiceCallButton.Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent);
            App.SpeechService.StopSpeaking();
            
            ViewModel.Messages.Add(new ChatMessageViewModel(
                "Voice conversation ended.",
                "assistant"));
        }
    }

    private async Task CheckServerReadyAsync()
    {
        // Poll until server is ready
        for (int i = 0; i < 120; i++) // Max 60 seconds
        {
            try
            {
                var isReady = await App.BitNetService.CheckServerHealthAsync();
                if (isReady)
                {
                    _isServerReady = true;
                    SendButton.IsEnabled = true;
                    MessageInput.PlaceholderText = "Type a message...";
                    return;
                }
            }
            catch { }
            
            await Task.Delay(500);
        }
        
        // Server failed to become ready
        MessageInput.PlaceholderText = "Server unavailable. Check if llama-server is running.";
        ViewModel.Messages.Add(new ChatMessageViewModel(
            "?? Could not connect to the BitNet server. Please ensure llama-server.exe is running on port 9999.",
            "assistant"));
    }

    private async void SendButton_Click(object sender, RoutedEventArgs e)
    {
        await SendMessageAsync();
    }

    private async void MessageInput_PreviewKeyDown(object sender, KeyRoutedEventArgs e)
    {
        // Check if Enter is pressed
        if (e.Key == VirtualKey.Enter)
        {
            var shiftState = Microsoft.UI.Input.InputKeyboardSource.GetKeyStateForCurrentThread(VirtualKey.Shift);
            bool isShiftPressed = shiftState.HasFlag(Windows.UI.Core.CoreVirtualKeyStates.Down);
            
            if (isShiftPressed)
            {
                // Shift+Enter: Insert new line
                e.Handled = true;
                var selectionStart = MessageInput.SelectionStart;
                var text = MessageInput.Text ?? "";
                MessageInput.Text = text.Insert(selectionStart, "\r\n");
                MessageInput.SelectionStart = selectionStart + 2;
            }
            else
            {
                // Enter or Ctrl+Enter: Send message
                e.Handled = true;
                await SendMessageAsync();
            }
        }
    }

    private async Task SendMessageAsync()
    {
        if (!_isServerReady)
        {
            await CheckServerReadyAsync();
            if (!_isServerReady) return;
        }
        
        var message = MessageInput.Text?.Trim();
        if (string.IsNullOrEmpty(message)) return;

        MessageInput.Text = "";
        MessageInput.IsEnabled = false;
        SendButton.IsEnabled = false;
        TypingIndicator.Visibility = Visibility.Visible;

        try
        {
            await ViewModel.SendMessageAsync(message);
            
            // Auto-read AI response if TTS is enabled in settings
            if (App.SettingsService.TextToSpeech)
            {
                // Get the last assistant message
                var lastMessage = ViewModel.Messages.LastOrDefault(m => !m.IsUser);
                if (lastMessage != null && !string.IsNullOrWhiteSpace(lastMessage.Content))
                {
                    // Don't speak error messages or very long responses
                    if (!lastMessage.Content.StartsWith("??") && lastMessage.Content.Length < 3000)
                    {
                        await App.SpeechService.SpeakAsync(lastMessage.Content);
                    }
                }
            }
        }
        finally
        {
            TypingIndicator.Visibility = Visibility.Collapsed;
            MessageInput.IsEnabled = true;
            SendButton.IsEnabled = true;
            MessageInput.Focus(FocusState.Programmatic);
        }
    }

    private void CopyButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button button && button.Tag is string content)
        {
            var dataPackage = new DataPackage();
            dataPackage.SetText(content);
            Clipboard.SetContent(dataPackage);
            
            // Show brief confirmation
            button.Content = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = 6,
                Children =
                {
                    new FontIcon { Glyph = "\uE8FB", FontFamily = new Microsoft.UI.Xaml.Media.FontFamily("Segoe Fluent Icons"), FontSize = 12 },
                    new TextBlock { Text = "Copied!", FontSize = 12 }
                }
            };
            
            // Reset after 2 seconds
            _ = Task.Delay(2000).ContinueWith(_ =>
            {
                DispatcherQueue.TryEnqueue(() =>
                {
                    button.Content = new StackPanel
                    {
                        Orientation = Orientation.Horizontal,
                        Spacing = 6,
                        Children =
                        {
                            new FontIcon { Glyph = "\uE8C8", FontFamily = new Microsoft.UI.Xaml.Media.FontFamily("Segoe Fluent Icons"), FontSize = 12 },
                            new TextBlock { Text = "Copy", FontSize = 12 }
                        }
                    };
                });
            });
        }
    }

    private async void SpeakButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button button && button.Tag is string content)
        {
            // Don't speak error messages or empty content
            if (string.IsNullOrWhiteSpace(content) || content.StartsWith("??"))
            {
                return;
            }

            // Check if already speaking - if so, stop
            if (App.SpeechService.IsSpeaking)
            {
                App.SpeechService.StopSpeaking();
                
                // Reset button to default state
                button.Content = new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    Spacing = 6,
                    Children =
                    {
                        new FontIcon { Glyph = "\uE767", FontFamily = new Microsoft.UI.Xaml.Media.FontFamily("Segoe Fluent Icons"), FontSize = 12 },
                        new TextBlock { Text = "Speak", FontSize = 12 }
                    }
                };
                return;
            }

            // Show "Speaking..." state
            button.Content = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = 6,
                Children =
                {
                    new FontIcon { Glyph = "\uE71A", FontFamily = new Microsoft.UI.Xaml.Media.FontFamily("Segoe Fluent Icons"), FontSize = 12 }, // Stop icon
                    new TextBlock { Text = "Stop", FontSize = 12 }
                }
            };

            try
            {
                // Speak the content
                await App.SpeechService.SpeakAsync(content);
            }
            finally
            {
                // Reset button after speaking completes
                DispatcherQueue.TryEnqueue(() =>
                {
                    button.Content = new StackPanel
                    {
                        Orientation = Orientation.Horizontal,
                        Spacing = 6,
                        Children =
                        {
                            new FontIcon { Glyph = "\uE767", FontFamily = new Microsoft.UI.Xaml.Media.FontFamily("Segoe Fluent Icons"), FontSize = 12 },
                            new TextBlock { Text = "Speak", FontSize = 12 }
                        }
                    };
                });
            }
        }
    }
}

/// <summary>
/// Template selector for chat messages
/// </summary>
public class ChatMessageTemplateSelector : DataTemplateSelector
{
    public DataTemplate? UserTemplate { get; set; }
    public DataTemplate? AssistantTemplate { get; set; }

    protected override DataTemplate? SelectTemplateCore(object item)
    {
        if (item is ChatMessageViewModel message)
        {
            return message.IsUser ? UserTemplate : AssistantTemplate;
        }
        return base.SelectTemplateCore(item);
    }

    protected override DataTemplate? SelectTemplateCore(object item, DependencyObject container)
    {
        return SelectTemplateCore(item);
    }
}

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

namespace ChiefPilot.Pages;

/// <summary>
/// Chat Page with modern Windows 11 UI
/// </summary>
public sealed partial class ChatPage : Page
{
    public ChatViewModel ViewModel { get; }
    private bool _isServerReady;
    private bool _isFeaturesMenuOpen;
    private bool _isRecording;
    private bool _isVoiceCallActive;
    private bool _isFirstLoad = true;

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
        _isRecording = !_isRecording;
        
        if (_isRecording)
        {
            // Start recording
            MicIcon.Glyph = "\uE720"; // Mic icon
            MicButton.Background = new SolidColorBrush(Microsoft.UI.Colors.Red);
            MessageInput.PlaceholderText = "Listening...";
            // TODO: Implement actual STT
        }
        else
        {
            // Stop recording
            MicIcon.Glyph = "\uE720";
            MicButton.Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent);
            MessageInput.PlaceholderText = "Type a message...";
            // TODO: Process recorded audio
        }
    }

    private void VoiceCall_Click(object sender, RoutedEventArgs e)
    {
        _isVoiceCallActive = !_isVoiceCallActive;
        
        if (_isVoiceCallActive)
        {
            // Start voice conversation
            VoiceCallButton.Background = new SolidColorBrush(Microsoft.UI.Colors.Green);
            ViewModel.Messages.Add(new ChatMessageViewModel(
                "?? Voice conversation started. Speak naturally and I'll respond with voice.",
                "assistant"));
            // TODO: Implement continuous voice conversation
        }
        else
        {
            // End voice conversation
            VoiceCallButton.Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent);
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

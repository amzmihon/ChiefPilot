using Microsoft.UI;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using ChiefPilot.Pages;
using ChiefPilot.Services;
using Windows.UI;
using WinRT.Interop;

namespace ChiefPilot;

/// <summary>
/// Main Window with Mica backdrop and NavigationView shell
/// </summary>
public sealed partial class MainWindow : Window
{
    public static MainWindow? Instance { get; private set; }

    public MainWindow()
    {
        Instance = this;
        this.InitializeComponent();
        
        // Set window size
        var hWnd = WindowNative.GetWindowHandle(this);
        var windowId = Win32Interop.GetWindowIdFromWindow(hWnd);
        var appWindow = AppWindow.GetFromWindowId(windowId);
        appWindow.Resize(new Windows.Graphics.SizeInt32(1400, 900));
        
        // Setup Mica backdrop (simplified approach)
        TrySetMicaBackdrop();
        
        // Setup custom title bar
        ExtendsContentIntoTitleBar = true;
        SetTitleBar(AppTitleBar);
        
        // Apply saved theme
        ApplySavedTheme();
        
        // Load the correct logo based on theme
        UpdateAppLogo();
        
        // Subscribe to language changes
        LocalizationService.Instance.LanguageChanged += OnLanguageChanged;
        UpdateLocalizedUI();
        
        // Initialize server health check
        _ = CheckServerHealthAsync();
    }
    
    private void OnLanguageChanged(object? sender, EventArgs e)
    {
        // Update UI on the dispatcher thread
        DispatcherQueue.TryEnqueue(() => UpdateLocalizedUI());
    }
    
    private void UpdateLocalizedUI()
    {
        var loc = LocalizationService.Instance;
        
        // Update navigation items - use plain strings and let Windows handle font fallback
        foreach (var item in NavView.MenuItems)
        {
            if (item is NavigationViewItem navItem)
            {
                var tag = navItem.Tag?.ToString();
                navItem.Content = tag switch
                {
                    "chat" => loc["Nav_Chat"],
                    "history" => loc["Nav_History"],
                    _ => navItem.Content
                };
            }
        }
        
        foreach (var item in NavView.FooterMenuItems)
        {
            if (item is NavigationViewItem navItem)
            {
                var tag = navItem.Tag?.ToString();
                navItem.Content = tag switch
                {
                    "server" => loc["Nav_Server"],
                    _ => navItem.Content
                };
            }
        }
        
        // Update Settings item in NavigationView
        if (NavView.SettingsItem is NavigationViewItem settingsItem)
        {
            settingsItem.Content = loc["Nav_Settings"];
        }
        
        // Update status text
        StatusText.Text = StatusText.Text == "Connected" || StatusText.Text == loc["Common_Connected"]
            ? loc["Common_Connected"]
            : loc["Common_Disconnected"];
    }

    private bool TrySetMicaBackdrop()
    {
        // Use the simpler SystemBackdrop property for WinUI 3 1.3+
        if (Microsoft.UI.Composition.SystemBackdrops.MicaController.IsSupported())
        {
            this.SystemBackdrop = new MicaBackdrop() { Kind = Microsoft.UI.Composition.SystemBackdrops.MicaKind.BaseAlt };
            return true;
        }
        
        // Fallback to default
        return false;
    }

    private void ApplySavedTheme()
    {
        var theme = App.SettingsService?.Theme ?? "Default";
        SetTheme(theme);
        
        // Listen for system theme changes when using "Default" theme
        if (Content is FrameworkElement rootElement)
        {
            rootElement.ActualThemeChanged += (s, e) => UpdateAppLogo();
        }
    }

    public void SetTheme(string theme)
    {
        if (Content is FrameworkElement rootElement)
        {
            rootElement.RequestedTheme = theme switch
            {
                "Light" => ElementTheme.Light,
                "Dark" => ElementTheme.Dark,
                _ => ElementTheme.Default
            };
            
            // Update logo when theme changes
            UpdateAppLogo();
        }
    }
    
    /// <summary>
    /// Updates the app logo based on current theme
    /// </summary>
    private void UpdateAppLogo()
    {
        try
        {
            // Determine if we're in dark or light theme
            bool isDarkTheme = IsDarkTheme();
            
            // Select the appropriate logo file
            string logoFileName = isDarkTheme ? "logo-dark.png" : "logo-light.png";
            
            // Get the path to the Assets folder
            string assetsPath = System.IO.Path.Combine(AppContext.BaseDirectory, "Assets", logoFileName);
            
            if (System.IO.File.Exists(assetsPath))
            {
                var bitmap = new Microsoft.UI.Xaml.Media.Imaging.BitmapImage(new Uri(assetsPath));
                AppLogo.Source = bitmap;
            }
            else
            {
                // Fallback: try ms-appx URI
                var uri = new Uri($"ms-appx:///Assets/{logoFileName}");
                var bitmap = new Microsoft.UI.Xaml.Media.Imaging.BitmapImage(uri);
                AppLogo.Source = bitmap;
            }
        }
        catch
        {
            // If logo loading fails, hide the image element
            AppLogo.Visibility = Visibility.Collapsed;
        }
    }
    
    /// <summary>
    /// Determines if the current theme is dark
    /// </summary>
    private bool IsDarkTheme()
    {
        // Check the saved theme setting first
        var savedTheme = App.SettingsService?.Theme ?? "Default";
        
        if (savedTheme == "Dark")
            return true;
        if (savedTheme == "Light")
            return false;
        
        // For "Default", check the system theme
        if (Content is FrameworkElement rootElement)
        {
            var actualTheme = rootElement.ActualTheme;
            return actualTheme == ElementTheme.Dark;
        }
        
        // Fallback: check Windows system theme
        try
        {
            using var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
            if (key != null)
            {
                var value = key.GetValue("AppsUseLightTheme");
                if (value is int intValue)
                    return intValue == 0; // 0 = dark theme
            }
        }
        catch { }
        
        return false; // Default to light theme
    }


    private void NavView_Loaded(object sender, RoutedEventArgs e)
    {
        // Navigate to Chat page by default
        NavView.SelectedItem = NavView.MenuItems[0];
        ContentFrame.Navigate(typeof(ChatPage));
    }

    private void NavView_SelectionChanged(NavigationView sender, NavigationViewSelectionChangedEventArgs args)
    {
        if (args.IsSettingsSelected)
        {
            ContentFrame.Navigate(typeof(SettingsPage));
            return;
        }

        if (args.SelectedItemContainer is NavigationViewItem item)
        {
            var tag = item.Tag?.ToString();
            switch (tag)
            {
                case "chat":
                    ContentFrame.Navigate(typeof(ChatPage));
                    break;
                case "history":
                    ContentFrame.Navigate(typeof(HistoryPage));
                    break;
                case "server":
                    // Show server info flyout or navigate
                    break;
            }
        }
    }

    private async Task CheckServerHealthAsync()
    {
        while (true)
        {
            try
            {
                var isConnected = await App.BitNetService.CheckServerHealthAsync();
                UpdateConnectionStatus(isConnected);
                UpdateLLMModeIndicator();
            }
            catch { }
            
            await Task.Delay(5000); // Check every 5 seconds
        }
    }

    private void UpdateConnectionStatus(bool isConnected)
    {
        DispatcherQueue.TryEnqueue(() =>
        {
            var loc = LocalizationService.Instance;
            
            if (isConnected)
            {
                StatusIndicator.Fill = new SolidColorBrush(Color.FromArgb(255, 166, 227, 161)); // Green
                StatusText.Text = loc["Common_Connected"];
            }
            else
            {
                StatusIndicator.Fill = new SolidColorBrush(Color.FromArgb(255, 243, 139, 168)); // Red
                StatusText.Text = loc["Common_Disconnected"];
            }
        });
    }

    private void UpdateLLMModeIndicator()
    {
        DispatcherQueue.TryEnqueue(() =>
        {
            var settings = App.SettingsService;
            var useExternal = settings?.UseExternalLLM == true && !string.IsNullOrWhiteSpace(settings?.ApiKey);
            
            if (useExternal)
            {
                LLMModePanel.Visibility = Visibility.Visible;
                var provider = settings?.ExternalLLMProvider ?? "External";
                LLMModeText.Text = provider switch
                {
                    "Grok" => "Grok API",
                    "OpenAI" => "OpenAI API",
                    "Anthropic" => "Claude API",
                    "Custom" => "Custom API",
                    _ => "External LLM"
                };
                LLMModeIcon.Foreground = new SolidColorBrush(Color.FromArgb(255, 137, 180, 250)); // Blue
                LLMModeText.Foreground = new SolidColorBrush(Color.FromArgb(255, 137, 180, 250)); // Blue
            }
            else
            {
                LLMModePanel.Visibility = Visibility.Collapsed;
            }
        });
    }

    /// <summary>
    /// Public method to refresh LLM mode indicator (call from SettingsPage when settings change)
    /// </summary>
    public void RefreshLLMModeIndicator()
    {
        UpdateLLMModeIndicator();
    }

    public void NavigateToSettings()
    {
        NavView.SelectedItem = NavView.SettingsItem;
        ContentFrame.Navigate(typeof(SettingsPage));
    }
}
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using ChiefPilot.Services;
using System.Diagnostics;
using System.IO;

namespace ChiefPilot;

/// <summary>
/// Main Application Entry Point for ChiefPilot
/// </summary>
public partial class App : Application
{
    private Window? _mainWindow;
    private static Process? _serverProcess;
    private static EngineManager? _engineManager;
    private static ChatHistoryService? _chatHistoryService;
    private static UserService? _userService;
    private static SpeechService? _speechService;
    
    // Global services accessible throughout the app
    public static BitNetService BitNetService { get; private set; } = null!;
    public static SettingsService SettingsService { get; private set; } = null!;
    public static EngineManager EngineManager => _engineManager ??= new EngineManager();
    public static ChatHistoryService ChatHistoryService => _chatHistoryService ??= new ChatHistoryService();
    public static UserService UserService => _userService ??= new UserService();
    public static LocalizationService Localization => LocalizationService.Instance;
    public static SpeechService SpeechService => _speechService ??= new SpeechService();

    public App()
    {
        this.InitializeComponent();
        this.UnhandledException += App_UnhandledException;
    }

    protected override async void OnLaunched(LaunchActivatedEventArgs args)
    {
        // Initialize services
        _userService = new UserService();
        SettingsService = new SettingsService();
        BitNetService = new BitNetService(SettingsService.ServerUrl);
        _engineManager = new EngineManager();
        _chatHistoryService = new ChatHistoryService();
        _speechService = new SpeechService();
        
        // Initialize localization from saved settings
        if (Enum.TryParse<AppLanguage>(SettingsService.AppLanguage, out var savedLanguage))
        {
            LocalizationService.Instance.CurrentLanguage = savedLanguage;
        }
        
        // Create and activate main window first (needed for ContentDialog)
        _mainWindow = new MainWindow();
        _mainWindow.Closed += MainWindow_Closed;
        _mainWindow.Activate();
        
        // Auto-login last user if available
        var lastUserId = _userService.GetLastUserId();
        if (!string.IsNullOrEmpty(lastUserId))
        {
            var lastUser = _userService.GetUser(lastUserId);
            if (lastUser != null && !lastUser.HasPassword)
            {
                // Auto-login user without password
                _userService.Login(lastUserId);
                SwitchToUser(lastUserId);
            }
        }
        
        // Validate engine dependencies before starting
        var validation = _engineManager.ValidateEngineDependencies();
        
        if (!validation.IsValid)
        {
            // Show error dialog about missing engine assets
            await ShowEngineMissingDialogAsync(validation);
        }
        else
        {
            // All good - start the BitNet server
            StartBitNetServer();
        }
    }

    /// <summary>
    /// Switch to a specific user's settings and history
    /// </summary>
    public static void SwitchToUser(string userId)
    {
        var user = UserService.GetUser(userId);
        if (user == null) return;
        
        var userDataPath = UserService.CurrentUserDataPath;
        
        // Reload settings for this user
        SettingsService.LoadForUser(userId, userDataPath);
        
        // Reload chat history for this user
        ChatHistoryService.LoadForUser(userDataPath);
    }

    /// <summary>
    /// Shows a ContentDialog explaining that Engine Assets are incomplete
    /// </summary>
    private async Task ShowEngineMissingDialogAsync(EngineValidationResult validation)
    {
        try
        {
            // Build detailed message
            var content = new StackPanel { Spacing = 12 };
            
            // Header
            content.Children.Add(new TextBlock
            {
                Text = "The AI engine cannot start because required files are missing.",
                TextWrapping = TextWrapping.Wrap,
                FontWeight = Microsoft.UI.Text.FontWeights.SemiBold
            });
            
            // Missing files section
            if (validation.MissingRequiredFiles.Count > 0)
            {
                var missingPanel = new StackPanel { Spacing = 4, Margin = new Thickness(0, 8, 0, 0) };
                missingPanel.Children.Add(new TextBlock
                {
                    Text = "❌ Missing Required Files:",
                    Foreground = new Microsoft.UI.Xaml.Media.SolidColorBrush(Microsoft.UI.Colors.Red)
                });
                
                foreach (var file in validation.MissingRequiredFiles)
                {
                    missingPanel.Children.Add(new TextBlock
                    {
                        Text = $"    • {file}",
                        FontFamily = new Microsoft.UI.Xaml.Media.FontFamily("Consolas")
                    });
                }
                content.Children.Add(missingPanel);
            }
            
            // Model missing
            if (validation.ModelMissing)
            {
                content.Children.Add(new TextBlock
                {
                    Text = "❌ AI Model (.gguf) not found",
                    Foreground = new Microsoft.UI.Xaml.Media.SolidColorBrush(Microsoft.UI.Colors.Red)
                });
            }
            
            // Found files section
            if (validation.FoundFiles.Count > 0)
            {
                var foundPanel = new StackPanel { Spacing = 4, Margin = new Thickness(0, 8, 0, 0) };
                foundPanel.Children.Add(new TextBlock
                {
                    Text = "✓ Found Files:",
                    Foreground = new Microsoft.UI.Xaml.Media.SolidColorBrush(Microsoft.UI.Colors.Green)
                });
                
                foreach (var file in validation.FoundFiles.Take(5))
                {
                    foundPanel.Children.Add(new TextBlock
                    {
                        Text = $"    • {file}",
                        FontFamily = new Microsoft.UI.Xaml.Media.FontFamily("Consolas"),
                        Opacity = 0.8
                    });
                }
                content.Children.Add(foundPanel);
            }
            
            // Engine folder path
            content.Children.Add(new TextBlock
            {
                Text = $"📁 Engine folder:\n{validation.EngineDirectory}",
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 12, 0, 0),
                Opacity = 0.8,
                FontSize = 12
            });
            
            // How to fix section
            var howToFix = new StackPanel { Spacing = 4, Margin = new Thickness(0, 12, 0, 0) };
            howToFix.Children.Add(new TextBlock
            {
                Text = "💡 How to Fix:",
                FontWeight = Microsoft.UI.Text.FontWeights.SemiBold
            });
            
            if (validation.OpenMpMissing)
            {
                howToFix.Children.Add(new TextBlock
                {
                    Text = "1. Find libomp140.x86_64.dll in C:\\Program Files\\LLVM\\bin\\",
                    TextWrapping = TextWrapping.Wrap
                });
                howToFix.Children.Add(new TextBlock
                {
                    Text = "2. Copy it to the Engine folder above",
                    TextWrapping = TextWrapping.Wrap
                });
            }
            else
            {
                howToFix.Children.Add(new TextBlock
                {
                    Text = "1. Ensure all DLLs from the BitNet build are in the Engine folder",
                    TextWrapping = TextWrapping.Wrap
                });
            }
            
            howToFix.Children.Add(new TextBlock
            {
                Text = "3. Restart ChiefPilot after adding the files",
                TextWrapping = TextWrapping.Wrap
            });
            content.Children.Add(howToFix);
            
            // Create and show dialog
            var dialog = new ContentDialog
            {
                Title = _engineManager?.GetMissingDependencyTitle() ?? "Missing Dependencies",
                Content = new ScrollViewer
                {
                    Content = content,
                    MaxHeight = 400
                },
                PrimaryButtonText = "Open Engine Folder",
                SecondaryButtonText = "Continue Anyway",
                CloseButtonText = "Exit",
                DefaultButton = ContentDialogButton.Primary,
                XamlRoot = _mainWindow?.Content?.XamlRoot
            };
            
            var result = await dialog.ShowAsync();
            
            switch (result)
            {
                case ContentDialogResult.Primary:
                    // Open Engine folder in Explorer
                    if (!string.IsNullOrEmpty(validation.EngineDirectory) && Directory.Exists(validation.EngineDirectory))
                    {
                        Process.Start(new ProcessStartInfo
                        {
                            FileName = "explorer.exe",
                            Arguments = validation.EngineDirectory,
                            UseShellExecute = true
                        });
                    }
                    break;
                    
                case ContentDialogResult.Secondary:
                    // Try to start anyway (will likely fail but user requested)
                    Debug.WriteLine("[ChiefPilot] User chose to continue despite missing files");
                    StartBitNetServer();
                    break;
                    
                case ContentDialogResult.None:
                    // Exit application
                    Debug.WriteLine("[ChiefPilot] User chose to exit due to missing engine files");
                    _mainWindow?.Close();
                    break;
            }
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"[ChiefPilot] Error showing engine missing dialog: {ex.Message}");
            // Fall back to starting server anyway
            StartBitNetServer();
        }
    }

    /// <summary>
    /// Finds the model file in various locations
    /// </summary>
    private static string? FindModelPath()
    {
        var appDir = AppContext.BaseDirectory;
        
        // Search paths for the model file
        string[] searchPaths = new[]
        {
            // Portable: Engine folder directly
            Path.Combine(appDir, "Engine", "ggml-model-i2_s.gguf"),
            Path.Combine(appDir, "Engine", "bitnet-b1.58-2B-4T.gguf"),
            
            // Portable: BitNet subfolder
            Path.Combine(appDir, "Engine", "BitNet", "models", "bitnet-b1.58-2B-4T-gguf", "ggml-model-i2_s.gguf"),
            
            // Development: Project structure
            Path.Combine(appDir, "..", "..", "..", "..", "Engine", "BitNet", "models", "bitnet-b1.58-2B-4T-gguf", "ggml-model-i2_s.gguf"),
        };
        
        foreach (var path in searchPaths)
        {
            var fullPath = Path.GetFullPath(path);
            if (File.Exists(fullPath))
            {
                Debug.WriteLine($"[ChiefPilot] Found model at: {fullPath}");
                return fullPath;
            }
        }
        
        // Fallback: Search Engine folder recursively for any large .gguf file
        var engineDir = Path.Combine(appDir, "Engine");
        if (Directory.Exists(engineDir))
        {
            try
            {
                var ggufFiles = Directory.GetFiles(engineDir, "*.gguf", SearchOption.AllDirectories)
                    .Where(f => new FileInfo(f).Length > 100_000_000) // Must be > 100MB
                    .ToList();
                
                if (ggufFiles.Any())
                {
                    Debug.WriteLine($"[ChiefPilot] Found model via search: {ggufFiles.First()}");
                    return ggufFiles.First();
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[ChiefPilot] Error searching for model: {ex.Message}");
            }
        }
        
        Debug.WriteLine("[ChiefPilot] ERROR: No model file found!");
        return null;
    }

    /// <summary>
    /// Starts the BitNet llama-server if not already running
    /// </summary>
    private static void StartBitNetServer()
    {
        try
        {
            // Check if llama-server is already running
            var existingProcesses = Process.GetProcessesByName("llama-server");
            if (existingProcesses.Length > 0)
            {
                Debug.WriteLine($"[ChiefPilot] llama-server already running (PID: {existingProcesses[0].Id})");
                return;
            }

            // Find the Engine folder
            var enginePath = Path.Combine(AppContext.BaseDirectory, "Engine", "llama-server.exe");
            
            // Fallback to project directory during development
            if (!File.Exists(enginePath))
            {
                var devPath = Path.GetDirectoryName(AppContext.BaseDirectory);
                while (devPath != null && !File.Exists(Path.Combine(devPath, "Engine", "llama-server.exe")))
                {
                    devPath = Path.GetDirectoryName(devPath);
                }
                if (devPath != null)
                {
                    enginePath = Path.Combine(devPath, "Engine", "llama-server.exe");
                }
            }

            if (!File.Exists(enginePath))
            {
                Debug.WriteLine("[ChiefPilot] ERROR: llama-server.exe not found in Engine folder");
                return;
            }

            // Find the model file
            var modelPath = FindModelPath();
            if (modelPath == null)
            {
                Debug.WriteLine("[ChiefPilot] ERROR: Model file not found!");
                return;
            }

            var settings = SettingsService;
            var threadCount = settings?.ThreadCount ?? 8;

            // Build server arguments
            var arguments = $"--host 127.0.0.1 --port 9999 --model \"{modelPath}\" --threads {threadCount} --ctx-size 2048 -ngl 0";

            var startInfo = new ProcessStartInfo
            {
                FileName = enginePath,
                Arguments = arguments,
                WorkingDirectory = Path.GetDirectoryName(enginePath),
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            };

            _serverProcess = Process.Start(startInfo);
            
            if (_serverProcess != null)
            {
                Debug.WriteLine($"[ChiefPilot] Started llama-server (PID: {_serverProcess.Id})");
                Debug.WriteLine($"[ChiefPilot] Arguments: {arguments}");
                
                // Log server output asynchronously
                _serverProcess.OutputDataReceived += (s, e) => 
                {
                    if (!string.IsNullOrEmpty(e.Data))
                        Debug.WriteLine($"[llama-server] {e.Data}");
                };
                _serverProcess.ErrorDataReceived += (s, e) => 
                {
                    if (!string.IsNullOrEmpty(e.Data))
                        Debug.WriteLine($"[llama-server] {e.Data}");
                };
                
                _serverProcess.BeginOutputReadLine();
                _serverProcess.BeginErrorReadLine();
            }
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"[ChiefPilot] Failed to start llama-server: {ex.Message}");
        }
    }

    /// <summary>
    /// Stops the BitNet server when the app closes
    /// </summary>
    public static void StopBitNetServer()
    {
        try
        {
            if (_serverProcess != null && !_serverProcess.HasExited)
            {
                Debug.WriteLine($"[ChiefPilot] Stopping llama-server (PID: {_serverProcess.Id})");
                _serverProcess.Kill(entireProcessTree: true);
                _serverProcess.WaitForExit(5000);
                _serverProcess.Dispose();
                _serverProcess = null;
            }
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"[ChiefPilot] Error stopping llama-server: {ex.Message}");
        }
    }

    private void MainWindow_Closed(object sender, WindowEventArgs args)
    {
        // Clean up server when main window closes
        StopBitNetServer();
        BitNetService?.Dispose();
    }

    private void App_UnhandledException(object sender, Microsoft.UI.Xaml.UnhandledExceptionEventArgs e)
    {
        // Ensure cleanup on crash
        StopBitNetServer();
        Debug.WriteLine($"[ChiefPilot] Unhandled exception: {e.Message}");
    }
}


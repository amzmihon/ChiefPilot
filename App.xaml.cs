using Microsoft.UI.Xaml;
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
    
    // Global services accessible throughout the app
    public static BitNetService BitNetService { get; private set; } = null!;
    public static SettingsService SettingsService { get; private set; } = null!;

    public App()
    {
        this.InitializeComponent();
        this.UnhandledException += App_UnhandledException;
    }

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        // Initialize services
        SettingsService = new SettingsService();
        BitNetService = new BitNetService(SettingsService.ServerUrl);
        
        // Auto-start the BitNet server
        StartBitNetServer();
        
        // Create and activate main window
        _mainWindow = new MainWindow();
        _mainWindow.Closed += MainWindow_Closed;
        _mainWindow.Activate();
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


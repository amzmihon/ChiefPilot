using System.Diagnostics;
using System.Net.Http;
using System.Runtime.InteropServices;

namespace ChiefPilot.Services;

/// <summary>
/// Manages the BitNet llama-server process lifecycle with health monitoring
/// </summary>
public class EngineManager : IDisposable
{
    private Process? _serverProcess;
    private readonly string _enginePath;
    private readonly string _modelPath;
    private readonly HttpClient _healthClient;
    private bool _disposed;
    private bool _isServerReady;

    // Windows Job Object for clean process termination
    private IntPtr _jobHandle = IntPtr.Zero;

    public bool IsRunning => _serverProcess != null && !_serverProcess.HasExited;
    public bool IsServerReady => _isServerReady;
    public int? ProcessId => _serverProcess?.Id;

    public event EventHandler<string>? OutputReceived;
    public event EventHandler<string>? ErrorReceived;
    public event EventHandler? ServerStarted;
    public event EventHandler? ServerReady;
    public event EventHandler? ServerStopped;

    // Native methods for Job Object (clean exit policy)
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr CreateJobObject(IntPtr lpJobAttributes, string? lpName);

    [DllImport("kernel32.dll")]
    private static extern bool AssignProcessToJobObject(IntPtr hJob, IntPtr hProcess);

    [DllImport("kernel32.dll")]
    private static extern bool SetInformationJobObject(IntPtr hJob, int jobInfoClass, IntPtr lpJobObjectInfo, uint cbJobObjectInfoLength);

    [DllImport("kernel32.dll")]
    private static extern bool CloseHandle(IntPtr hObject);

    private const int JobObjectExtendedLimitInformation = 9;
    private const uint JOB_OBJECT_LIMIT_KILL_ON_JOB_CLOSE = 0x2000;

    public EngineManager(string? enginePath = null, string? modelPath = null)
    {
        _enginePath = enginePath ?? FindEnginePath();
        _modelPath = modelPath ?? FindModelPath();
        _healthClient = new HttpClient { Timeout = TimeSpan.FromSeconds(5) };
        
        // Create Job Object for clean process termination
        CreateJobObjectForCleanExit();
    }

    private void CreateJobObjectForCleanExit()
    {
        try
        {
            _jobHandle = CreateJobObject(IntPtr.Zero, null);
            if (_jobHandle != IntPtr.Zero)
            {
                // Configure job to kill all processes when closed
                var info = new JOBOBJECT_EXTENDED_LIMIT_INFORMATION
                {
                    BasicLimitInformation = new JOBOBJECT_BASIC_LIMIT_INFORMATION
                    {
                        LimitFlags = JOB_OBJECT_LIMIT_KILL_ON_JOB_CLOSE
                    }
                };

                int size = Marshal.SizeOf(typeof(JOBOBJECT_EXTENDED_LIMIT_INFORMATION));
                IntPtr infoPtr = Marshal.AllocHGlobal(size);
                Marshal.StructureToPtr(info, infoPtr, false);
                SetInformationJobObject(_jobHandle, JobObjectExtendedLimitInformation, infoPtr, (uint)size);
                Marshal.FreeHGlobal(infoPtr);
                
                Debug.WriteLine("[EngineManager] Job Object created for clean exit");
            }
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"[EngineManager] Job Object creation failed: {ex.Message}");
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct JOBOBJECT_BASIC_LIMIT_INFORMATION
    {
        public long PerProcessUserTimeLimit;
        public long PerJobUserTimeLimit;
        public uint LimitFlags;
        public UIntPtr MinimumWorkingSetSize;
        public UIntPtr MaximumWorkingSetSize;
        public uint ActiveProcessLimit;
        public UIntPtr Affinity;
        public uint PriorityClass;
        public uint SchedulingClass;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct IO_COUNTERS
    {
        public ulong ReadOperationCount;
        public ulong WriteOperationCount;
        public ulong OtherOperationCount;
        public ulong ReadTransferCount;
        public ulong WriteTransferCount;
        public ulong OtherTransferCount;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct JOBOBJECT_EXTENDED_LIMIT_INFORMATION
    {
        public JOBOBJECT_BASIC_LIMIT_INFORMATION BasicLimitInformation;
        public IO_COUNTERS IoInfo;
        public UIntPtr ProcessMemoryLimit;
        public UIntPtr JobMemoryLimit;
        public UIntPtr PeakProcessMemoryUsed;
        public UIntPtr PeakJobMemoryUsed;
    }

    private static string FindEnginePath()
    {
        var appDir = AppContext.BaseDirectory;
        var engineInApp = Path.Combine(appDir, "Engine", "llama-server.exe");
        if (File.Exists(engineInApp)) return engineInApp;

        var searchDir = appDir;
        for (int i = 0; i < 5; i++)
        {
            var parent = Path.GetDirectoryName(searchDir);
            if (parent == null) break;
            
            var engineInParent = Path.Combine(parent, "Engine", "llama-server.exe");
            if (File.Exists(engineInParent)) return engineInParent;
            
            searchDir = parent;
        }

        return Path.Combine(appDir, "Engine", "llama-server.exe");
    }

    private static string FindModelPath()
    {
        var appDir = AppContext.BaseDirectory;
        
        // Search patterns for BitNet model files
        string[] searchPaths = new[]
        {
            // Portable deployment - model directly in Engine folder
            Path.Combine(appDir, "Engine", "ggml-model-i2_s.gguf"),
            Path.Combine(appDir, "Engine", "bitnet-b1.58-2B-4T.gguf"),
            
            // Portable deployment - model in BitNet subfolder
            Path.Combine(appDir, "Engine", "BitNet", "models", "bitnet-b1.58-2B-4T-gguf", "ggml-model-i2_s.gguf"),
            
            // Development paths - search up the directory tree
            Path.Combine(appDir, "..", "..", "..", "..", "Engine", "BitNet", "models", "bitnet-b1.58-2B-4T-gguf", "ggml-model-i2_s.gguf"),
        };
        
        foreach (var path in searchPaths)
        {
            var fullPath = Path.GetFullPath(path);
            if (File.Exists(fullPath))
            {
                Debug.WriteLine($"[EngineManager] Found model at: {fullPath}");
                return fullPath;
            }
        }
        
        // Search for any .gguf file in Engine folder (fallback)
        var engineDir = Path.Combine(appDir, "Engine");
        if (Directory.Exists(engineDir))
        {
            var ggufFiles = Directory.GetFiles(engineDir, "*.gguf", SearchOption.AllDirectories)
                                     .Where(f => new FileInfo(f).Length > 100_000_000) // Must be > 100MB (real model)
                                     .ToList();
            
            if (ggufFiles.Any())
            {
                Debug.WriteLine($"[EngineManager] Found model via search: {ggufFiles.First()}");
                return ggufFiles.First();
            }
        }
        
        // Fallback - will likely fail but gives meaningful error
        Debug.WriteLine("[EngineManager] WARNING: No model file found!");
        return Path.Combine(appDir, "Engine", "ggml-model-i2_s.gguf");
    }

    public static bool IsServerAlreadyRunning()
    {
        return Process.GetProcessesByName("llama-server").Length > 0;
    }

    /// <summary>
    /// Health check - waits for server to be ready before returning
    /// </summary>
    public async Task<bool> WaitForServerReadyAsync(int port = 9999, int maxWaitSeconds = 60)
    {
        var endpoint = $"http://127.0.0.1:{port}/health";
        var startTime = DateTime.Now;

        Debug.WriteLine($"[EngineManager] Waiting for server to be ready at {endpoint}...");

        while ((DateTime.Now - startTime).TotalSeconds < maxWaitSeconds)
        {
            try
            {
                var response = await _healthClient.GetAsync(endpoint);
                if (response.IsSuccessStatusCode)
                {
                    _isServerReady = true;
                    Debug.WriteLine("[EngineManager] Server is READY!");
                    ServerReady?.Invoke(this, EventArgs.Empty);
                    return true;
                }
            }
            catch
            {
                // Server not ready yet
            }

            await Task.Delay(500);
        }

        Debug.WriteLine("[EngineManager] Server failed to become ready within timeout");
        return false;
    }

    /// <summary>
    /// Quick health check (non-blocking)
    /// </summary>
    public async Task<bool> CheckHealthAsync(int port = 9999)
    {
        try
        {
            var response = await _healthClient.GetAsync($"http://127.0.0.1:{port}/health");
            _isServerReady = response.IsSuccessStatusCode;
            return _isServerReady;
        }
        catch
        {
            _isServerReady = false;
            return false;
        }
    }

    /// <summary>
    /// Start the llama-server with specified settings (optimized for Ryzen)
    /// </summary>
    public async Task<bool> StartAsync(int port = 9999, int threads = 8, int contextSize = 2048, bool waitForReady = true)
    {
        if (IsRunning)
        {
            Debug.WriteLine("[EngineManager] Server already running");
            return true;
        }

        if (IsServerAlreadyRunning())
        {
            Debug.WriteLine("[EngineManager] External llama-server instance detected");
            return true;
        }

        if (!File.Exists(_enginePath))
        {
            Debug.WriteLine($"[EngineManager] Engine not found: {_enginePath}");
            return false;
        }

        if (!File.Exists(_modelPath))
        {
            Debug.WriteLine($"[EngineManager] Model not found: {_modelPath}");
            return false;
        }

        try
        {
            var arguments = $"--host 127.0.0.1 --port {port} --model \"{_modelPath}\" --threads {threads} --ctx-size {contextSize}";

            var startInfo = new ProcessStartInfo
            {
                FileName = _enginePath,
                Arguments = arguments,
                WorkingDirectory = Path.GetDirectoryName(_enginePath),
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            };

            _serverProcess = Process.Start(startInfo);

            if (_serverProcess == null)
            {
                Debug.WriteLine("[EngineManager] Failed to start process");
                return false;
            }

            // Assign to Job Object for clean exit (kills children when parent dies)
            if (_jobHandle != IntPtr.Zero)
            {
                AssignProcessToJobObject(_jobHandle, _serverProcess.Handle);
                Debug.WriteLine("[EngineManager] Process assigned to Job Object");
            }

            // Set up output handlers
            _serverProcess.OutputDataReceived += (s, e) =>
            {
                if (!string.IsNullOrEmpty(e.Data))
                {
                    Debug.WriteLine($"[llama-server] {e.Data}");
                    OutputReceived?.Invoke(this, e.Data);
                }
            };

            _serverProcess.ErrorDataReceived += (s, e) =>
            {
                if (!string.IsNullOrEmpty(e.Data))
                {
                    Debug.WriteLine($"[llama-server] {e.Data}");
                    ErrorReceived?.Invoke(this, e.Data);
                }
            };

            _serverProcess.BeginOutputReadLine();
            _serverProcess.BeginErrorReadLine();

            Debug.WriteLine($"[EngineManager] Started llama-server (PID: {_serverProcess.Id})");
            Debug.WriteLine($"[EngineManager] Arguments: {arguments}");

            ServerStarted?.Invoke(this, EventArgs.Empty);

            // Wait for server to be fully ready (health check)
            if (waitForReady)
            {
                var ready = await WaitForServerReadyAsync(port, maxWaitSeconds: 60);
                if (!ready)
                {
                    Debug.WriteLine("[EngineManager] Warning: Server started but health check failed");
                }
                return ready;
            }

            return true;
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"[EngineManager] Start failed: {ex.Message}");
            return false;
        }
    }

    /// <summary>
    /// Stop the llama-server with clean exit
    /// </summary>
    public void Stop()
    {
        _isServerReady = false;
        
        if (_serverProcess == null) return;

        try
        {
            if (!_serverProcess.HasExited)
            {
                Debug.WriteLine($"[EngineManager] Stopping llama-server (PID: {_serverProcess.Id})");
                _serverProcess.Kill(entireProcessTree: true);
                _serverProcess.WaitForExit(5000);
            }

            _serverProcess.Dispose();
            _serverProcess = null;
            
            ServerStopped?.Invoke(this, EventArgs.Empty);
            Debug.WriteLine("[EngineManager] Server stopped");
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"[EngineManager] Stop error: {ex.Message}");
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        
        Stop();
        _healthClient.Dispose();
        
        // Close Job Object handle
        if (_jobHandle != IntPtr.Zero)
        {
            CloseHandle(_jobHandle);
            _jobHandle = IntPtr.Zero;
            Debug.WriteLine("[EngineManager] Job Object closed");
        }
        
        GC.SuppressFinalize(this);
    }

    ~EngineManager()
    {
        Dispose();
    }
}

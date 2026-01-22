using System.Diagnostics;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Data;
using System.Management;
using System.Net.Http;

namespace ChiefPilot.Services;

/// <summary>
/// Event arguments for tool execution status updates
/// </summary>
public class ToolExecutionEventArgs : EventArgs
{
    public string ToolName { get; }
    public string DisplayName { get; }
    public ToolExecutionStatus Status { get; }
    public string? Result { get; }
    public string? Error { get; }

    public ToolExecutionEventArgs(string toolName, ToolExecutionStatus status, string? result = null, string? error = null)
    {
        ToolName = toolName;
        DisplayName = GetToolDisplayName(toolName);
        Status = status;
        Result = result;
        Error = error;
    }

    private static string GetToolDisplayName(string toolName)
    {
        return toolName.ToLowerInvariant() switch
        {
            "get_time" => "checking the clock",
            "get_date" => "checking the calendar",
            "get_datetime" => "checking date and time",
            "calculate" or "math" => "doing math",
            "system_info" => "getting system info",
            "cpu_info" => "checking CPU",
            "memory_info" => "checking memory",
            "disk_info" => "checking disk space",
            "list_files" => "listing files",
            "read_file" => "reading file",
            "file_exists" => "checking file",
            "list_processes" => "listing processes",
            "process_info" => "checking process",
            "ping" => "pinging host",
            "get_ip" => "getting IP address",
            "random_number" => "generating random number",
            "uuid" => "generating UUID",
            "base64_encode" => "encoding to base64",
            "base64_decode" => "decoding from base64",
            "weather" => "checking weather",
            _ => $"using {toolName}"
        };
    }
}

/// <summary>
/// Tool execution status
/// </summary>
public enum ToolExecutionStatus
{
    Starting,
    Completed,
    Failed
}

/// <summary>
/// Service that provides tools/functions for the AI to interact with the local system
/// </summary>
public class ToolService
{
    private readonly HttpClient _httpClient;
    private readonly Dictionary<string, Func<string[], Task<string>>> _tools;

    /// <summary>
    /// Event fired when a tool starts or completes execution
    /// </summary>
    public event EventHandler<ToolExecutionEventArgs>? ToolExecutionStatusChanged;

    public ToolService()
    {
        _httpClient = new HttpClient { Timeout = TimeSpan.FromSeconds(10) };
        _tools = new Dictionary<string, Func<string[], Task<string>>>(StringComparer.OrdinalIgnoreCase)
        {
            // Time & Date
            ["get_time"] = GetCurrentTime,
            ["get_date"] = GetCurrentDate,
            ["get_datetime"] = GetCurrentDateTime,
            
            // Math
            ["calculate"] = Calculate,
            ["math"] = Calculate,
            
            // System Info
            ["system_info"] = GetSystemInfo,
            ["cpu_info"] = GetCpuInfo,
            ["memory_info"] = GetMemoryInfo,
            ["disk_info"] = GetDiskInfo,
            
            // File Operations (read-only for safety)
            ["list_files"] = ListFiles,
            ["read_file"] = ReadFile,
            ["file_exists"] = FileExists,
            
            // Process Info
            ["list_processes"] = ListProcesses,
            ["process_info"] = GetProcessInfo,
            
            // Network
            ["ping"] = PingHost,
            ["get_ip"] = GetLocalIpAddress,
            
            // Utilities
            ["random_number"] = GenerateRandomNumber,
            ["uuid"] = GenerateUuid,
            ["base64_encode"] = Base64Encode,
            ["base64_decode"] = Base64Decode,
            
            // Weather (mock - could be real API)
            ["weather"] = GetWeather,
        };
    }

    /// <summary>
    /// Get list of available tools and their descriptions
    /// </summary>
    public string GetToolsDescription()
    {
        return @"
Available tools you can use by including [TOOL:name(args)] in your response:

TIME & DATE:
- [TOOL:get_time()] - Get current time
- [TOOL:get_date()] - Get current date
- [TOOL:get_datetime()] - Get current date and time

MATH:
- [TOOL:calculate(expression)] - Evaluate math expression, e.g., [TOOL:calculate(2+2*3)]

SYSTEM:
- [TOOL:system_info()] - Get system information
- [TOOL:cpu_info()] - Get CPU details
- [TOOL:memory_info()] - Get RAM usage
- [TOOL:disk_info()] - Get disk space info

FILES (read-only):
- [TOOL:list_files(path)] - List files in directory
- [TOOL:read_file(path)] - Read text file contents
- [TOOL:file_exists(path)] - Check if file exists

PROCESSES:
- [TOOL:list_processes()] - List running processes
- [TOOL:process_info(name)] - Get info about a process

NETWORK:
- [TOOL:ping(host)] - Ping a host
- [TOOL:get_ip()] - Get local IP address

UTILITIES:
- [TOOL:random_number(min,max)] - Generate random number
- [TOOL:uuid()] - Generate a UUID
- [TOOL:base64_encode(text)] - Encode to base64
- [TOOL:base64_decode(text)] - Decode from base64
";
    }

    /// <summary>
    /// Parse and execute any tool calls in the AI response
    /// </summary>
    public async Task<string> ProcessToolCallsAsync(string response)
    {
        // Pattern: [TOOL:function_name(args)]
        var pattern = @"\[TOOL:(\w+)\(([^)]*)\)\]";
        var matches = Regex.Matches(response, pattern);

        if (matches.Count == 0)
            return response;

        var result = response;
        foreach (Match match in matches)
        {
            var toolName = match.Groups[1].Value;
            var argsString = match.Groups[2].Value;
            var args = ParseArguments(argsString);

            try
            {
                // Notify that tool is starting
                OnToolExecutionStatusChanged(new ToolExecutionEventArgs(toolName, ToolExecutionStatus.Starting));
                
                var toolResult = await ExecuteToolAsync(toolName, args);
                result = result.Replace(match.Value, $"**{toolResult}**");
                
                // Notify that tool completed
                OnToolExecutionStatusChanged(new ToolExecutionEventArgs(toolName, ToolExecutionStatus.Completed, toolResult));
            }
            catch (Exception ex)
            {
                result = result.Replace(match.Value, $"[Error: {ex.Message}]");
                
                // Notify that tool failed
                OnToolExecutionStatusChanged(new ToolExecutionEventArgs(toolName, ToolExecutionStatus.Failed, error: ex.Message));
            }
        }

        return result;
    }

    /// <summary>
    /// Raises the ToolExecutionStatusChanged event
    /// </summary>
    protected virtual void OnToolExecutionStatusChanged(ToolExecutionEventArgs e)
    {
        ToolExecutionStatusChanged?.Invoke(this, e);
    }

    /// <summary>
    /// Execute a specific tool
    /// </summary>
    public async Task<string> ExecuteToolAsync(string toolName, string[] args)
    {
        if (_tools.TryGetValue(toolName, out var tool))
        {
            return await tool(args);
        }
        return $"Unknown tool: {toolName}";
    }

    private string[] ParseArguments(string argsString)
    {
        if (string.IsNullOrWhiteSpace(argsString))
            return Array.Empty<string>();

        return argsString.Split(',').Select(a => a.Trim().Trim('"', '\'')).ToArray();
    }

    // ???????????????????????????????????????????????????????????????
    // TIME & DATE TOOLS
    // ???????????????????????????????????????????????????????????????

    private Task<string> GetCurrentTime(string[] args)
    {
        return Task.FromResult(DateTime.Now.ToString("HH:mm:ss"));
    }

    private Task<string> GetCurrentDate(string[] args)
    {
        return Task.FromResult(DateTime.Now.ToString("dddd, MMMM dd, yyyy"));
    }

    private Task<string> GetCurrentDateTime(string[] args)
    {
        return Task.FromResult(DateTime.Now.ToString("dddd, MMMM dd, yyyy HH:mm:ss"));
    }

    // ???????????????????????????????????????????????????????????????
    // MATH TOOLS
    // ???????????????????????????????????????????????????????????????

    private Task<string> Calculate(string[] args)
    {
        if (args.Length == 0)
            return Task.FromResult("Error: No expression provided");

        try
        {
            var expression = string.Join(",", args);
            // Clean the expression
            expression = Regex.Replace(expression, @"[^0-9+\-*/().,%^sqrt]", "");
            
            // Handle common functions
            expression = expression.Replace("^", "**");
            
            // Use DataTable.Compute for safe math evaluation
            var table = new DataTable();
            var result = table.Compute(expression.Replace("**", "^"), null);
            return Task.FromResult(result?.ToString() ?? "Error");
        }
        catch (Exception ex)
        {
            return Task.FromResult($"Math error: {ex.Message}");
        }
    }

    // ???????????????????????????????????????????????????????????????
    // SYSTEM INFO TOOLS
    // ???????????????????????????????????????????????????????????????

    private Task<string> GetSystemInfo(string[] args)
    {
        var info = new List<string>
        {
            $"Computer: {Environment.MachineName}",
            $"User: {Environment.UserName}",
            $"OS: {Environment.OSVersion}",
            $"64-bit OS: {Environment.Is64BitOperatingSystem}",
            $"Processors: {Environment.ProcessorCount}",
            $".NET Version: {Environment.Version}"
        };
        return Task.FromResult(string.Join("\n", info));
    }

    private Task<string> GetCpuInfo(string[] args)
    {
        try
        {
            using var searcher = new ManagementObjectSearcher("SELECT * FROM Win32_Processor");
            foreach (var obj in searcher.Get())
            {
                var name = obj["Name"]?.ToString()?.Trim();
                var cores = obj["NumberOfCores"];
                var threads = obj["NumberOfLogicalProcessors"];
                var speed = obj["MaxClockSpeed"];
                return Task.FromResult($"CPU: {name}\nCores: {cores}, Threads: {threads}\nMax Speed: {speed} MHz");
            }
        }
        catch { }
        return Task.FromResult($"CPU: {Environment.ProcessorCount} logical processors");
    }

    private Task<string> GetMemoryInfo(string[] args)
    {
        try
        {
            using var searcher = new ManagementObjectSearcher("SELECT * FROM Win32_ComputerSystem");
            foreach (var obj in searcher.Get())
            {
                var totalMemory = Convert.ToDouble(obj["TotalPhysicalMemory"]);
                var totalGB = totalMemory / (1024 * 1024 * 1024);
                
                var process = Process.GetCurrentProcess();
                var usedMB = process.WorkingSet64 / (1024 * 1024);
                
                return Task.FromResult($"Total RAM: {totalGB:F1} GB\nChiefPilot using: {usedMB} MB");
            }
        }
        catch { }
        return Task.FromResult("Unable to retrieve memory info");
    }

    private Task<string> GetDiskInfo(string[] args)
    {
        var drives = DriveInfo.GetDrives()
            .Where(d => d.IsReady && d.DriveType == DriveType.Fixed)
            .Select(d => $"{d.Name} - Free: {d.AvailableFreeSpace / (1024 * 1024 * 1024):F1} GB / Total: {d.TotalSize / (1024 * 1024 * 1024):F1} GB");
        return Task.FromResult(string.Join("\n", drives));
    }

    // ???????????????????????????????????????????????????????????????
    // FILE TOOLS (Read-only for safety)
    // ???????????????????????????????????????????????????????????????

    private Task<string> ListFiles(string[] args)
    {
        var path = args.Length > 0 ? args[0] : Environment.CurrentDirectory;
        
        if (!Directory.Exists(path))
            return Task.FromResult($"Directory not found: {path}");

        try
        {
            var entries = Directory.GetFileSystemEntries(path)
                .Take(20) // Limit results
                .Select(e => Path.GetFileName(e));
            return Task.FromResult($"Files in {path}:\n" + string.Join("\n", entries));
        }
        catch (Exception ex)
        {
            return Task.FromResult($"Error: {ex.Message}");
        }
    }

    private Task<string> ReadFile(string[] args)
    {
        if (args.Length == 0)
            return Task.FromResult("Error: No file path provided");

        var path = args[0];
        if (!File.Exists(path))
            return Task.FromResult($"File not found: {path}");

        try
        {
            var content = File.ReadAllText(path);
            if (content.Length > 2000)
                content = content.Substring(0, 2000) + "\n... (truncated)";
            return Task.FromResult(content);
        }
        catch (Exception ex)
        {
            return Task.FromResult($"Error reading file: {ex.Message}");
        }
    }

    private Task<string> FileExists(string[] args)
    {
        if (args.Length == 0)
            return Task.FromResult("Error: No path provided");

        var path = args[0];
        var exists = File.Exists(path) || Directory.Exists(path);
        return Task.FromResult(exists ? $"Yes, '{path}' exists" : $"No, '{path}' does not exist");
    }

    // ???????????????????????????????????????????????????????????????
    // PROCESS TOOLS
    // ???????????????????????????????????????????????????????????????

    private Task<string> ListProcesses(string[] args)
    {
        var processes = Process.GetProcesses()
            .OrderByDescending(p => p.WorkingSet64)
            .Take(10)
            .Select(p => {
                try { return $"{p.ProcessName} (PID: {p.Id}) - {p.WorkingSet64 / (1024 * 1024)} MB"; }
                catch { return p.ProcessName; }
            });
        return Task.FromResult("Top 10 processes by memory:\n" + string.Join("\n", processes));
    }

    private Task<string> GetProcessInfo(string[] args)
    {
        if (args.Length == 0)
            return Task.FromResult("Error: No process name provided");

        var name = args[0];
        var processes = Process.GetProcessesByName(name);
        
        if (processes.Length == 0)
            return Task.FromResult($"No process found with name: {name}");

        var info = processes.Select(p => {
            try
            {
                return $"PID: {p.Id}, Memory: {p.WorkingSet64 / (1024 * 1024)} MB, Threads: {p.Threads.Count}";
            }
            catch { return $"PID: {p.Id}"; }
        });
        return Task.FromResult($"Process '{name}':\n" + string.Join("\n", info));
    }

    // ???????????????????????????????????????????????????????????????
    // NETWORK TOOLS
    // ???????????????????????????????????????????????????????????????

    private async Task<string> PingHost(string[] args)
    {
        if (args.Length == 0)
            return "Error: No host provided";

        var host = args[0];
        try
        {
            using var ping = new System.Net.NetworkInformation.Ping();
            var reply = await ping.SendPingAsync(host, 3000);
            return reply.Status == System.Net.NetworkInformation.IPStatus.Success
                ? $"Ping to {host}: {reply.RoundtripTime}ms"
                : $"Ping to {host} failed: {reply.Status}";
        }
        catch (Exception ex)
        {
            return $"Ping error: {ex.Message}";
        }
    }

    private Task<string> GetLocalIpAddress(string[] args)
    {
        try
        {
            var host = System.Net.Dns.GetHostEntry(System.Net.Dns.GetHostName());
            var ip = host.AddressList.FirstOrDefault(a => 
                a.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork);
            return Task.FromResult($"Local IP: {ip?.ToString() ?? "Unknown"}");
        }
        catch
        {
            return Task.FromResult("Unable to get IP address");
        }
    }

    // ???????????????????????????????????????????????????????????????
    // UTILITY TOOLS
    // ???????????????????????????????????????????????????????????????

    private Task<string> GenerateRandomNumber(string[] args)
    {
        var min = args.Length > 0 && int.TryParse(args[0], out var mn) ? mn : 1;
        var max = args.Length > 1 && int.TryParse(args[1], out var mx) ? mx : 100;
        var random = new Random();
        return Task.FromResult(random.Next(min, max + 1).ToString());
    }

    private Task<string> GenerateUuid(string[] args)
    {
        return Task.FromResult(Guid.NewGuid().ToString());
    }

    private Task<string> Base64Encode(string[] args)
    {
        if (args.Length == 0)
            return Task.FromResult("Error: No text provided");
        var bytes = System.Text.Encoding.UTF8.GetBytes(string.Join(",", args));
        return Task.FromResult(Convert.ToBase64String(bytes));
    }

    private Task<string> Base64Decode(string[] args)
    {
        if (args.Length == 0)
            return Task.FromResult("Error: No text provided");
        try
        {
            var bytes = Convert.FromBase64String(args[0]);
            return Task.FromResult(System.Text.Encoding.UTF8.GetString(bytes));
        }
        catch
        {
            return Task.FromResult("Error: Invalid base64 string");
        }
    }

    private Task<string> GetWeather(string[] args)
    {
        // Mock weather - could integrate with real API
        var location = args.Length > 0 ? args[0] : "your location";
        return Task.FromResult($"Weather for {location}: I don't have internet access for real weather data, but you can check weather.com or your weather app!");
    }
}

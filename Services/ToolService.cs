using System.Diagnostics;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Data;
using System.Management;
using System.Net.Http;

namespace ChiefPilot.Services;

/// <summary>
/// Categories of tools for smart routing
/// </summary>
public enum ToolCategory
{
    General,        // Time, date, random - always allowed
    Math,           // Calculator - always allowed
    SystemInfo,     // CPU, memory, disk - always allowed
    FileAccess,     // Read files, list directories - requires EnableFileUpload
    Network,        // Ping, IP - requires EnableTerminalAccess
    Process,        // List/info processes - requires EnableTerminalAccess
    Advanced        // Weather, external APIs - requires EnableTools
}

/// <summary>
/// Result of smart tool routing analysis
/// </summary>
public class ToolRoutingResult
{
    public bool ShouldUseTool { get; set; }
    public string? SuggestedTool { get; set; }
    public string[]? SuggestedArgs { get; set; }
    public ToolCategory Category { get; set; }
    public bool HasPermission { get; set; }
    public string? PermissionDeniedReason { get; set; }
    public string? QuestionType { get; set; }
    public double Confidence { get; set; }
}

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
    Failed,
    PermissionDenied
}

/// <summary>
/// Service that provides tools/functions for the AI to interact with the local system
/// Includes smart routing to automatically detect question types and select appropriate tools
/// </summary>
public class ToolService
{
    private readonly HttpClient _httpClient;
    private readonly Dictionary<string, Func<string[], Task<string>>> _tools;
    private readonly Dictionary<string, ToolCategory> _toolCategories;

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
        
        // Define tool categories for permission checking
        _toolCategories = new Dictionary<string, ToolCategory>(StringComparer.OrdinalIgnoreCase)
        {
            // General - Always allowed
            ["get_time"] = ToolCategory.General,
            ["get_date"] = ToolCategory.General,
            ["get_datetime"] = ToolCategory.General,
            ["random_number"] = ToolCategory.General,
            ["uuid"] = ToolCategory.General,
            ["base64_encode"] = ToolCategory.General,
            ["base64_decode"] = ToolCategory.General,
            
            // Math - Always allowed
            ["calculate"] = ToolCategory.Math,
            ["math"] = ToolCategory.Math,
            
            // System Info - Always allowed
            ["system_info"] = ToolCategory.SystemInfo,
            ["cpu_info"] = ToolCategory.SystemInfo,
            ["memory_info"] = ToolCategory.SystemInfo,
            ["disk_info"] = ToolCategory.SystemInfo,
            
            // File Access - Requires permission
            ["list_files"] = ToolCategory.FileAccess,
            ["read_file"] = ToolCategory.FileAccess,
            ["file_exists"] = ToolCategory.FileAccess,
            
            // Network - Requires terminal permission
            ["ping"] = ToolCategory.Network,
            ["get_ip"] = ToolCategory.Network,
            
            // Process - Requires terminal permission
            ["list_processes"] = ToolCategory.Process,
            ["process_info"] = ToolCategory.Process,
            
            // Advanced - Requires tools permission
            ["weather"] = ToolCategory.Advanced,
        };
    }

    // ???????????????????????????????????????????????????????????????
    // SMART ROUTING - Analyze questions and route to appropriate tools
    // ???????????????????????????????????????????????????????????????

    /// <summary>
    /// Analyze a user message and determine if a tool should be used
    /// </summary>
    public ToolRoutingResult AnalyzeAndRoute(string userMessage, SettingsService settings)
    {
        var result = new ToolRoutingResult
        {
            ShouldUseTool = false,
            HasPermission = true,
            Confidence = 0.0
        };

        var message = userMessage.ToLowerInvariant().Trim();

        // Check each category of questions
        var mathResult = CheckMathQuestion(message);
        if (mathResult.ShouldUseTool && mathResult.Confidence > result.Confidence)
        {
            result = mathResult;
        }

        var timeResult = CheckTimeQuestion(message);
        if (timeResult.ShouldUseTool && timeResult.Confidence > result.Confidence)
        {
            result = timeResult;
        }

        var fileResult = CheckFileQuestion(message);
        if (fileResult.ShouldUseTool && fileResult.Confidence > result.Confidence)
        {
            result = fileResult;
        }

        var networkResult = CheckNetworkQuestion(message);
        if (networkResult.ShouldUseTool && networkResult.Confidence > result.Confidence)
        {
            result = networkResult;
        }

        var systemResult = CheckSystemQuestion(message);
        if (systemResult.ShouldUseTool && systemResult.Confidence > result.Confidence)
        {
            result = systemResult;
        }

        var processResult = CheckProcessQuestion(message);
        if (processResult.ShouldUseTool && processResult.Confidence > result.Confidence)
        {
            result = processResult;
        }

        var utilityResult = CheckUtilityQuestion(message);
        if (utilityResult.ShouldUseTool && utilityResult.Confidence > result.Confidence)
        {
            result = utilityResult;
        }

        // Check permissions if a tool was selected
        if (result.ShouldUseTool && result.SuggestedTool != null)
        {
            var permissionCheck = CheckToolPermission(result.SuggestedTool, settings);
            result.HasPermission = permissionCheck.HasPermission;
            result.PermissionDeniedReason = permissionCheck.PermissionDeniedReason;
        }

        return result;
    }

    /// <summary>
    /// Check if a specific tool has permission to run
    /// </summary>
    public (bool HasPermission, string? PermissionDeniedReason) CheckToolPermission(string toolName, SettingsService settings)
    {
        if (!_toolCategories.TryGetValue(toolName, out var category))
        {
            return (false, $"Unknown tool: {toolName}");
        }

        return category switch
        {
            ToolCategory.General => (true, null),
            ToolCategory.Math => (true, null),
            ToolCategory.SystemInfo => (true, null),
            
            ToolCategory.FileAccess => settings.EnableFileUpload 
                ? (true, null) 
                : (false, "File access is disabled. Enable 'File Upload' in Settings ? Application Features to use file tools."),
            
            ToolCategory.Network => settings.EnableTerminalAccess 
                ? (true, null) 
                : (false, "Network tools require terminal access. Enable 'Terminal Access' in Settings ? Application Features to use ping and network tools."),
            
            ToolCategory.Process => settings.EnableTerminalAccess 
                ? (true, null) 
                : (false, "Process tools require terminal access. Enable 'Terminal Access' in Settings ? Application Features to view processes."),
            
            ToolCategory.Advanced => settings.EnableTools 
                ? (true, null) 
                : (false, "Advanced tools are disabled. Enable 'Tools' in Settings to use this feature."),
            
            _ => (true, null)
        };
    }

    private ToolRoutingResult CheckMathQuestion(string message)
    {
        var result = new ToolRoutingResult
        {
            Category = ToolCategory.Math,
            QuestionType = "Math Calculation",
            HasPermission = true
        };

        // Patterns that indicate math questions
        var mathPatterns = new[]
        {
            @"what\s+is\s+(\d+[\s\d+\-*/().%^]+)",
            @"calculate\s+(.+)",
            @"compute\s+(.+)",
            @"solve\s+(.+)",
            @"(\d+)\s*[\+\-\*\/\%\^]\s*(\d+)",
            @"how\s+much\s+is\s+(\d+.+)",
            @"what('s|s)?\s+(\d+[\s\d+\-*/().%^]+)",
            @"(\d+)\s*(plus|minus|times|divided\s+by|multiplied\s+by)\s*(\d+)",
            @"add\s+(\d+)\s+(and|to|with)\s+(\d+)",
            @"subtract\s+(\d+)\s+from\s+(\d+)",
            @"multiply\s+(\d+)\s+(by|and|with)\s+(\d+)",
            @"divide\s+(\d+)\s+by\s+(\d+)"
        };

        foreach (var pattern in mathPatterns)
        {
            var match = Regex.Match(message, pattern, RegexOptions.IgnoreCase);
            if (match.Success)
            {
                result.ShouldUseTool = true;
                result.SuggestedTool = "calculate";
                result.Confidence = 0.9;
                
                // Extract the math expression
                var expression = ExtractMathExpression(message);
                if (!string.IsNullOrEmpty(expression))
                {
                    result.SuggestedArgs = new[] { expression };
                }
                
                return result;
            }
        }

        // Check for just numbers and operators
        if (Regex.IsMatch(message, @"^\s*[\d\s+\-*/().%]+\s*$"))
        {
            result.ShouldUseTool = true;
            result.SuggestedTool = "calculate";
            result.SuggestedArgs = new[] { message.Trim() };
            result.Confidence = 0.95;
        }

        return result;
    }

    private string ExtractMathExpression(string message)
    {
        // Convert word operators to symbols
        var expression = message
            .Replace(" plus ", "+")
            .Replace(" minus ", "-")
            .Replace(" times ", "*")
            .Replace(" multiplied by ", "*")
            .Replace(" divided by ", "/")
            .Replace(" x ", "*");

        // Extract numbers and operators
        var numbers = Regex.Matches(expression, @"[\d.]+|[\+\-\*\/\(\)\%]");
        return string.Join("", numbers.Select(m => m.Value));
    }

    private ToolRoutingResult CheckTimeQuestion(string message)
    {
        var result = new ToolRoutingResult
        {
            Category = ToolCategory.General,
            QuestionType = "Time/Date Query",
            HasPermission = true
        };

        var timePatterns = new[]
        {
            @"what\s+time\s+is\s+it",
            @"what's\s+the\s+time",
            @"current\s+time",
            @"tell\s+me\s+the\s+time",
            @"what\s+is\s+the\s+time"
        };

        var datePatterns = new[]
        {
            @"what\s+date\s+is\s+(it|today)",
            @"what's\s+the\s+date",
            @"today's\s+date",
            @"what\s+day\s+is\s+(it|today)",
            @"current\s+date",
            @"what\s+is\s+today"
        };

        var dateTimePatterns = new[]
        {
            @"date\s+and\s+time",
            @"time\s+and\s+date",
            @"current\s+date\s+and\s+time"
        };

        foreach (var pattern in dateTimePatterns)
        {
            if (Regex.IsMatch(message, pattern, RegexOptions.IgnoreCase))
            {
                result.ShouldUseTool = true;
                result.SuggestedTool = "get_datetime";
                result.Confidence = 0.95;
                return result;
            }
        }

        foreach (var pattern in timePatterns)
        {
            if (Regex.IsMatch(message, pattern, RegexOptions.IgnoreCase))
            {
                result.ShouldUseTool = true;
                result.SuggestedTool = "get_time";
                result.Confidence = 0.9;
                return result;
            }
        }

        foreach (var pattern in datePatterns)
        {
            if (Regex.IsMatch(message, pattern, RegexOptions.IgnoreCase))
            {
                result.ShouldUseTool = true;
                result.SuggestedTool = "get_date";
                result.Confidence = 0.9;
                return result;
            }
        }

        return result;
    }

    private ToolRoutingResult CheckFileQuestion(string message)
    {
        var result = new ToolRoutingResult
        {
            Category = ToolCategory.FileAccess,
            QuestionType = "File Operation",
            HasPermission = true
        };

        // List files patterns
        var listPatterns = new[]
        {
            @"list\s+(files|folders|directories)\s+(in|at|from)\s+(.+)",
            @"show\s+(files|folders|directories)\s+(in|at|from)\s+(.+)",
            @"what\s+(files|folders)\s+are\s+(in|at)\s+(.+)",
            @"contents\s+of\s+(.+)\s+(folder|directory)",
            @"ls\s+(.+)",
            @"dir\s+(.+)"
        };

        // Read file patterns
        var readPatterns = new[]
        {
            @"read\s+(file\s+)?(.+\.\w+)",
            @"show\s+(me\s+)?(the\s+)?contents?\s+of\s+(.+)",
            @"open\s+(file\s+)?(.+\.\w+)",
            @"cat\s+(.+)",
            @"what's\s+in\s+(the\s+file\s+)?(.+\.\w+)"
        };

        // File exists patterns
        var existsPatterns = new[]
        {
            @"does\s+(.+)\s+exist",
            @"is\s+there\s+a\s+(file|folder)\s+(.+)",
            @"check\s+if\s+(.+)\s+exists",
            @"file\s+exists?\s+(.+)"
        };

        foreach (var pattern in listPatterns)
        {
            var match = Regex.Match(message, pattern, RegexOptions.IgnoreCase);
            if (match.Success)
            {
                result.ShouldUseTool = true;
                result.SuggestedTool = "list_files";
                result.Confidence = 0.85;
                var path = ExtractPath(message);
                if (!string.IsNullOrEmpty(path))
                    result.SuggestedArgs = new[] { path };
                return result;
            }
        }

        foreach (var pattern in readPatterns)
        {
            var match = Regex.Match(message, pattern, RegexOptions.IgnoreCase);
            if (match.Success)
            {
                result.ShouldUseTool = true;
                result.SuggestedTool = "read_file";
                result.Confidence = 0.85;
                var path = ExtractPath(message);
                if (!string.IsNullOrEmpty(path))
                    result.SuggestedArgs = new[] { path };
                return result;
            }
        }

        foreach (var pattern in existsPatterns)
        {
            var match = Regex.Match(message, pattern, RegexOptions.IgnoreCase);
            if (match.Success)
            {
                result.ShouldUseTool = true;
                result.SuggestedTool = "file_exists";
                result.Confidence = 0.85;
                var path = ExtractPath(message);
                if (!string.IsNullOrEmpty(path))
                    result.SuggestedArgs = new[] { path };
                return result;
            }
        }

        return result;
    }

    private string? ExtractPath(string message)
    {
        // Try to find paths in various formats
        var pathPatterns = new[]
        {
            @"[A-Za-z]:\\[^\s""']+",           // Windows absolute path
            @"\\\\[^\s""']+",                   // UNC path
            @"~/[^\s""']+",                     // Unix home path
            @"/[^\s""']+",                      // Unix absolute path
            @"%\w+%[^\s""']*",                  // Environment variable path
            @"\./[^\s""']+",                    // Relative path
            @"[^\s""']+\.[a-zA-Z0-9]+"          // File with extension
        };

        foreach (var pattern in pathPatterns)
        {
            var match = Regex.Match(message, pattern);
            if (match.Success)
            {
                return match.Value.Trim();
            }
        }

        return null;
    }

    private ToolRoutingResult CheckNetworkQuestion(string message)
    {
        var result = new ToolRoutingResult
        {
            Category = ToolCategory.Network,
            QuestionType = "Network Operation",
            HasPermission = true
        };

        // Ping patterns
        var pingPatterns = new[]
        {
            @"ping\s+(.+)",
            @"can\s+(i|you)\s+(reach|connect\s+to)\s+(.+)",
            @"is\s+(.+)\s+(online|reachable|up)",
            @"check\s+(if\s+)?(.+)\s+is\s+(online|reachable|up)",
            @"test\s+connection\s+to\s+(.+)"
        };

        // IP patterns
        var ipPatterns = new[]
        {
            @"(my|local|this)\s+ip\s+address",
            @"what('s|s)?\s+(my|the)\s+ip",
            @"get\s+(my\s+)?ip\s+address",
            @"show\s+(my\s+)?ip"
        };

        foreach (var pattern in pingPatterns)
        {
            var match = Regex.Match(message, pattern, RegexOptions.IgnoreCase);
            if (match.Success)
            {
                result.ShouldUseTool = true;
                result.SuggestedTool = "ping";
                result.Confidence = 0.9;
                var host = ExtractHost(message);
                if (!string.IsNullOrEmpty(host))
                    result.SuggestedArgs = new[] { host };
                return result;
            }
        }

        foreach (var pattern in ipPatterns)
        {
            if (Regex.IsMatch(message, pattern, RegexOptions.IgnoreCase))
            {
                result.ShouldUseTool = true;
                result.SuggestedTool = "get_ip";
                result.Confidence = 0.9;
                return result;
            }
        }

        return result;
    }

    private string? ExtractHost(string message)
    {
        // Try to find hostnames or IPs
        var hostPatterns = new[]
        {
            @"ping\s+([a-zA-Z0-9.-]+\.[a-zA-Z]{2,})",
            @"ping\s+(\d{1,3}\.\d{1,3}\.\d{1,3}\.\d{1,3})",
            @"(reach|connect\s+to|online|reachable)\s+([a-zA-Z0-9.-]+\.[a-zA-Z]{2,})",
            @"([a-zA-Z0-9.-]+\.[a-zA-Z]{2,})\s+is\s+(online|reachable|up)",
            @"(\d{1,3}\.\d{1,3}\.\d{1,3}\.\d{1,3})"
        };

        foreach (var pattern in hostPatterns)
        {
            var match = Regex.Match(message, pattern, RegexOptions.IgnoreCase);
            if (match.Success)
            {
                // Get the last captured group (the actual host)
                return match.Groups[match.Groups.Count - 1].Value;
            }
        }

        return null;
    }

    private ToolRoutingResult CheckSystemQuestion(string message)
    {
        var result = new ToolRoutingResult
        {
            Category = ToolCategory.SystemInfo,
            QuestionType = "System Information",
            HasPermission = true
        };

        // CPU patterns
        var cpuPatterns = new[]
        {
            @"(cpu|processor)\s+(info|information|details|usage|stats)",
            @"what\s+(cpu|processor)\s+do\s+i\s+have",
            @"(my|this)\s+(cpu|processor)",
            @"show\s+(cpu|processor)"
        };

        // Memory patterns
        var memoryPatterns = new[]
        {
            @"(ram|memory)\s+(info|information|usage|stats)",
            @"how\s+much\s+(ram|memory)",
            @"(available|free|used)\s+(ram|memory)",
            @"show\s+(ram|memory)"
        };

        // Disk patterns
        var diskPatterns = new[]
        {
            @"(disk|storage|drive)\s+(info|space|usage)",
            @"(free|available|used)\s+(disk|storage)\s+space",
            @"how\s+much\s+(disk|storage)\s+space",
            @"show\s+(disk|drive|storage)"
        };

        // General system patterns
        var systemPatterns = new[]
        {
            @"system\s+(info|information|details|specs)",
            @"(my|this)\s+(computer|system|machine)\s+(info|specs)",
            @"what\s+(computer|system)\s+is\s+this",
            @"show\s+system\s+(info|details)"
        };

        foreach (var pattern in cpuPatterns)
        {
            if (Regex.IsMatch(message, pattern, RegexOptions.IgnoreCase))
            {
                result.ShouldUseTool = true;
                result.SuggestedTool = "cpu_info";
                result.Confidence = 0.9;
                return result;
            }
        }

        foreach (var pattern in memoryPatterns)
        {
            if (Regex.IsMatch(message, pattern, RegexOptions.IgnoreCase))
            {
                result.ShouldUseTool = true;
                result.SuggestedTool = "memory_info";
                result.Confidence = 0.9;
                return result;
            }
        }

        foreach (var pattern in diskPatterns)
        {
            if (Regex.IsMatch(message, pattern, RegexOptions.IgnoreCase))
            {
                result.ShouldUseTool = true;
                result.SuggestedTool = "disk_info";
                result.Confidence = 0.9;
                return result;
            }
        }

        foreach (var pattern in systemPatterns)
        {
            if (Regex.IsMatch(message, pattern, RegexOptions.IgnoreCase))
            {
                result.ShouldUseTool = true;
                result.SuggestedTool = "system_info";
                result.Confidence = 0.85;
                return result;
            }
        }

        return result;
    }

    private ToolRoutingResult CheckProcessQuestion(string message)
    {
        var result = new ToolRoutingResult
        {
            Category = ToolCategory.Process,
            QuestionType = "Process Information",
            HasPermission = true
        };

        // List processes patterns
        var listPatterns = new[]
        {
            @"(list|show)\s+(running\s+)?(processes|programs|apps)",
            @"what\s+(processes|programs|apps)\s+are\s+running",
            @"running\s+(processes|programs|apps)",
            @"task\s+manager",
            @"top\s+processes"
        };

        // Process info patterns
        var infoPatterns = new[]
        {
            @"(info|information|details)\s+(about|on|for)\s+(.+)\s+process",
            @"is\s+(.+)\s+(running|active)",
            @"check\s+(.+)\s+process",
            @"(.+)\s+process\s+(info|status)"
        };

        foreach (var pattern in listPatterns)
        {
            if (Regex.IsMatch(message, pattern, RegexOptions.IgnoreCase))
            {
                result.ShouldUseTool = true;
                result.SuggestedTool = "list_processes";
                result.Confidence = 0.9;
                return result;
            }
        }

        foreach (var pattern in infoPatterns)
        {
            var match = Regex.Match(message, pattern, RegexOptions.IgnoreCase);
            if (match.Success)
            {
                result.ShouldUseTool = true;
                result.SuggestedTool = "process_info";
                result.Confidence = 0.85;
                // Try to extract process name
                if (match.Groups.Count > 1)
                {
                    var processName = match.Groups[match.Groups.Count - 1].Value.Trim();
                    if (!string.IsNullOrEmpty(processName))
                        result.SuggestedArgs = new[] { processName };
                }
                return result;
            }
        }

        return result;
    }

    private ToolRoutingResult CheckUtilityQuestion(string message)
    {
        var result = new ToolRoutingResult
        {
            Category = ToolCategory.General,
            QuestionType = "Utility",
            HasPermission = true
        };

        // Random number patterns
        var randomPatterns = new[]
        {
            @"(random|generate)\s+(number|integer)",
            @"pick\s+a\s+(random\s+)?number",
            @"roll\s+a?\s*(dice|die|d\d+)",
            @"random\s+between\s+(\d+)\s+and\s+(\d+)"
        };

        // UUID patterns
        var uuidPatterns = new[]
        {
            @"generate\s+(a\s+)?(uuid|guid)",
            @"(new|create)\s+(uuid|guid)",
            @"give\s+me\s+a\s+(uuid|guid)"
        };

        // Base64 patterns
        var base64EncodePatterns = new[]
        {
            @"(encode|convert)\s+(.+)\s+to\s+base64",
            @"base64\s+encode\s+(.+)"
        };

        var base64DecodePatterns = new[]
        {
            @"(decode|convert)\s+(.+)\s+from\s+base64",
            @"base64\s+decode\s+(.+)"
        };

        foreach (var pattern in randomPatterns)
        {
            var match = Regex.Match(message, pattern, RegexOptions.IgnoreCase);
            if (match.Success)
            {
                result.ShouldUseTool = true;
                result.SuggestedTool = "random_number";
                result.Confidence = 0.9;
                // Extract range if specified
                var rangeMatch = Regex.Match(message, @"between\s+(\d+)\s+and\s+(\d+)");
                if (rangeMatch.Success)
                {
                    result.SuggestedArgs = new[] { rangeMatch.Groups[1].Value, rangeMatch.Groups[2].Value };
                }
                return result;
            }
        }

        foreach (var pattern in uuidPatterns)
        {
            if (Regex.IsMatch(message, pattern, RegexOptions.IgnoreCase))
            {
                result.ShouldUseTool = true;
                result.SuggestedTool = "uuid";
                result.Confidence = 0.95;
                return result;
            }
        }

        foreach (var pattern in base64EncodePatterns)
        {
            var match = Regex.Match(message, pattern, RegexOptions.IgnoreCase);
            if (match.Success)
            {
                result.ShouldUseTool = true;
                result.SuggestedTool = "base64_encode";
                result.Confidence = 0.85;
                return result;
            }
        }

        foreach (var pattern in base64DecodePatterns)
        {
            var match = Regex.Match(message, pattern, RegexOptions.IgnoreCase);
            if (match.Success)
            {
                result.ShouldUseTool = true;
                result.SuggestedTool = "base64_decode";
                result.Confidence = 0.85;
                return result;
            }
        }

        return result;
    }

    /// <summary>
    /// Execute a tool with permission checking
    /// </summary>
    public async Task<string> ExecuteToolWithPermissionCheckAsync(string toolName, string[] args, SettingsService settings)
    {
        var permission = CheckToolPermission(toolName, settings);
        
        if (!permission.HasPermission)
        {
            OnToolExecutionStatusChanged(new ToolExecutionEventArgs(toolName, ToolExecutionStatus.PermissionDenied, error: permission.PermissionDeniedReason));
            return $"[Permission Denied: {permission.PermissionDeniedReason}]";
        }

        return await ExecuteToolAsync(toolName, args);
    }

    /// <summary>
    /// Get a context hint for the AI based on the routing result
    /// </summary>
    public string GetToolContextForAI(ToolRoutingResult routing)
    {
        if (!routing.ShouldUseTool)
            return string.Empty;

        if (!routing.HasPermission)
        {
            return $"\n[SYSTEM: The user's question seems to require {routing.QuestionType}, but {routing.PermissionDeniedReason}]\n";
        }

        var args = routing.SuggestedArgs != null ? string.Join(", ", routing.SuggestedArgs) : "";
        return $"\n[SYSTEM: Detected {routing.QuestionType} question. Suggested tool: [TOOL:{routing.SuggestedTool}({args})]]\n";
    }

    /// <summary>
    /// Get list of available tools and their descriptions
    /// </summary>
    public string GetToolsDescription()
    {
        return GetToolsDescription(null);
    }

    /// <summary>
    /// Get list of available tools filtered by permissions
    /// </summary>
    public string GetToolsDescription(SettingsService? settings)
    {
        var sb = new System.Text.StringBuilder();
        sb.AppendLine("\nAvailable tools you can use by including [TOOL:name(args)] in your response:");
        
        // Time & Date - Always available
        sb.AppendLine("\nTIME & DATE:");
        sb.AppendLine("- [TOOL:get_time()] - Get current time");
        sb.AppendLine("- [TOOL:get_date()] - Get current date");
        sb.AppendLine("- [TOOL:get_datetime()] - Get current date and time");
        
        // Math - Always available
        sb.AppendLine("\nMATH:");
        sb.AppendLine("- [TOOL:calculate(expression)] - Evaluate math expression, e.g., [TOOL:calculate(2+2*3)]");
        
        // System - Always available
        sb.AppendLine("\nSYSTEM:");
        sb.AppendLine("- [TOOL:system_info()] - Get system information");
        sb.AppendLine("- [TOOL:cpu_info()] - Get CPU details");
        sb.AppendLine("- [TOOL:memory_info()] - Get RAM usage");
        sb.AppendLine("- [TOOL:disk_info()] - Get disk space info");
        
        // Files - Conditional
        if (settings == null || settings.EnableFileUpload)
        {
            sb.AppendLine("\nFILES (read-only):");
            sb.AppendLine("- [TOOL:list_files(path)] - List files in directory");
            sb.AppendLine("- [TOOL:read_file(path)] - Read text file contents");
            sb.AppendLine("- [TOOL:file_exists(path)] - Check if file exists");
        }
        else
        {
            sb.AppendLine("\nFILES: ?? Disabled - Enable 'File Upload' in Settings");
        }
        
        // Process & Network - Conditional on Terminal Access
        if (settings == null || settings.EnableTerminalAccess)
        {
            sb.AppendLine("\nPROCESSES:");
            sb.AppendLine("- [TOOL:list_processes()] - List running processes");
            sb.AppendLine("- [TOOL:process_info(name)] - Get info about a process");
            
            sb.AppendLine("\nNETWORK:");
            sb.AppendLine("- [TOOL:ping(host)] - Ping a host");
            sb.AppendLine("- [TOOL:get_ip()] - Get local IP address");
        }
        else
        {
            sb.AppendLine("\nPROCESSES & NETWORK: ?? Disabled - Enable 'Terminal Access' in Settings");
        }
        
        // Utilities - Always available
        sb.AppendLine("\nUTILITIES:");
        sb.AppendLine("- [TOOL:random_number(min,max)] - Generate random number");
        sb.AppendLine("- [TOOL:uuid()] - Generate a UUID");
        sb.AppendLine("- [TOOL:base64_encode(text)] - Encode to base64");
        sb.AppendLine("- [TOOL:base64_decode(text)] - Decode from base64");
        
        return sb.ToString();
    }

    /// <summary>
    /// Parse and execute any tool calls in the AI response (without permission check - legacy)
    /// </summary>
    public async Task<string> ProcessToolCallsAsync(string response)
    {
        return await ProcessToolCallsAsync(response, null);
    }

    /// <summary>
    /// Parse and execute any tool calls in the AI response with permission checking
    /// </summary>
    public async Task<string> ProcessToolCallsAsync(string response, SettingsService? settings)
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
                // Check permission if settings provided
                if (settings != null)
                {
                    var permission = CheckToolPermission(toolName, settings);
                    if (!permission.HasPermission)
                    {
                        result = result.Replace(match.Value, $"[Permission Denied: {permission.PermissionDeniedReason}]");
                        OnToolExecutionStatusChanged(new ToolExecutionEventArgs(toolName, ToolExecutionStatus.PermissionDenied, error: permission.PermissionDeniedReason));
                        continue;
                    }
                }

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
            var expression = string.Join("", args).Trim();
            
            // Remove any non-math characters but keep basic operators and numbers
            expression = Regex.Replace(expression, @"[^0-9+\-*/().%\s]", "");
            
            if (string.IsNullOrWhiteSpace(expression))
                return Task.FromResult("Error: Invalid expression - only numbers and operators (+, -, *, /, %) are supported");
            
            expression = expression.Replace(" ", "");
            
            // Use DataTable.Compute for safe math evaluation
            var table = new DataTable();
            var result = table.Compute(expression, null);
            
            if (result is double d)
                return Task.FromResult(d.ToString("G"));
            if (result is decimal dec)
                return Task.FromResult(dec.ToString("G"));
            
            return Task.FromResult(result?.ToString() ?? "Error: Unable to compute");
        }
        catch (SyntaxErrorException)
        {
            return Task.FromResult("Math error: Invalid syntax. Use: 2+2, 10*5, (3+4)*2");
        }
        catch (EvaluateException ex)
        {
            return Task.FromResult($"Math error: {ex.Message}");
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
        var path = args.Length > 0 ? CleanPath(args[0]) : Environment.CurrentDirectory;
        
        if (string.IsNullOrWhiteSpace(path))
            path = Environment.CurrentDirectory;
        
        path = Environment.ExpandEnvironmentVariables(path);
        
        if (!Directory.Exists(path))
            return Task.FromResult($"Directory not found: '{path}'. Provide a valid path like 'C:\\Users' or '%USERPROFILE%'");

        try
        {
            var entries = Directory.GetFileSystemEntries(path)
                .Take(20)
                .Select(e => Path.GetFileName(e));
            return Task.FromResult($"Files in {path}:\n" + string.Join("\n", entries));
        }
        catch (UnauthorizedAccessException)
        {
            return Task.FromResult($"Access denied to: '{path}'");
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

        var path = CleanPath(args[0]);
        path = Environment.ExpandEnvironmentVariables(path);
        
        if (string.IsNullOrWhiteSpace(path))
            return Task.FromResult("Error: Invalid file path");
        
        if (!File.Exists(path))
            return Task.FromResult($"File not found: '{path}'");

        try
        {
            var content = File.ReadAllText(path);
            if (content.Length > 2000)
                content = content.Substring(0, 2000) + "\n... (truncated)";
            return Task.FromResult(content);
        }
        catch (UnauthorizedAccessException)
        {
            return Task.FromResult($"Access denied to: '{path}'");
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

        var path = CleanPath(args[0]);
        path = Environment.ExpandEnvironmentVariables(path);
        
        if (string.IsNullOrWhiteSpace(path))
            return Task.FromResult("Error: Invalid path");
        
        if (File.Exists(path))
            return Task.FromResult($"Yes, file '{path}' exists");
        if (Directory.Exists(path))
            return Task.FromResult($"Yes, directory '{path}' exists");
        
        return Task.FromResult($"No, '{path}' does not exist");
    }
    
    private static string CleanPath(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
            return string.Empty;
        
        path = path.Trim().Trim('"', '\'', ' ');
        
        if (path.Equals("path", StringComparison.OrdinalIgnoreCase))
            return string.Empty;
        
        return path;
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
            return "Error: No host provided. Example: [TOOL:ping(google.com)]";

        var host = CleanPath(args[0]);
        
        if (string.IsNullOrWhiteSpace(host) || host.Equals("host", StringComparison.OrdinalIgnoreCase))
            return "Error: Invalid host. Provide a valid hostname like google.com or IP like 8.8.8.8";
        
        try
        {
            using var ping = new System.Net.NetworkInformation.Ping();
            var reply = await ping.SendPingAsync(host, 3000);
            return reply.Status == System.Net.NetworkInformation.IPStatus.Success
                ? $"Ping to {host}: {reply.RoundtripTime}ms (Success)"
                : $"Ping to {host} failed: {reply.Status}";
        }
        catch (System.Net.NetworkInformation.PingException ex)
        {
            var innerMsg = ex.InnerException?.Message ?? ex.Message;
            return $"Ping failed for '{host}': {innerMsg}";
        }
        catch (System.Net.Sockets.SocketException ex)
        {
            return $"Network error for '{host}': {ex.Message}";
        }
        catch (Exception ex)
        {
            return $"Ping error for '{host}': {ex.Message}";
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

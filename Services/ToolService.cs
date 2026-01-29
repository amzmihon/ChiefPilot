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
            
            // Terminal Commands (whitelisted for safety)
            ["run_command"] = RunWhitelistedCommand,
            ["get_windows_version"] = GetWindowsVersion,
            ["get_installed_apps"] = GetInstalledApps,
            ["get_startup_apps"] = GetStartupApps,
            ["get_network_adapters"] = GetNetworkAdapters,
            ["get_wifi_networks"] = GetWifiNetworks,
            ["get_battery_status"] = GetBatteryStatus,
            ["get_display_info"] = GetDisplayInfo,
            ["get_audio_devices"] = GetAudioDevices,
            ["get_usb_devices"] = GetUsbDevices,
            ["get_environment_vars"] = GetEnvironmentVariables,
            ["get_services"] = GetWindowsServices,
            ["get_drivers"] = GetDrivers,
            ["get_hotfixes"] = GetHotfixes,
            ["get_bios_info"] = GetBiosInfo,
            ["get_motherboard_info"] = GetMotherboardInfo,
            ["get_gpu_info"] = GetGpuInfo,
            
            // Network Diagnostic Tools
            ["traceroute"] = TraceRoute,
            ["nslookup"] = NsLookup,
            ["netstat"] = GetNetstat,
            ["arp_table"] = GetArpTable,
            ["routing_table"] = GetRoutingTable,
            ["dns_cache"] = GetDnsCache,
            ["get_mac_address"] = GetMacAddresses,
            ["port_check"] = CheckPort,
            ["get_public_ip"] = GetPublicIpInfo,
            ["network_stats"] = GetNetworkStats,
            ["firewall_rules"] = GetFirewallRules,
            ["open_ports"] = GetOpenPorts,
            ["get_proxy_settings"] = GetProxySettings,
            ["wifi_password"] = GetWifiPassword,
            ["network_shares"] = GetNetworkShares,
            
            // Security Analysis Tools
            ["security_scan"] = SecurityScan,
            ["defender_status"] = GetDefenderStatus,
            ["firewall_status"] = GetFirewallStatus,
            ["security_events"] = GetSecurityEvents,
            ["user_accounts"] = GetUserAccounts,
            ["admin_accounts"] = GetAdminAccounts,
            ["uac_status"] = GetUacStatus,
            ["bitlocker_status"] = GetBitlockerStatus,
            ["password_policy"] = GetPasswordPolicy,
            ["failed_logins"] = GetFailedLogins,
            ["unsigned_drivers"] = GetUnsignedDrivers,
            ["suspicious_processes"] = GetSuspiciousProcesses,
            ["auto_run_check"] = CheckAutoRuns,
            ["smb_status"] = GetSmbStatus,
            ["remote_desktop_status"] = GetRemoteDesktopStatus,
            ["windows_update_status"] = GetWindowsUpdateStatus,
            
            // Network Troubleshooting Tools (IT Support)
            ["diagnose_network"] = DiagnoseNetwork,
            ["check_internet"] = CheckInternetConnectivity,
            ["check_dns"] = CheckDnsResolution,
            ["check_gateway"] = CheckGatewayConnectivity,
            ["check_dhcp"] = CheckDhcpStatus,
            ["network_reset_guide"] = GetNetworkResetGuide,
            ["adapter_diagnostics"] = AdapterDiagnostics,
            ["connection_issues"] = DiagnoseConnectionIssues,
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
            
            
            // Terminal Commands - Requires terminal permission
            ["run_command"] = ToolCategory.Process,
            ["get_windows_version"] = ToolCategory.Process,
            ["get_installed_apps"] = ToolCategory.Process,
            ["get_startup_apps"] = ToolCategory.Process,
            ["get_network_adapters"] = ToolCategory.Process,
            ["get_wifi_networks"] = ToolCategory.Process,
            ["get_battery_status"] = ToolCategory.Process,
            ["get_display_info"] = ToolCategory.Process,
            ["get_audio_devices"] = ToolCategory.Process,
            ["get_usb_devices"] = ToolCategory.Process,
            ["get_environment_vars"] = ToolCategory.Process,
            ["get_services"] = ToolCategory.Process,
            ["get_drivers"] = ToolCategory.Process,
            ["get_hotfixes"] = ToolCategory.Process,
            ["get_bios_info"] = ToolCategory.Process,
            ["get_motherboard_info"] = ToolCategory.Process,
            ["get_gpu_info"] = ToolCategory.Process,
            
            // Network Diagnostic Tools - Requires terminal permission
            ["traceroute"] = ToolCategory.Network,
            ["nslookup"] = ToolCategory.Network,
            ["netstat"] = ToolCategory.Network,
            ["arp_table"] = ToolCategory.Network,
            ["routing_table"] = ToolCategory.Network,
            ["dns_cache"] = ToolCategory.Network,
            ["get_mac_address"] = ToolCategory.Network,
            ["port_check"] = ToolCategory.Network,
            ["get_public_ip"] = ToolCategory.Network,
            ["network_stats"] = ToolCategory.Network,
            ["firewall_rules"] = ToolCategory.Network,
            ["open_ports"] = ToolCategory.Network,
            ["get_proxy_settings"] = ToolCategory.Network,
            ["wifi_password"] = ToolCategory.Network,
            ["network_shares"] = ToolCategory.Network,
            
            // Security Analysis Tools - Requires terminal permission
            ["security_scan"] = ToolCategory.Process,
            ["defender_status"] = ToolCategory.Process,
            ["firewall_status"] = ToolCategory.Process,
            ["security_events"] = ToolCategory.Process,
            ["user_accounts"] = ToolCategory.Process,
            ["admin_accounts"] = ToolCategory.Process,
            ["uac_status"] = ToolCategory.Process,
            ["bitlocker_status"] = ToolCategory.Process,
            ["password_policy"] = ToolCategory.Process,
            ["failed_logins"] = ToolCategory.Process,
            ["unsigned_drivers"] = ToolCategory.Process,
            ["suspicious_processes"] = ToolCategory.Process,
            ["auto_run_check"] = ToolCategory.Process,
            ["smb_status"] = ToolCategory.Process,
            ["remote_desktop_status"] = ToolCategory.Process,
            ["windows_update_status"] = ToolCategory.Process,
            
            // Network Troubleshooting Tools - Requires terminal permission
            ["diagnose_network"] = ToolCategory.Network,
            ["check_internet"] = ToolCategory.Network,
            ["check_dns"] = ToolCategory.Network,
            ["check_gateway"] = ToolCategory.Network,
            ["check_dhcp"] = ToolCategory.Network,
            ["network_reset_guide"] = ToolCategory.Network,
            ["adapter_diagnostics"] = ToolCategory.Network,
            ["connection_issues"] = ToolCategory.Network,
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

    // ???????????????????????????????????????????????????????????????
    // TERMINAL COMMAND TOOLS - Whitelisted safe commands
    // ???????????????????????????????????????????????????????????????

    /// <summary>
    /// Whitelist of allowed PowerShell commands for safety
    /// </summary>
    private static readonly HashSet<string> WhitelistedCommands = new(StringComparer.OrdinalIgnoreCase)
    {
        // System Info
        "systeminfo",
        "hostname",
        "whoami",
        "ver",
        "winver",
        
        // Hardware Info
        "wmic cpu get name",
        "wmic memorychip get capacity",
        "wmic diskdrive get model,size",
        "wmic baseboard get manufacturer,product",
        "wmic bios get serialnumber,manufacturer",
        "wmic nic get name,macaddress",
        "wmic path win32_networkadapter get name,macaddress",
        
        // Network Commands
        "ipconfig",
        "ipconfig /all",
        "ipconfig /displaydns",
        "ipconfig /flushdns",
        "netstat",
        "netstat -an",
        "netstat -ano",
        "netstat -b",
        "netstat -r",
        "netstat -s",
        "arp -a",
        "arp -g",
        "nslookup",
        "route print",
        "tracert",
        "pathping",
        "nbtstat -n",
        "nbtstat -c",
        "getmac",
        "getmac /v",
        "net view",
        "net share",
        "net use",
        "net statistics",
        "netsh wlan show interfaces",
        "netsh wlan show networks",
        "netsh wlan show profiles",
        "netsh wlan show profile",
        "netsh interface show interface",
        "netsh interface ip show config",
        "netsh interface ip show addresses",
        "netsh advfirewall show allprofiles",
        "netsh advfirewall firewall show rule name=all",
        "netsh advfirewall show currentprofile",
        "netsh winhttp show proxy",
        
        // Processes & Services
        "tasklist",
        "tasklist /v",
        "tasklist /svc",
        "sc query",
        "net start",
        "net session",
        
        // Environment
        "set",
        "path",
        "echo %USERNAME%",
        "echo %COMPUTERNAME%",
        
        // PowerShell specific - System
        "Get-ComputerInfo",
        "Get-Process",
        "Get-Service",
        "Get-WmiObject Win32_Processor",
        "Get-WmiObject Win32_VideoController",
        "Get-WmiObject Win32_DiskDrive",
        "Get-WmiObject Win32_PhysicalMemory",
        "Get-WmiObject Win32_BIOS",
        "Get-WmiObject Win32_BaseBoard",
        "Get-WmiObject Win32_OperatingSystem",
        "Get-WmiObject Win32_Battery",
        "Get-WmiObject Win32_SoundDevice",
        "Get-WmiObject Win32_USBController",
        "Get-PnpDevice",
        "Get-WindowsDriver -Online",
        "Get-HotFix",
        "Get-StartApps",
        "[System.Environment]::OSVersion",
        "$env:USERNAME",
        "$env:COMPUTERNAME",
        "Get-ChildItem Env:",
        
        // PowerShell specific - Network
        "Get-NetAdapter",
        "Get-NetIPAddress",
        "Get-NetIPConfiguration",
        "Get-NetRoute",
        "Get-NetTCPConnection",
        "Get-NetUDPEndpoint",
        "Get-NetFirewallRule",
        "Get-NetFirewallProfile",
        "Get-DnsClientCache",
        "Get-DnsClientServerAddress",
        "Get-NetNeighbor",
        "Get-NetConnectionProfile",
        "Get-SmbShare",
        "Get-SmbConnection",
        "Test-NetConnection",
        "Test-Connection",
        "Resolve-DnsName",
        "Get-WmiObject Win32_NetworkAdapter",
        "Get-WmiObject Win32_NetworkAdapterConfiguration",
    };

    /// <summary>
    /// Run a whitelisted terminal command safely
    /// </summary>
    private async Task<string> RunWhitelistedCommand(string[] args)
    {
        if (args.Length == 0)
            return "Error: No command provided. Use 'run_command(\"command\")' with a valid system info command.";

        var command = args[0].Trim();
        
        // Check if command is in whitelist (or starts with a whitelisted command)
        bool isAllowed = WhitelistedCommands.Any(wl => 
            command.Equals(wl, StringComparison.OrdinalIgnoreCase) ||
            command.StartsWith(wl + " ", StringComparison.OrdinalIgnoreCase));
        
        if (!isAllowed)
        {
            return $"Error: Command '{command}' is not in the allowed whitelist.\n\n" +
                   "Allowed commands include: systeminfo, ipconfig, tasklist, Get-Process, Get-Service, Get-NetAdapter, etc.\n" +
                   "Use specific tools like 'get_windows_version', 'get_gpu_info', 'get_network_adapters' for common queries.";
        }

        return await ExecutePowerShellCommand(command);
    }

    /// <summary>
    /// Execute a PowerShell command safely with timeout and output limits
    /// </summary>
    private async Task<string> ExecutePowerShellCommand(string command, int timeoutSeconds = 30)
    {
        try
        {
            var psi = new ProcessStartInfo
            {
                FileName = "powershell.exe",
                Arguments = $"-NoProfile -NonInteractive -Command \"{command}\"",
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true
            };

            using var process = new Process { StartInfo = psi };
            var output = new System.Text.StringBuilder();
            var error = new System.Text.StringBuilder();

            process.OutputDataReceived += (s, e) => { if (e.Data != null) output.AppendLine(e.Data); };
            process.ErrorDataReceived += (s, e) => { if (e.Data != null) error.AppendLine(e.Data); };

            process.Start();
            process.BeginOutputReadLine();
            process.BeginErrorReadLine();

            var completed = await Task.Run(() => process.WaitForExit(timeoutSeconds * 1000));

            if (!completed)
            {
                try { process.Kill(); } catch { }
                return $"Error: Command timed out after {timeoutSeconds} seconds.";
            }

            var result = output.ToString().Trim();
            var errorOutput = error.ToString().Trim();

            // Limit output size
            const int maxLength = 4000;
            if (result.Length > maxLength)
                result = result.Substring(0, maxLength) + "\n... (output truncated)";

            if (!string.IsNullOrEmpty(errorOutput) && string.IsNullOrEmpty(result))
                return $"Error: {errorOutput}";

            return string.IsNullOrEmpty(result) ? "Command completed with no output." : result;
        }
        catch (Exception ex)
        {
            return $"Error executing command: {ex.Message}";
        }
    }

    /// <summary>
    /// Get detailed Windows version information
    /// </summary>
    private Task<string> GetWindowsVersion(string[] args)
    {
        return ExecutePowerShellCommand("Get-WmiObject Win32_OperatingSystem | Select-Object Caption, Version, BuildNumber, OSArchitecture | Format-List");
    }

    /// <summary>
    /// Get list of installed applications
    /// </summary>
    private Task<string> GetInstalledApps(string[] args)
    {
        return ExecutePowerShellCommand("Get-ItemProperty HKLM:\\Software\\Microsoft\\Windows\\CurrentVersion\\Uninstall\\* | Select-Object DisplayName, DisplayVersion, Publisher | Where-Object { $_.DisplayName } | Sort-Object DisplayName | Format-Table -AutoSize | Out-String -Width 200");
    }

    /// <summary>
    /// Get startup applications
    /// </summary>
    private Task<string> GetStartupApps(string[] args)
    {
        return ExecutePowerShellCommand("Get-CimInstance Win32_StartupCommand | Select-Object Name, Command, Location | Format-Table -AutoSize | Out-String -Width 200");
    }

    /// <summary>
    /// Get network adapters information
    /// </summary>
    private Task<string> GetNetworkAdapters(string[] args)
    {
        return ExecutePowerShellCommand("Get-NetAdapter | Select-Object Name, Status, MacAddress, LinkSpeed | Format-Table -AutoSize");
    }

    /// <summary>
    /// Get available WiFi networks
    /// </summary>
    private Task<string> GetWifiNetworks(string[] args)
    {
        return ExecutePowerShellCommand("netsh wlan show networks mode=bssid");
    }

    /// <summary>
    /// Get battery status (for laptops)
    /// </summary>
    private Task<string> GetBatteryStatus(string[] args)
    {
        return ExecutePowerShellCommand("Get-WmiObject Win32_Battery | Select-Object Name, EstimatedChargeRemaining, BatteryStatus | Format-List");
    }

    /// <summary>
    /// Get display/monitor information
    /// </summary>
    private Task<string> GetDisplayInfo(string[] args)
    {
        return ExecutePowerShellCommand("Get-WmiObject Win32_VideoController | Select-Object Name, VideoProcessor, AdapterRAM, CurrentHorizontalResolution, CurrentVerticalResolution, CurrentRefreshRate | Format-List");
    }

    /// <summary>
    /// Get audio devices
    /// </summary>
    private Task<string> GetAudioDevices(string[] args)
    {
        return ExecutePowerShellCommand("Get-WmiObject Win32_SoundDevice | Select-Object Name, Manufacturer, Status | Format-Table -AutoSize");
    }

    /// <summary>
    /// Get USB devices
    /// </summary>
    private Task<string> GetUsbDevices(string[] args)
    {
        return ExecutePowerShellCommand("Get-PnpDevice -Class USB | Where-Object { $_.Status -eq 'OK' } | Select-Object FriendlyName, Status | Format-Table -AutoSize");
    }

    /// <summary>
    /// Get environment variables
    /// </summary>
    private Task<string> GetEnvironmentVariables(string[] args)
    {
        return ExecutePowerShellCommand("Get-ChildItem Env: | Select-Object Name, Value | Format-Table -AutoSize | Out-String -Width 200");
    }

    /// <summary>
    /// Get Windows services status
    /// </summary>
    private Task<string> GetWindowsServices(string[] args)
    {
        var filter = args.Length > 0 ? args[0] : "";
        if (!string.IsNullOrEmpty(filter))
            return ExecutePowerShellCommand($"Get-Service | Where-Object {{ $_.DisplayName -like '*{filter}*' }} | Select-Object Name, DisplayName, Status | Format-Table -AutoSize");
        return ExecutePowerShellCommand("Get-Service | Where-Object { $_.Status -eq 'Running' } | Select-Object Name, DisplayName, Status | Format-Table -AutoSize | Select-Object -First 30");
    }

    /// <summary>
    /// Get installed drivers
    /// </summary>
    private Task<string> GetDrivers(string[] args)
    {
        return ExecutePowerShellCommand("Get-WmiObject Win32_PnPSignedDriver | Where-Object { $_.DeviceName } | Select-Object DeviceName, DriverVersion, Manufacturer | Sort-Object DeviceName | Select-Object -First 30 | Format-Table -AutoSize");
    }

    /// <summary>
    /// Get installed Windows updates (hotfixes)
    /// </summary>
    private Task<string> GetHotfixes(string[] args)
    {
        return ExecutePowerShellCommand("Get-HotFix | Select-Object HotFixID, Description, InstalledOn | Sort-Object InstalledOn -Descending | Select-Object -First 20 | Format-Table -AutoSize");
    }

    /// <summary>
    /// Get BIOS information
    /// </summary>
    private Task<string> GetBiosInfo(string[] args)
    {
        return ExecutePowerShellCommand("Get-WmiObject Win32_BIOS | Select-Object Manufacturer, Name, SerialNumber, Version, ReleaseDate | Format-List");
    }

    /// <summary>
    /// Get motherboard information
    /// </summary>
    private Task<string> GetMotherboardInfo(string[] args)
    {
        return ExecutePowerShellCommand("Get-WmiObject Win32_BaseBoard | Select-Object Manufacturer, Product, SerialNumber, Version | Format-List");
    }

    /// <summary>
    /// Get GPU/Graphics card information
    /// </summary>
    private Task<string> GetGpuInfo(string[] args)
    {
        return ExecutePowerShellCommand("Get-WmiObject Win32_VideoController | Select-Object Name, VideoProcessor, AdapterRAM, DriverVersion, CurrentHorizontalResolution, CurrentVerticalResolution | Format-List");
    }

    // ???????????????????????????????????????????????????????????????
    // NETWORK DIAGNOSTIC TOOLS
    // ???????????????????????????????????????????????????????????????

    /// <summary>
    /// Trace route to a host (tracert)
    /// </summary>
    private Task<string> TraceRoute(string[] args)
    {
        if (args.Length == 0)
            return Task.FromResult("Error: No host provided. Use traceroute(hostname) e.g., traceroute(google.com)");
        
        var host = args[0].Trim();
        // Limit to 15 hops for speed
        return ExecutePowerShellCommand($"tracert -h 15 {host}", timeoutSeconds: 60);
    }

    /// <summary>
    /// DNS lookup (nslookup)
    /// </summary>
    private Task<string> NsLookup(string[] args)
    {
        if (args.Length == 0)
            return Task.FromResult("Error: No host provided. Use nslookup(hostname) e.g., nslookup(google.com)");
        
        var host = args[0].Trim();
        return ExecutePowerShellCommand($"Resolve-DnsName {host} | Format-Table Name, Type, IPAddress, NameHost -AutoSize");
    }

    /// <summary>
    /// Get network statistics (netstat)
    /// </summary>
    private Task<string> GetNetstat(string[] args)
    {
        var filter = args.Length > 0 ? args[0].ToLower() : "established";
        
        return filter switch
        {
            "all" => ExecutePowerShellCommand("Get-NetTCPConnection | Select-Object LocalAddress, LocalPort, RemoteAddress, RemotePort, State | Format-Table -AutoSize | Select-Object -First 50"),
            "listening" => ExecutePowerShellCommand("Get-NetTCPConnection -State Listen | Select-Object LocalAddress, LocalPort, OwningProcess | Format-Table -AutoSize"),
            "established" => ExecutePowerShellCommand("Get-NetTCPConnection -State Established | Select-Object LocalAddress, LocalPort, RemoteAddress, RemotePort, OwningProcess | Format-Table -AutoSize"),
            _ => ExecutePowerShellCommand("Get-NetTCPConnection | Where-Object { $_.State -eq 'Established' } | Select-Object LocalAddress, LocalPort, RemoteAddress, RemotePort | Format-Table -AutoSize | Select-Object -First 30")
        };
    }

    /// <summary>
    /// Get ARP table (ARP cache)
    /// </summary>
    private Task<string> GetArpTable(string[] args)
    {
        return ExecutePowerShellCommand("Get-NetNeighbor | Where-Object { $_.State -ne 'Unreachable' } | Select-Object IPAddress, LinkLayerAddress, State, InterfaceAlias | Format-Table -AutoSize");
    }

    /// <summary>
    /// Get routing table
    /// </summary>
    private Task<string> GetRoutingTable(string[] args)
    {
        return ExecutePowerShellCommand("Get-NetRoute | Where-Object { $_.DestinationPrefix -notlike 'ff*' } | Select-Object DestinationPrefix, NextHop, RouteMetric, InterfaceAlias | Sort-Object InterfaceAlias | Format-Table -AutoSize");
    }

    /// <summary>
    /// Get DNS cache
    /// </summary>
    private Task<string> GetDnsCache(string[] args)
    {
        return ExecutePowerShellCommand("Get-DnsClientCache | Select-Object Entry, RecordName, RecordType, Data | Format-Table -AutoSize | Select-Object -First 30");
    }

    /// <summary>
    /// Get all MAC addresses
    /// </summary>
    private Task<string> GetMacAddresses(string[] args)
    {
        return ExecutePowerShellCommand("Get-NetAdapter | Where-Object { $_.Status -eq 'Up' } | Select-Object Name, MacAddress, Status, LinkSpeed | Format-Table -AutoSize");
    }

    /// <summary>
    /// Check if a port is open on a host
    /// </summary>
    private async Task<string> CheckPort(string[] args)
    {
        if (args.Length < 2)
            return "Error: Need host and port. Use port_check(hostname, port) e.g., port_check(google.com, 443)";
        
        var host = args[0].Trim();
        if (!int.TryParse(args[1].Trim(), out int port))
            return "Error: Invalid port number.";
        
        return await ExecutePowerShellCommand($"Test-NetConnection -ComputerName {host} -Port {port} | Select-Object ComputerName, RemotePort, TcpTestSucceeded | Format-List");
    }

    /// <summary>
    /// Get public IP information
    /// </summary>
    private Task<string> GetPublicIpInfo(string[] args)
    {
        // This uses a public API - note that it requires internet
        return ExecutePowerShellCommand("try { (Invoke-WebRequest -Uri 'https://api.ipify.org?format=text' -TimeoutSec 5).Content } catch { 'Error: Could not retrieve public IP. Check internet connection.' }");
    }

    /// <summary>
    /// Get network interface statistics
    /// </summary>
    private Task<string> GetNetworkStats(string[] args)
    {
        return ExecutePowerShellCommand(@"
            Get-NetAdapterStatistics | Select-Object Name, 
                @{N='Sent (GB)';E={[math]::Round($_.SentBytes/1GB,2)}}, 
                @{N='Received (GB)';E={[math]::Round($_.ReceivedBytes/1GB,2)}}, 
                SentUnicastPackets, ReceivedUnicastPackets | Format-Table -AutoSize");
    }

    /// <summary>
    /// Get firewall rules
    /// </summary>
    private Task<string> GetFirewallRules(string[] args)
    {
        var filter = args.Length > 0 ? args[0] : "";
        if (!string.IsNullOrEmpty(filter))
            return ExecutePowerShellCommand($"Get-NetFirewallRule | Where-Object {{ $_.DisplayName -like '*{filter}*' }} | Select-Object DisplayName, Direction, Action, Enabled | Format-Table -AutoSize | Select-Object -First 20");
        
        return ExecutePowerShellCommand("Get-NetFirewallRule | Where-Object { $_.Enabled -eq 'True' } | Select-Object DisplayName, Direction, Action | Format-Table -AutoSize | Select-Object -First 30");
    }

    /// <summary>
    /// Get open/listening ports
    /// </summary>
    private Task<string> GetOpenPorts(string[] args)
    {
        return ExecutePowerShellCommand(@"
            Get-NetTCPConnection -State Listen | 
            Select-Object LocalPort, 
                @{N='Process';E={(Get-Process -Id $_.OwningProcess -ErrorAction SilentlyContinue).ProcessName}} | 
            Sort-Object LocalPort | 
            Format-Table -AutoSize");
    }

    /// <summary>
    /// Get proxy settings
    /// </summary>
    private Task<string> GetProxySettings(string[] args)
    {
        return ExecutePowerShellCommand(@"
            $proxy = Get-ItemProperty -Path 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Internet Settings' -ErrorAction SilentlyContinue
            if ($proxy) {
                'Proxy Enabled: ' + $proxy.ProxyEnable
                'Proxy Server: ' + $proxy.ProxyServer
                'Proxy Override: ' + $proxy.ProxyOverride
            } else {
                'No proxy configured'
            }");
    }

    /// <summary>
    /// Get saved WiFi password (requires admin for some networks)
    /// </summary>
    private Task<string> GetWifiPassword(string[] args)
    {
        if (args.Length == 0)
        {
            // List all saved WiFi profiles
            return ExecutePowerShellCommand("netsh wlan show profiles | Select-String 'All User Profile'");
        }
        
        var profileName = args[0].Trim();
        return ExecutePowerShellCommand($"netsh wlan show profile name=\"{profileName}\" key=clear | Select-String 'Key Content'");
    }

    /// <summary>
    /// Get network shares
    /// </summary>
    private Task<string> GetNetworkShares(string[] args)
    {
        return ExecutePowerShellCommand("Get-SmbShare | Select-Object Name, Path, Description | Format-Table -AutoSize");
    }

    // ???????????????????????????????????????????????????????????????
    // SECURITY ANALYSIS TOOLS
    // ???????????????????????????????????????????????????????????????

    /// <summary>
    /// Comprehensive security scan - checks multiple security aspects
    /// </summary>
    private async Task<string> SecurityScan(string[] args)
    {
        var sb = new System.Text.StringBuilder();
        sb.AppendLine("???????????????????????????????????????????????????????????");
        sb.AppendLine("           SECURITY ANALYSIS REPORT");
        sb.AppendLine("???????????????????????????????????????????????????????????");
        sb.AppendLine();

        // Windows Defender Status
        sb.AppendLine("? ANTIVIRUS STATUS:");
        sb.AppendLine(await ExecutePowerShellCommand("Get-MpComputerStatus | Select-Object AntivirusEnabled, RealTimeProtectionEnabled, AntivirusSignatureLastUpdated | Format-List"));

        // Firewall Status
        sb.AppendLine("? FIREWALL STATUS:");
        sb.AppendLine(await ExecutePowerShellCommand("Get-NetFirewallProfile | Select-Object Name, Enabled | Format-Table -AutoSize"));

        // UAC Status
        sb.AppendLine("? UAC STATUS:");
        sb.AppendLine(await ExecutePowerShellCommand(@"
            $uac = Get-ItemProperty -Path 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\System' -ErrorAction SilentlyContinue
            if ($uac) { 'UAC Enabled: ' + ($uac.EnableLUA -eq 1) } else { 'Unable to check UAC' }"));

        // Admin Accounts
        sb.AppendLine("? ADMINISTRATOR ACCOUNTS:");
        sb.AppendLine(await ExecutePowerShellCommand("Get-LocalGroupMember -Group 'Administrators' -ErrorAction SilentlyContinue | Select-Object Name, PrincipalSource | Format-Table -AutoSize"));

        // Windows Update Status
        sb.AppendLine("? WINDOWS UPDATE STATUS:");
        sb.AppendLine(await ExecutePowerShellCommand("Get-HotFix | Sort-Object InstalledOn -Descending | Select-Object -First 5 | Format-Table HotFixID, InstalledOn -AutoSize"));

        // Remote Desktop Status
        sb.AppendLine("? REMOTE DESKTOP STATUS:");
        sb.AppendLine(await ExecutePowerShellCommand(@"
            $rdp = Get-ItemProperty -Path 'HKLM:\System\CurrentControlSet\Control\Terminal Server' -ErrorAction SilentlyContinue
            if ($rdp) { 'Remote Desktop Enabled: ' + ($rdp.fDenyTSConnections -eq 0) } else { 'Unable to check RDP' }"));

        // Open Ports Summary
        sb.AppendLine("? LISTENING PORTS (potential exposure):");
        sb.AppendLine(await ExecutePowerShellCommand("Get-NetTCPConnection -State Listen | Select-Object LocalPort -Unique | Sort-Object LocalPort | Select-Object -First 15 | Format-Table -AutoSize"));

        sb.AppendLine("???????????????????????????????????????????????????????????");
        sb.AppendLine("         END OF SECURITY REPORT");
        sb.AppendLine("???????????????????????????????????????????????????????????");

        return sb.ToString();
    }

    /// <summary>
    /// Get Windows Defender status
    /// </summary>
    private Task<string> GetDefenderStatus(string[] args)
    {
        return ExecutePowerShellCommand(@"
            $status = Get-MpComputerStatus -ErrorAction SilentlyContinue
            if ($status) {
                'Antivirus Enabled: ' + $status.AntivirusEnabled
                'Real-Time Protection: ' + $status.RealTimeProtectionEnabled
                'Behavior Monitor: ' + $status.BehaviorMonitorEnabled
                'On-Access Protection: ' + $status.OnAccessProtectionEnabled
                'IOAV Protection: ' + $status.IoavProtectionEnabled
                'Signature Version: ' + $status.AntivirusSignatureVersion
                'Last Signature Update: ' + $status.AntivirusSignatureLastUpdated
                'Last Quick Scan: ' + $status.QuickScanEndTime
                'Last Full Scan: ' + $status.FullScanEndTime
            } else {
                'Windows Defender information not available'
            }");
    }

    /// <summary>
    /// Get Firewall status for all profiles
    /// </summary>
    private Task<string> GetFirewallStatus(string[] args)
    {
        return ExecutePowerShellCommand(@"
            Get-NetFirewallProfile | Select-Object Name, Enabled, DefaultInboundAction, DefaultOutboundAction, AllowInboundRules, AllowLocalFirewallRules | Format-List");
    }

    /// <summary>
    /// Get recent security events from Event Log
    /// </summary>
    private Task<string> GetSecurityEvents(string[] args)
    {
        var count = args.Length > 0 && int.TryParse(args[0], out int n) ? n : 20;
        return ExecutePowerShellCommand($@"
            Get-WinEvent -FilterHashtable @{{LogName='Security'; Level=1,2,3}} -MaxEvents {count} -ErrorAction SilentlyContinue | 
            Select-Object TimeCreated, Id, LevelDisplayName, Message | 
            Format-Table -AutoSize -Wrap | Out-String -Width 300");
    }

    /// <summary>
    /// Get all user accounts
    /// </summary>
    private Task<string> GetUserAccounts(string[] args)
    {
        return ExecutePowerShellCommand(@"
            Get-LocalUser | Select-Object Name, Enabled, LastLogon, PasswordRequired, PasswordLastSet, 
            @{N='PasswordExpires';E={if($_.PasswordNeverExpires){'Never'}else{$_.PasswordExpires}}} | Format-Table -AutoSize");
    }

    /// <summary>
    /// Get administrator accounts
    /// </summary>
    private Task<string> GetAdminAccounts(string[] args)
    {
        return ExecutePowerShellCommand(@"
            'Local Administrators:'
            Get-LocalGroupMember -Group 'Administrators' -ErrorAction SilentlyContinue | Format-Table Name, ObjectClass -AutoSize
            ''
            'Remote Desktop Users:'
            Get-LocalGroupMember -Group 'Remote Desktop Users' -ErrorAction SilentlyContinue | Format-Table Name, ObjectClass -AutoSize");
    }

    /// <summary>
    /// Get UAC (User Account Control) status
    /// </summary>
    private Task<string> GetUacStatus(string[] args)
    {
        return ExecutePowerShellCommand(@"
            $uac = Get-ItemProperty -Path 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\System' -ErrorAction SilentlyContinue
            if ($uac) {
                'UAC Enabled: ' + ($uac.EnableLUA -eq 1)
                'Consent Prompt Behavior (Admin): ' + $uac.ConsentPromptBehaviorAdmin
                'Consent Prompt Behavior (User): ' + $uac.ConsentPromptBehaviorUser
                'Prompt on Secure Desktop: ' + ($uac.PromptOnSecureDesktop -eq 1)
                ''
                'UAC Level Interpretation:'
                switch ($uac.ConsentPromptBehaviorAdmin) {
                    0 { '  Admin: Elevate without prompting (Not Recommended!)' }
                    1 { '  Admin: Prompt for credentials on secure desktop' }
                    2 { '  Admin: Prompt for consent on secure desktop' }
                    3 { '  Admin: Prompt for credentials' }
                    4 { '  Admin: Prompt for consent' }
                    5 { '  Admin: Prompt for consent for non-Windows binaries (Default)' }
                }
            } else {
                'Unable to retrieve UAC settings'
            }");
    }

    /// <summary>
    /// Get BitLocker encryption status
    /// </summary>
    private Task<string> GetBitlockerStatus(string[] args)
    {
        return ExecutePowerShellCommand(@"
            $bl = Get-BitLockerVolume -ErrorAction SilentlyContinue
            if ($bl) {
                $bl | Select-Object MountPoint, VolumeStatus, EncryptionPercentage, ProtectionStatus, LockStatus | Format-Table -AutoSize
            } else {
                'BitLocker information not available (may require admin privileges)'
            }");
    }

    /// <summary>
    /// Get password policy
    /// </summary>
    private Task<string> GetPasswordPolicy(string[] args)
    {
        return ExecutePowerShellCommand("net accounts");
    }

    /// <summary>
    /// Get failed login attempts
    /// </summary>
    private Task<string> GetFailedLogins(string[] args)
    {
        var count = args.Length > 0 && int.TryParse(args[0], out int n) ? n : 20;
        return ExecutePowerShellCommand($@"
            Get-WinEvent -FilterHashtable @{{LogName='Security'; Id=4625}} -MaxEvents {count} -ErrorAction SilentlyContinue | 
            Select-Object TimeCreated, @{{N='Account';E={{$_.Properties[5].Value}}}}, @{{N='Source IP';E={{$_.Properties[19].Value}}}} | 
            Format-Table -AutoSize");
    }

    /// <summary>
    /// Get unsigned drivers (potential security risk)
    /// </summary>
    private Task<string> GetUnsignedDrivers(string[] args)
    {
        return ExecutePowerShellCommand(@"
            Get-WmiObject Win32_PnPSignedDriver | 
            Where-Object { $_.IsSigned -eq $false -and $_.DeviceName } | 
            Select-Object DeviceName, DriverVersion, Manufacturer | Format-Table -AutoSize");
    }

    /// <summary>
    /// Get suspicious processes (high CPU, unusual paths, etc.)
    /// </summary>
    private Task<string> GetSuspiciousProcesses(string[] args)
    {
        return ExecutePowerShellCommand(@"
            'High CPU Processes (>5%):'
            Get-Process | Where-Object { $_.CPU -gt 5 } | Sort-Object CPU -Descending | Select-Object -First 10 Name, CPU, WorkingSet64, Path | Format-Table -AutoSize
            ''
            'Processes from Temp folders (potentially suspicious):'
            Get-Process | Where-Object { $_.Path -like '*\Temp\*' -or $_.Path -like '*\AppData\Local\Temp\*' } | Select-Object Name, Path | Format-Table -AutoSize
            ''
            'Processes without company info (potentially suspicious):'
            Get-Process | Where-Object { $_.Company -eq $null -and $_.Path } | Select-Object -First 10 Name, Path | Format-Table -AutoSize");
    }

    /// <summary>
    /// Check auto-run entries (startup programs)
    /// </summary>
    private Task<string> CheckAutoRuns(string[] args)
    {
        return ExecutePowerShellCommand(@"
            'Registry Run Keys (Current User):'
            Get-ItemProperty -Path 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run' -ErrorAction SilentlyContinue | Format-List
            ''
            'Registry Run Keys (Local Machine):'
            Get-ItemProperty -Path 'HKLM:\Software\Microsoft\Windows\CurrentVersion\Run' -ErrorAction SilentlyContinue | Format-List
            ''
            'Scheduled Tasks (non-Microsoft):'
            Get-ScheduledTask | Where-Object { $_.Author -notlike '*Microsoft*' -and $_.State -eq 'Ready' } | Select-Object TaskName, Author, State | Format-Table -AutoSize");
    }

    /// <summary>
    /// Get SMB status and settings
    /// </summary>
    private Task<string> GetSmbStatus(string[] args)
    {
        return ExecutePowerShellCommand(@"
            'SMB Server Configuration:'
            Get-SmbServerConfiguration | Select-Object EnableSMB1Protocol, EnableSMB2Protocol, EncryptData, RejectUnencryptedAccess | Format-List
            ''
            'Active SMB Sessions:'
            Get-SmbSession -ErrorAction SilentlyContinue | Select-Object ClientComputerName, ClientUserName, NumOpens | Format-Table -AutoSize");
    }

    /// <summary>
    /// Get Remote Desktop status
    /// </summary>
    private Task<string> GetRemoteDesktopStatus(string[] args)
    {
        return ExecutePowerShellCommand(@"
            $rdp = Get-ItemProperty -Path 'HKLM:\System\CurrentControlSet\Control\Terminal Server' -ErrorAction SilentlyContinue
            $nla = Get-ItemProperty -Path 'HKLM:\System\CurrentControlSet\Control\Terminal Server\WinStations\RDP-Tcp' -ErrorAction SilentlyContinue
            if ($rdp) {
                'Remote Desktop Enabled: ' + ($rdp.fDenyTSConnections -eq 0)
                'Network Level Authentication: ' + ($nla.UserAuthentication -eq 1)
            }
            ''
            'RDP Port:'
            (Get-ItemProperty -Path 'HKLM:\System\CurrentControlSet\Control\Terminal Server\WinStations\RDP-Tcp' -ErrorAction SilentlyContinue).PortNumber
            ''
            'Remote Desktop Users:'
            Get-LocalGroupMember -Group 'Remote Desktop Users' -ErrorAction SilentlyContinue | Select-Object Name | Format-Table -AutoSize");
    }

    /// <summary>
    /// Get Windows Update status
    /// </summary>
    private Task<string> GetWindowsUpdateStatus(string[] args)
    {
        return ExecutePowerShellCommand(@"
            'Last 10 Installed Updates:'
            Get-HotFix | Sort-Object InstalledOn -Descending | Select-Object -First 10 HotFixID, Description, InstalledOn | Format-Table -AutoSize
            ''
            'Windows Update Service Status:'
            Get-Service wuauserv | Select-Object Name, Status, StartType | Format-Table -AutoSize");
    }

    // ???????????????????????????????????????????????????????????????
    // NETWORK TROUBLESHOOTING TOOLS (IT Support)
    // ???????????????????????????????????????????????????????????????

    /// <summary>
    /// Comprehensive network diagnosis
    /// </summary>
    private async Task<string> DiagnoseNetwork(string[] args)
    {
        var sb = new System.Text.StringBuilder();
        sb.AppendLine("???????????????????????????????????????????????????????????");
        sb.AppendLine("         NETWORK DIAGNOSTIC REPORT");
        sb.AppendLine("???????????????????????????????????????????????????????????");
        sb.AppendLine();

        // Adapter Status
        sb.AppendLine("? NETWORK ADAPTERS:");
        sb.AppendLine(await ExecutePowerShellCommand("Get-NetAdapter | Select-Object Name, Status, LinkSpeed, MacAddress | Format-Table -AutoSize"));

        // IP Configuration
        sb.AppendLine("? IP CONFIGURATION:");
        sb.AppendLine(await ExecutePowerShellCommand("Get-NetIPAddress -AddressFamily IPv4 | Where-Object { $_.InterfaceAlias -notlike '*Loopback*' } | Select-Object InterfaceAlias, IPAddress, PrefixLength | Format-Table -AutoSize"));

        // Gateway
        sb.AppendLine("? DEFAULT GATEWAY:");
        sb.AppendLine(await ExecutePowerShellCommand("Get-NetRoute -DestinationPrefix '0.0.0.0/0' -ErrorAction SilentlyContinue | Select-Object NextHop, InterfaceAlias | Format-Table -AutoSize"));

        // DNS Servers
        sb.AppendLine("? DNS SERVERS:");
        sb.AppendLine(await ExecutePowerShellCommand("Get-DnsClientServerAddress -AddressFamily IPv4 | Where-Object { $_.ServerAddresses } | Select-Object InterfaceAlias, ServerAddresses | Format-Table -AutoSize"));

        // Gateway Ping
        sb.AppendLine("? GATEWAY CONNECTIVITY:");
        sb.AppendLine(await ExecutePowerShellCommand(@"
            $gw = (Get-NetRoute -DestinationPrefix '0.0.0.0/0' -ErrorAction SilentlyContinue | Select-Object -First 1).NextHop
            if ($gw) { Test-Connection $gw -Count 2 -ErrorAction SilentlyContinue | Select-Object Address, ResponseTime, Status | Format-Table -AutoSize }
            else { 'No default gateway found' }"));

        // DNS Resolution
        sb.AppendLine("? DNS RESOLUTION TEST:");
        sb.AppendLine(await ExecutePowerShellCommand("Resolve-DnsName google.com -ErrorAction SilentlyContinue | Select-Object -First 1 Name, IPAddress | Format-Table -AutoSize"));

        // Internet Connectivity
        sb.AppendLine("? INTERNET CONNECTIVITY:");
        sb.AppendLine(await ExecutePowerShellCommand("Test-NetConnection -ComputerName 8.8.8.8 -Port 53 -WarningAction SilentlyContinue | Select-Object ComputerName, RemotePort, TcpTestSucceeded | Format-List"));

        sb.AppendLine("???????????????????????????????????????????????????????????");
        sb.AppendLine("         END OF DIAGNOSTIC REPORT");
        sb.AppendLine("???????????????????????????????????????????????????????????");

        return sb.ToString();
    }

    /// <summary>
    /// Check internet connectivity
    /// </summary>
    private Task<string> CheckInternetConnectivity(string[] args)
    {
        return ExecutePowerShellCommand(@"
            $results = @()
            
            # Test 1: Ping Google DNS
            $ping = Test-Connection 8.8.8.8 -Count 2 -ErrorAction SilentlyContinue
            if ($ping) { $results += 'Ping to 8.8.8.8: SUCCESS (' + ($ping | Measure-Object ResponseTime -Average).Average + 'ms avg)' }
            else { $results += 'Ping to 8.8.8.8: FAILED' }
            
            # Test 2: DNS Resolution
            $dns = Resolve-DnsName google.com -ErrorAction SilentlyContinue
            if ($dns) { $results += 'DNS Resolution: SUCCESS' }
            else { $results += 'DNS Resolution: FAILED' }
            
            # Test 3: HTTPS Connection
            try {
                $web = Invoke-WebRequest -Uri 'https://www.google.com' -TimeoutSec 5 -UseBasicParsing -ErrorAction Stop
                $results += 'HTTPS Connection: SUCCESS (Status: ' + $web.StatusCode + ')'
            } catch {
                $results += 'HTTPS Connection: FAILED'
            }
            
            # Test 4: TCP Port 443
            $tcp = Test-NetConnection -ComputerName google.com -Port 443 -WarningAction SilentlyContinue
            if ($tcp.TcpTestSucceeded) { $results += 'TCP Port 443: OPEN' }
            else { $results += 'TCP Port 443: BLOCKED' }
            
            $results -join ""`n""");
    }

    /// <summary>
    /// Check DNS resolution
    /// </summary>
    private Task<string> CheckDnsResolution(string[] args)
    {
        return ExecutePowerShellCommand(@"
            'DNS Server Configuration:'
            Get-DnsClientServerAddress -AddressFamily IPv4 | Where-Object { $_.ServerAddresses } | Format-Table InterfaceAlias, ServerAddresses -AutoSize
            ''
            'Testing DNS Resolution:'
            @('google.com', 'microsoft.com', 'cloudflare.com') | ForEach-Object {
                $result = Resolve-DnsName $_ -ErrorAction SilentlyContinue
                if ($result) { ""$_ -> "" + ($result | Where-Object { $_.Type -eq 'A' } | Select-Object -First 1).IPAddress }
                else { ""$_ -> FAILED"" }
            }
            ''
            'DNS Cache Status:'
            (Get-DnsClientCache | Measure-Object).Count.ToString() + ' entries in DNS cache'");
    }

    /// <summary>
    /// Check gateway connectivity
    /// </summary>
    private Task<string> CheckGatewayConnectivity(string[] args)
    {
        return ExecutePowerShellCommand(@"
            $gw = (Get-NetRoute -DestinationPrefix '0.0.0.0/0' -ErrorAction SilentlyContinue | Select-Object -First 1).NextHop
            if ($gw) {
                'Default Gateway: ' + $gw
                ''
                'Ping Results:'
                Test-Connection $gw -Count 4 -ErrorAction SilentlyContinue | Format-Table Address, ResponseTime, Status -AutoSize
                ''
                'ARP Entry:'
                Get-NetNeighbor -IPAddress $gw -ErrorAction SilentlyContinue | Select-Object IPAddress, LinkLayerAddress, State | Format-Table -AutoSize
            } else {
                'ERROR: No default gateway configured!'
                ''
                'This usually means:'
                '1. DHCP server is not responding'
                '2. Static IP is misconfigured'
                '3. Network adapter is disconnected'
            }");
    }

    /// <summary>
    /// Check DHCP status
    /// </summary>
    private Task<string> CheckDhcpStatus(string[] args)
    {
        return ExecutePowerShellCommand(@"
            Get-NetIPInterface -AddressFamily IPv4 | 
            Where-Object { $_.InterfaceAlias -notlike '*Loopback*' } |
            Select-Object InterfaceAlias, Dhcp, ConnectionState | Format-Table -AutoSize
            ''
            'DHCP Lease Information:'
            Get-NetIPConfiguration | Where-Object { $_.NetAdapter.Status -eq 'Up' } | ForEach-Object {
                $adapter = $_.InterfaceAlias
                $ipconfig = ipconfig /all | Select-String -Context 0,20 $adapter
                $ipconfig | Select-String 'DHCP|Lease'
            }");
    }

    /// <summary>
    /// Get network reset guide
    /// </summary>
    private Task<string> GetNetworkResetGuide(string[] args)
    {
        return Task.FromResult(@"
???????????????????????????????????????????????????????????
         NETWORK RESET GUIDE
???????????????????????????????????????????????????????????

If you're having network issues, try these steps in order:

STEP 1: Release and Renew IP Address
  Open CMD as Administrator and run:
    ipconfig /release
    ipconfig /renew

STEP 2: Flush DNS Cache
  Open CMD as Administrator and run:
    ipconfig /flushdns

STEP 3: Reset Winsock Catalog
  Open CMD as Administrator and run:
    netsh winsock reset

STEP 4: Reset TCP/IP Stack
  Open CMD as Administrator and run:
    netsh int ip reset

STEP 5: Reset Firewall to Defaults (if needed)
  Open CMD as Administrator and run:
    netsh advfirewall reset

STEP 6: Disable and Re-enable Network Adapter
  1. Open Device Manager
  2. Expand Network Adapters
  3. Right-click your adapter -> Disable
  4. Wait 10 seconds
  5. Right-click -> Enable

STEP 7: Full Network Reset (Windows 10/11)
  Settings -> Network & Internet -> Advanced network settings
  -> Network reset -> Reset now

After any of these steps, RESTART your computer.

???????????????????????????????????????????????????????????
");
    }

    /// <summary>
    /// Adapter-specific diagnostics
    /// </summary>
    private Task<string> AdapterDiagnostics(string[] args)
    {
        return ExecutePowerShellCommand(@"
            Get-NetAdapter | ForEach-Object {
                '???????????????????????????????????????????'
                'Adapter: ' + $_.Name
                '???????????????????????????????????????????'
                'Status: ' + $_.Status
                'Link Speed: ' + $_.LinkSpeed
                'MAC Address: ' + $_.MacAddress
                'Media Type: ' + $_.MediaType
                'Driver: ' + $_.DriverInformation
                ''
                $ipconfig = Get-NetIPConfiguration -InterfaceAlias $_.Name -ErrorAction SilentlyContinue
                if ($ipconfig) {
                    'IPv4 Address: ' + ($ipconfig.IPv4Address.IPAddress -join ', ')
                    'Gateway: ' + ($ipconfig.IPv4DefaultGateway.NextHop -join ', ')
                    'DNS Servers: ' + ($ipconfig.DNSServer.ServerAddresses -join ', ')
                }
                ''
            }");
    }

    /// <summary>
    /// Diagnose connection issues - comprehensive troubleshooting
    /// </summary>
    private async Task<string> DiagnoseConnectionIssues(string[] args)
    {
        var sb = new System.Text.StringBuilder();
        sb.AppendLine("???????????????????????????????????????????????????????????");
        sb.AppendLine("    INTERNET CONNECTION TROUBLESHOOTING");
        sb.AppendLine("???????????????????????????????????????????????????????????");
        sb.AppendLine();

        // Check 1: Adapter Status
        sb.AppendLine("CHECK 1: Network Adapter Status");
        var adapterResult = await ExecutePowerShellCommand("Get-NetAdapter | Where-Object { $_.Status -eq 'Up' } | Select-Object Name, Status | Format-Table -AutoSize");
        sb.AppendLine(adapterResult);
        if (string.IsNullOrWhiteSpace(adapterResult) || adapterResult.Contains("no output"))
        {
            sb.AppendLine("?? ISSUE: No active network adapters found!");
            sb.AppendLine("   FIX: Check if WiFi is turned on or Ethernet cable is connected.");
            sb.AppendLine();
        }

        // Check 2: IP Address
        sb.AppendLine("CHECK 2: IP Address Configuration");
        var ipResult = await ExecutePowerShellCommand("Get-NetIPAddress -AddressFamily IPv4 | Where-Object { $_.InterfaceAlias -notlike '*Loopback*' -and $_.IPAddress -notlike '169.*' } | Select-Object IPAddress, InterfaceAlias | Format-Table -AutoSize");
        sb.AppendLine(ipResult);
        
        var apipa = await ExecutePowerShellCommand("Get-NetIPAddress -AddressFamily IPv4 | Where-Object { $_.IPAddress -like '169.254.*' }");
        if (!string.IsNullOrWhiteSpace(apipa) && apipa.Contains("169.254"))
        {
            sb.AppendLine("?? ISSUE: APIPA address detected (169.254.x.x)!");
            sb.AppendLine("   This means DHCP server is not responding.");
            sb.AppendLine("   FIX: Check router/DHCP server, or set static IP.");
            sb.AppendLine();
        }

        // Check 3: Gateway
        sb.AppendLine("CHECK 3: Default Gateway");
        var gwResult = await ExecutePowerShellCommand("(Get-NetRoute -DestinationPrefix '0.0.0.0/0' -ErrorAction SilentlyContinue | Select-Object -First 1).NextHop");
        sb.AppendLine($"Gateway: {gwResult}");
        if (string.IsNullOrWhiteSpace(gwResult) || gwResult.Contains("error"))
        {
            sb.AppendLine("?? ISSUE: No default gateway configured!");
            sb.AppendLine("   FIX: Check DHCP or configure gateway manually.");
            sb.AppendLine();
        }

        // Check 4: Gateway Ping
        sb.AppendLine("CHECK 4: Gateway Connectivity");
        var gwPing = await ExecutePowerShellCommand(@"
            $gw = (Get-NetRoute -DestinationPrefix '0.0.0.0/0' -ErrorAction SilentlyContinue | Select-Object -First 1).NextHop
            if ($gw) { 
                $result = Test-Connection $gw -Count 2 -ErrorAction SilentlyContinue
                if ($result) { 'Gateway reachable: YES' } else { 'Gateway reachable: NO' }
            } else { 'No gateway' }");
        sb.AppendLine(gwPing);
        if (gwPing.Contains("NO"))
        {
            sb.AppendLine("?? ISSUE: Cannot reach gateway!");
            sb.AppendLine("   FIX: Check physical connection, router status.");
            sb.AppendLine();
        }

        // Check 5: DNS
        sb.AppendLine("CHECK 5: DNS Resolution");
        var dnsResult = await ExecutePowerShellCommand("Resolve-DnsName google.com -ErrorAction SilentlyContinue | Select-Object -First 1 Name, IPAddress");
        sb.AppendLine(dnsResult);
        if (string.IsNullOrWhiteSpace(dnsResult) || dnsResult.Contains("error"))
        {
            sb.AppendLine("?? ISSUE: DNS resolution failed!");
            sb.AppendLine("   FIX: Try changing DNS to 8.8.8.8 or 1.1.1.1");
            sb.AppendLine();
        }

        // Check 6: Internet
        sb.AppendLine("CHECK 6: Internet Connectivity");
        var internetResult = await ExecutePowerShellCommand("Test-NetConnection -ComputerName 8.8.8.8 -Port 53 -WarningAction SilentlyContinue | Select-Object TcpTestSucceeded");
        sb.AppendLine(internetResult);

        sb.AppendLine("???????????????????????????????????????????????????????????");
        sb.AppendLine("    RECOMMENDED ACTIONS");
        sb.AppendLine("???????????????????????????????????????????????????????????");
        sb.AppendLine("1. If adapter is down: Enable WiFi or connect Ethernet");
        sb.AppendLine("2. If IP is 169.254.x.x: Restart router, check DHCP");
        sb.AppendLine("3. If no gateway: Check router or set static IP");
        sb.AppendLine("4. If DNS fails: Use ipconfig /flushdns or change DNS");
        sb.AppendLine("5. If all else fails: Run 'netsh winsock reset' as admin");
        sb.AppendLine("???????????????????????????????????????????????????????????");

        return sb.ToString();
    }
}

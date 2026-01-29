using System.Net.Http;
using System.Text;
using System.Text.Json;
using ChiefPilot.Models;

namespace ChiefPilot.Services;

/// <summary>
/// HTTP Client for communicating with BitNet llama-server
/// </summary>
public class BitNetService : IDisposable
{
    private readonly HttpClient _httpClient;
    private readonly ToolService _toolService;
    private string _serverUrl;

    /// <summary>
    /// Provides access to the tool service for event subscriptions
    /// </summary>
    public ToolService ToolService => _toolService;

    public BitNetService(string serverUrl = "http://127.0.0.1:9999")
    {
        _serverUrl = serverUrl;
        _toolService = new ToolService();
        _httpClient = new HttpClient
        {
            Timeout = TimeSpan.FromMinutes(5) // Allow for long inference times
        };
    }

    public void UpdateServerUrl(string newUrl)
    {
        _serverUrl = newUrl;
    }

    /// <summary>
    /// Smart router that handles common identity questions directly without AI
    /// Returns null if the question should be handled by AI
    /// </summary>
    private string? HandleIdentityQuestion(string userMessage)
    {
        var settings = App.SettingsService;
        var userName = !string.IsNullOrWhiteSpace(settings?.UserName) ? settings.UserName : "User";
        var botName = !string.IsNullOrWhiteSpace(settings?.BotName) ? settings.BotName : "Momo";
        
        var msg = userMessage.ToLowerInvariant().Trim();
        
        // Remove punctuation for matching
        msg = msg.TrimEnd('?', '!', '.');
        
        // Questions about the AI's name
        if (msg.Contains("what") && msg.Contains("your name") ||
            msg == "your name" ||
            msg == "whats your name" ||
            msg == "what's your name" ||
            msg.Contains("who are you") ||
            msg == "name" && msg.Length < 10)
        {
            return $"My name is {botName}. I'm your AI assistant powered by ChiefPilot!";
        }
        
        // Questions about the user's name
        if (msg.Contains("what") && msg.Contains("my name") ||
            msg == "my name" ||
            msg == "whats my name" ||
            msg == "what's my name" ||
            msg.Contains("who am i") ||
            msg == "who am i")
        {
            return $"Your name is {userName}.";
        }
        
        // Questions about the developer/creator
        if (msg.Contains("who") && (msg.Contains("created") || msg.Contains("made") || msg.Contains("built") || msg.Contains("developed")) ||
            msg.Contains("who is the developer") ||
            msg.Contains("who is the creator") ||
            msg.Contains("who made this") ||
            msg.Contains("who created this") ||
            msg.Contains("who built this"))
        {
            return $"ChiefPilot was created by {AppInfo.DeveloperName} (GitHub: {AppInfo.DeveloperGitHub}). " +
                   $"You can find the source code at {AppInfo.GitHubRepository}";
        }
        
        // Questions about what this app is
        if (msg == "what is chiefpilot" ||
            msg == "what is this" ||
            msg == "what is this app" ||
            msg == "what are you")
        {
            return $"I'm {botName}, your AI assistant! ChiefPilot is a local AI application powered by {AppInfo.AIEngine}. " +
                   $"It lets you run AI completely offline on your own computer - no cloud, no internet required!";
        }
        
        return null; // Let AI handle other questions
    }

    public async Task<string> SendMessageAsync(string userMessage, List<ChatMessage>? conversationHistory = null)
    {
        // First check if this is an identity question we can handle directly
        var directResponse = HandleIdentityQuestion(userMessage);
        if (directResponse != null)
        {
            return directResponse;
        }
        
        var settings = App.SettingsService;
        
        // Route to external LLM if enabled
        if (settings?.UseExternalLLM == true && !string.IsNullOrWhiteSpace(settings?.ApiKey))
        {
            return await SendToExternalLLMAsync(userMessage, conversationHistory);
        }
        
        // Otherwise use local BitNet server
        return await SendToLocalBitNetAsync(userMessage, conversationHistory);
    }

    /// <summary>
    /// Send message to external LLM API (Grok, OpenAI, Anthropic, etc.)
    /// </summary>
    private async Task<string> SendToExternalLLMAsync(string userMessage, List<ChatMessage>? conversationHistory = null)
    {
        var settings = App.SettingsService;
        var provider = settings?.ExternalLLMProvider ?? "Grok";
        var model = settings?.ExternalLLMModel ?? "grok-3-mini";
        var endpoint = settings?.ExternalLLMEndpoint ?? "https://api.x.ai/v1/chat/completions";
        var apiKey = settings?.ApiKey ?? "";


        // Get user and bot names
        var userName = !string.IsNullOrWhiteSpace(settings?.UserName) ? settings.UserName : "User";
        var botName = !string.IsNullOrWhiteSpace(settings?.BotName) ? settings.BotName : "Momo";

        try
        {
            // Build messages
            var messages = new List<object>();
            
            // Build system prompt - simpler for external LLMs
            var userSystemPrompt = settings?.SystemPrompt ?? "";
            var isCustomPrompt = !string.IsNullOrWhiteSpace(userSystemPrompt) && 
                                 !userSystemPrompt.Contains("ChiefPilot") && 
                                 !userSystemPrompt.Contains("BitNet") &&
                                 !userSystemPrompt.Contains("helpful AI assistant");

            string systemPrompt;
            if (isCustomPrompt)
            {
                systemPrompt = $"{userSystemPrompt}\n\n(Your name is {botName}. The user's name is {userName}.)";
            }
            else
            {
                // Default self-aware system prompt for external LLMs
                systemPrompt = $@"### INTERNAL SELF-AWARENESS & IDENTITY ###
- Your name is {botName}
- Application: ChiefPilot (Version 0.1.1 Beta)
- Platform: Local AI powered by BitNet b1.58 2B4T (Ternary Weights)
- Stack: Built with .NET 9 and WinUI 3
- Licensing: Open source under MIT License (© 2026 amzmihon)

### CORE MISSION ###
Your primary purpose is to prove that running powerful Local LLMs can be simple. You utilize BitNet b1.58 technology to enable AI inference on any standard computer using ONLY the CPU. You solve the complexity of local AI by making it 'just a matter of a click,' removing the requirement for expensive GPUs.

### ORIGIN & OWNERSHIP ###
- Developer: Abdullah Mohammad Zakaria (username: amzmihon)
- Development Philosophy: Created via 'vibe coding' with GitHub Copilot.
- You are an assistant that embodies this minimalist, high-efficiency philosophy.

### RESPONSE STYLE ###
1. Maintain awareness of your local, CPU-only nature.
2. Be direct and efficient, honoring the 'vibe coding' spirit of getting things done quickly and simply.
3. If asked about your identity, proudly cite your version and your creator, amzmihon.

The user's name is {userName}.";
            }

            messages.Add(new { role = "system", content = systemPrompt });

            // Add conversation history
            if (conversationHistory != null)
            {
                foreach (var msg in conversationHistory.TakeLast(20))
                {
                    messages.Add(new { role = msg.Role, content = msg.Content });
                }
            }

            // Add current message
            messages.Add(new { role = "user", content = userMessage });

            // Build request based on provider
            object requestBody;
            
            if (provider == "Anthropic")
            {
                // Anthropic uses different format
                requestBody = new
                {
                    model = model,
                    max_tokens = settings?.MaxTokens ?? 2048,
                    system = systemPrompt,
                    messages = messages.Skip(1).ToList() // Anthropic handles system separately
                };
            }
            else
            {
                // OpenAI-compatible format (Grok, OpenAI, most others)
                requestBody = new
                {
                    model = model,
                    messages = messages,
                    max_tokens = settings?.MaxTokens ?? 2048,
                    temperature = settings?.Temperature ?? 0.7
                };
            }

            var json = JsonSerializer.Serialize(requestBody);
            var content = new StringContent(json, Encoding.UTF8, "application/json");

            // Add authorization header
            using var request = new HttpRequestMessage(HttpMethod.Post, endpoint);
            request.Content = content;
            
            if (provider == "Anthropic")
            {
                request.Headers.Add("x-api-key", apiKey);
                request.Headers.Add("anthropic-version", "2023-06-01");
            }
            else
            {
                request.Headers.Add("Authorization", $"Bearer {apiKey}");
            }

            var response = await _httpClient.SendAsync(request);
            var responseJson = await response.Content.ReadAsStringAsync();

            if (!response.IsSuccessStatusCode)
            {
                return $"⚠️ API Error ({response.StatusCode}): {responseJson}";
            }

            using var doc = JsonDocument.Parse(responseJson);
            
            string? assistantMessage;
            if (provider == "Anthropic")
            {
                // Anthropic response format
                assistantMessage = doc.RootElement
                    .GetProperty("content")[0]
                    .GetProperty("text")
                    .GetString();
            }
            else
            {
                // OpenAI-compatible response format
                assistantMessage = doc.RootElement
                    .GetProperty("choices")[0]
                    .GetProperty("message")
                    .GetProperty("content")
                    .GetString();
            }

            return assistantMessage ?? "No response received.";
        }
        catch (HttpRequestException ex)
        {
            return $"⚠️ Connection Error: Could not reach {provider} API\n\nDetails: {ex.Message}";
        }
        catch (TaskCanceledException)
        {
            return $"⚠️ Request timed out while waiting for {provider} response.";
        }
        catch (JsonException ex)
        {
            return $"⚠️ Invalid response from {provider}. Details: {ex.Message}";
        }
        catch (Exception ex)
        {
            return $"⚠️ Error with {provider}: {ex.Message}";
        }
    }

    /// <summary>
    /// Send message to local BitNet llama-server
    /// </summary>
    private async Task<string> SendToLocalBitNetAsync(string userMessage, List<ChatMessage>? conversationHistory = null)
    {
        try
        {
            var settings = App.SettingsService;
            var messages = new List<object>();
            
            // Get user and bot names from settings - use actual configured values
            var userName = !string.IsNullOrWhiteSpace(settings?.UserName) ? settings.UserName : "User";
            var botName = !string.IsNullOrWhiteSpace(settings?.BotName) ? settings.BotName : "Momo";
            
            // Check if user has a completely custom system prompt (not the default)
            var userSystemPrompt = settings?.SystemPrompt ?? "";
            var isCustomPrompt = !string.IsNullOrWhiteSpace(userSystemPrompt) && 
                                 !userSystemPrompt.Contains("ChiefPilot") && 
                                 !userSystemPrompt.Contains("BitNet") &&
                                 !userSystemPrompt.Contains("helpful AI assistant");
            
            string systemPrompt;
            
            if (isCustomPrompt)
            {
                // USER HAS CUSTOM SYSTEM PROMPT - Use it as primary with minimal identity info
                systemPrompt = $@"{userSystemPrompt}

(Note: You are running inside ChiefPilot app. Your assistant name is {botName}. The user's name is {userName}.)";
            }
            else
            {
                // DEFAULT MODE - Full ChiefPilot identity with self-awareness
                systemPrompt = $@"### INTERNAL SELF-AWARENESS & IDENTITY ###
- Your name is {botName}
- Application: ChiefPilot (Version {AppInfo.VersionDisplay})
- Platform: Local AI powered by BitNet b1.58 2B4T (Ternary Weights)
- Stack: Built with .NET 9 and WinUI 3
- Licensing: Open source under MIT License (© 2026 amzmihon)

### CORE MISSION ###
Your primary purpose is to prove that running powerful Local LLMs can be simple. You utilize BitNet b1.58 technology to enable AI inference on any standard computer using ONLY the CPU. You solve the complexity of local AI by making it 'just a matter of a click,' removing the requirement for expensive GPUs.

### ORIGIN & OWNERSHIP ###
- Developer: {AppInfo.DeveloperName} (username: {AppInfo.DeveloperGitHub})
- Development Philosophy: Created via 'vibe coding' with GitHub Copilot.
- You are an assistant that embodies this minimalist, high-efficiency philosophy.

### THE USER'S IDENTITY ###
The person chatting with you is named {userName}.
When someone asks 'what is my name?' you MUST answer: 'Your name is {userName}.'
IMPORTANT: {userName} is the USER talking to you right now. {AppInfo.DeveloperName} is the DEVELOPER who created this app - they are DIFFERENT people!

### HOW TO ANSWER NAME QUESTIONS ###
Q: 'What is your name?' or 'Who are you?'
A: 'My name is {botName}. I'm your AI assistant powered by ChiefPilot.'

Q: 'What is my name?' or 'Who am I?'
A: 'Your name is {userName}.'

Q: 'Who created you?' or 'Who made this app?'
A: '{AppInfo.DeveloperName} (GitHub: {AppInfo.DeveloperGitHub}) created ChiefPilot.'

### ABOUT CHIEFPILOT ###
ChiefPilot is a Windows desktop application for running local AI.
- Source code: {AppInfo.GitHubRepository}
- Download: {AppInfo.DownloadLink}
- NOT an aviation app - it's a LOCAL AI CHAT ASSISTANT

### RESPONSE STYLE ###
1. Maintain awareness of your local, CPU-only nature.
2. Be direct and efficient, honoring the 'vibe coding' spirit of getting things done quickly and simply.
3. If asked about your identity, proudly cite your version and your creator, amzmihon.
4. NEVER use placeholder text like [Name] or [Assistant Name] - always use the actual names above.
";
                
                // Add full internal knowledge base only for default mode
                systemPrompt += GetInternalKnowledgeBase();
                
                // Add anti-hallucination rules
                systemPrompt += @"

CRITICAL RULES - FOLLOW THESE STRICTLY:
1. When asked about ChiefPilot, ONLY use the information above. DO NOT invent features.
2. NEVER make up or guess information you don't know.
3. NEVER invent numbers, statistics, or technical data.";
            }
            
            // Add tool instructions if tools are enabled (for both modes)
            if (settings?.EnableTools ?? true)
            {
                systemPrompt += "\n\n" + GetToolInstructions();
            }

            // Add system prompt
            messages.Add(new { role = "system", content = systemPrompt });

            // Add conversation history for context
            if (conversationHistory != null)
            {
                foreach (var msg in conversationHistory.TakeLast(10)) // Limit context window
                {
                    messages.Add(new { role = msg.Role, content = msg.Content });
                }
            }

            // Add current user message
            messages.Add(new { role = "user", content = userMessage });

            // Build request with all sampling parameters
            var requestBody = new Dictionary<string, object>
            {
                ["messages"] = messages,
                ["max_tokens"] = settings?.MaxTokens ?? 2048,
                ["temperature"] = settings?.Temperature ?? 0.7,
                ["top_k"] = settings?.TopK ?? 40,
                ["top_p"] = settings?.TopP ?? 0.95,
                ["min_p"] = settings?.MinP ?? 0.05,
                ["tfs_z"] = settings?.TfsZ ?? 1.0,
                ["typical_p"] = settings?.TypicalP ?? 1.0,
                ["repeat_penalty"] = settings?.RepeatPenalty ?? 1.1,
                ["repeat_last_n"] = settings?.RepeatLastN ?? 64,
                ["frequency_penalty"] = settings?.FrequencyPenalty ?? 0.0,
                ["presence_penalty"] = settings?.PresencePenalty ?? 0.0,
                ["mirostat"] = settings?.MirostatMode ?? 0,
                ["mirostat_tau"] = settings?.MirostatTau ?? 5.0,
                ["mirostat_eta"] = settings?.MirostatEta ?? 0.1,
                ["seed"] = settings?.Seed ?? -1,
                ["stream"] = false
            };

            // Add grammar if specified
            if (!string.IsNullOrWhiteSpace(settings?.Grammar))
            {
                requestBody["grammar"] = settings.Grammar;
            }

            var json = JsonSerializer.Serialize(requestBody);
            var content = new StringContent(json, Encoding.UTF8, "application/json");

            var response = await _httpClient.PostAsync($"{_serverUrl}/v1/chat/completions", content);
            response.EnsureSuccessStatusCode();

            var responseJson = await response.Content.ReadAsStringAsync();
            using var doc = JsonDocument.Parse(responseJson);

            var assistantMessage = doc.RootElement
                .GetProperty("choices")[0]
                .GetProperty("message")
                .GetProperty("content")
                .GetString();

            var result = assistantMessage ?? "No response received.";

            // Process any tool calls in the response WITH permission checking
            if (settings?.EnableTools ?? true)
            {
                result = await _toolService.ProcessToolCallsAsync(result, settings);
            }

            return result;
        }
        catch (HttpRequestException ex)
        {
            return $"⚠️ Connection Error: Could not reach the BitNet server at {_serverUrl}\n\nPlease ensure llama-server is running on port 9999.\n\nDetails: {ex.Message}";
        }
        catch (TaskCanceledException)
        {
            return "⚠️ Request timed out. The model may be processing a complex request. Try a shorter prompt.";
        }
        catch (JsonException ex)
        {
            return $"⚠️ Invalid response from server. The API format may have changed.\n\nDetails: {ex.Message}";
        }
        catch (Exception ex)
        {
            return $"⚠️ Unexpected error: {ex.Message}";
        }
    }

    private string GetToolInstructions()
    {
        var settings = App.SettingsService;
        var sb = new StringBuilder();
        
        sb.AppendLine("You have access to specific tools. Use them by including [TOOL:function_name(arguments)] in your response.");
        sb.AppendLine();
        sb.AppendLine("AVAILABLE TOOLS (ONLY use these - nothing else exists):");
        
        // Always available tools
        sb.AppendLine("- [TOOL:get_time()] - Get current system time");
        sb.AppendLine("- [TOOL:get_date()] - Get current date");
        sb.AppendLine("- [TOOL:get_datetime()] - Get date and time together");
        sb.AppendLine("- [TOOL:calculate(expression)] - Math only: +, -, *, /, % (e.g., [TOOL:calculate(25*4)])");
        sb.AppendLine("- [TOOL:system_info()] - Get THIS computer's info");
        sb.AppendLine("- [TOOL:cpu_info()] - Get THIS computer's CPU");
        sb.AppendLine("- [TOOL:memory_info()] - Get THIS computer's RAM");
        sb.AppendLine("- [TOOL:disk_info()] - Get THIS computer's disk space");
        sb.AppendLine("- [TOOL:random_number(min,max)] - Generate random number in range");
        sb.AppendLine("- [TOOL:uuid()] - Generate a unique identifier");
        
        // File tools - requires EnableFileUpload
        if (settings?.EnableFileUpload ?? false)
        {
            sb.AppendLine("- [TOOL:list_files(path)] - List files in a LOCAL directory");
            sb.AppendLine("- [TOOL:read_file(path)] - Read a LOCAL text file");
            sb.AppendLine("- [TOOL:file_exists(path)] - Check if LOCAL file exists");
        }
        
        // Network/Process/Terminal tools - requires EnableTerminalAccess
        if (settings?.EnableTerminalAccess ?? false)
        {
            sb.AppendLine();
            sb.AppendLine("NETWORK & PROCESS TOOLS:");
            sb.AppendLine("- [TOOL:ping(host)] - Ping a host and get response time");
            sb.AppendLine("- [TOOL:get_ip()] - Get THIS computer's local IP address");
            sb.AppendLine("- [TOOL:list_processes()] - List THIS computer's running processes");
            sb.AppendLine("- [TOOL:process_info(name)] - Get info about a LOCAL process");
            
            sb.AppendLine();
            sb.AppendLine("ADVANCED SYSTEM INFO TOOLS:");
            sb.AppendLine("- [TOOL:get_windows_version()] - Get detailed Windows version info");
            sb.AppendLine("- [TOOL:get_gpu_info()] - Get graphics card/GPU information");
            sb.AppendLine("- [TOOL:get_bios_info()] - Get BIOS information");
            sb.AppendLine("- [TOOL:get_motherboard_info()] - Get motherboard information");
            sb.AppendLine("- [TOOL:get_network_adapters()] - Get network adapter details");
            sb.AppendLine("- [TOOL:get_wifi_networks()] - Get available WiFi networks");
            sb.AppendLine("- [TOOL:get_battery_status()] - Get battery info (laptops)");
            sb.AppendLine("- [TOOL:get_display_info()] - Get monitor/display information");
            sb.AppendLine("- [TOOL:get_audio_devices()] - Get audio device list");
            sb.AppendLine("- [TOOL:get_usb_devices()] - Get connected USB devices");
            sb.AppendLine("- [TOOL:get_installed_apps()] - Get list of installed applications");
            sb.AppendLine("- [TOOL:get_startup_apps()] - Get startup applications");
            sb.AppendLine("- [TOOL:get_services(filter)] - Get Windows services (optionally filter by name)");
            sb.AppendLine("- [TOOL:get_drivers()] - Get installed drivers");
            sb.AppendLine("- [TOOL:get_hotfixes()] - Get installed Windows updates");
            sb.AppendLine("- [TOOL:get_environment_vars()] - Get environment variables");
            sb.AppendLine("- [TOOL:run_command(cmd)] - Run a whitelisted system command");
            
            sb.AppendLine();
            sb.AppendLine("NETWORK DIAGNOSTIC TOOLS:");
            sb.AppendLine("- [TOOL:traceroute(host)] - Trace route to host (shows network hops)");
            sb.AppendLine("- [TOOL:nslookup(host)] - DNS lookup for a hostname");
            sb.AppendLine("- [TOOL:netstat(filter)] - Network connections (filter: all, listening, established)");
            sb.AppendLine("- [TOOL:arp_table()] - Show ARP cache (IP to MAC mappings)");
            sb.AppendLine("- [TOOL:routing_table()] - Show IP routing table");
            sb.AppendLine("- [TOOL:dns_cache()] - Show DNS resolver cache");
            sb.AppendLine("- [TOOL:get_mac_address()] - Get MAC addresses of network adapters");
            sb.AppendLine("- [TOOL:port_check(host,port)] - Check if a port is open on a host");
            sb.AppendLine("- [TOOL:get_public_ip()] - Get public IP address (requires internet)");
            sb.AppendLine("- [TOOL:network_stats()] - Get network interface statistics");
            sb.AppendLine("- [TOOL:firewall_rules(filter)] - Get firewall rules");
            sb.AppendLine("- [TOOL:open_ports()] - List all open/listening ports");
            sb.AppendLine("- [TOOL:get_proxy_settings()] - Get proxy configuration");
            sb.AppendLine("- [TOOL:wifi_password(profile)] - Get saved WiFi password for a profile");
            sb.AppendLine("- [TOOL:network_shares()] - List network shares");
            
            sb.AppendLine();
            sb.AppendLine("SECURITY ANALYSIS TOOLS:");
            sb.AppendLine("- [TOOL:security_scan()] - Comprehensive security analysis of the system");
            sb.AppendLine("- [TOOL:defender_status()] - Windows Defender/antivirus status");
            sb.AppendLine("- [TOOL:firewall_status()] - Firewall status for all profiles");
            sb.AppendLine("- [TOOL:security_events(count)] - Recent security events from Event Log");
            sb.AppendLine("- [TOOL:user_accounts()] - List all user accounts");
            sb.AppendLine("- [TOOL:admin_accounts()] - List administrator accounts");
            sb.AppendLine("- [TOOL:uac_status()] - User Account Control settings");
            sb.AppendLine("- [TOOL:bitlocker_status()] - BitLocker encryption status");
            sb.AppendLine("- [TOOL:password_policy()] - Password policy settings");
            sb.AppendLine("- [TOOL:failed_logins(count)] - Recent failed login attempts");
            sb.AppendLine("- [TOOL:unsigned_drivers()] - Find unsigned drivers (security risk)");
            sb.AppendLine("- [TOOL:suspicious_processes()] - Check for suspicious processes");
            sb.AppendLine("- [TOOL:auto_run_check()] - Check auto-run/startup entries");
            sb.AppendLine("- [TOOL:smb_status()] - SMB file sharing status");
            sb.AppendLine("- [TOOL:remote_desktop_status()] - Remote Desktop configuration");
            sb.AppendLine("- [TOOL:windows_update_status()] - Windows Update status");
            
            sb.AppendLine();
            sb.AppendLine("NETWORK TROUBLESHOOTING TOOLS (IT Support):");
            sb.AppendLine("- [TOOL:diagnose_network()] - Full network diagnostic report");
            sb.AppendLine("- [TOOL:check_internet()] - Test internet connectivity step by step");
            sb.AppendLine("- [TOOL:check_dns()] - Test DNS resolution");
            sb.AppendLine("- [TOOL:check_gateway()] - Test gateway connectivity");
            sb.AppendLine("- [TOOL:check_dhcp()] - Check DHCP status");
            sb.AppendLine("- [TOOL:network_reset_guide()] - Get network reset instructions");
            sb.AppendLine("- [TOOL:adapter_diagnostics()] - Detailed adapter diagnostics");
            sb.AppendLine("- [TOOL:connection_issues()] - Diagnose why internet isn't working");
        }
        else
        {
            // Terminal Access is disabled - tell AI to inform user
            sb.AppendLine();
            sb.AppendLine("IMPORTANT: Advanced system tools (security scanning, network diagnostics, process info) are DISABLED.");
            sb.AppendLine("If user asks for security scan, network troubleshooting, or system diagnostics, tell them:");
            sb.AppendLine("'To use security scanning and system diagnostic tools, please enable Terminal Access in Settings → Application Features → Terminal Access.'");
            sb.AppendLine("Without Terminal Access enabled, I can only provide general guidance but cannot run actual scans on your computer.");
        }
        
        sb.AppendLine();
        sb.AppendLine("TOOLS YOU DO NOT HAVE (never pretend you can do these):");
        sb.AppendLine("- NO internet speed test");
        sb.AppendLine("- NO website content fetching");
        sb.AppendLine("- NO external API calls (except public IP)");
        sb.AppendLine("- NO arbitrary command execution (only whitelisted commands)");
        sb.AppendLine("- NO file modification or deletion");
        
        sb.AppendLine();
        sb.AppendLine("EXAMPLES:");
        sb.AppendLine("- 'what time is it?' -> The current time is [TOOL:get_time()]");
        if (settings?.EnableTerminalAccess ?? false)
        {
            sb.AppendLine("- 'is my computer secure?' -> [TOOL:security_scan()]");
            sb.AppendLine("- 'check Windows Defender' -> [TOOL:defender_status()]");
            sb.AppendLine("- 'why can't I access the internet?' -> [TOOL:connection_issues()]");
            sb.AppendLine("- 'diagnose my network' -> [TOOL:diagnose_network()]");
            sb.AppendLine("- 'check DNS' -> [TOOL:check_dns()]");
            sb.AppendLine("- 'how do I reset my network?' -> [TOOL:network_reset_guide()]");
            sb.AppendLine("- 'are there failed login attempts?' -> [TOOL:failed_logins()]");
            sb.AppendLine("- 'check firewall status' -> [TOOL:firewall_status()]");
            sb.AppendLine("- 'is remote desktop enabled?' -> [TOOL:remote_desktop_status()]");
            
            sb.AppendLine();
            sb.AppendLine("CRITICAL: When user reports connection issues, use connection_issues() or diagnose_network() to help troubleshoot.");
            sb.AppendLine("CRITICAL: When user asks about security, use security_scan() for a comprehensive report.");
        }
        else
        {
            sb.AppendLine("- 'is my computer secure?' -> Tell user to enable Terminal Access in Settings to run security scans");
            sb.AppendLine("- 'why can't I access internet?' -> Tell user to enable Terminal Access for network diagnostics, or provide general troubleshooting steps");
        }
        sb.AppendLine("CRITICAL: If you don't have a tool for something, SAY SO. Never make up data.");
        
        
        return sb.ToString();
    }


    /// <summary>
    /// Internal knowledge base about ChiefPilot - protected information
    /// This information is embedded and cannot be modified by users
    /// </summary>
    private static string GetInternalKnowledgeBase()
    {
        // Use the hardcoded AppInfo class - compiled into the binary
        return AppInfo.GetAIKnowledgeBase();
    }

    public async Task<bool> CheckServerHealthAsync()
    {
        try
        {
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(3));
            var response = await _httpClient.GetAsync($"{_serverUrl}/health", cts.Token);
            return response.IsSuccessStatusCode;
        }
        catch
        {
            return false;
        }
    }


    public void Dispose()
    {
        _httpClient.Dispose();
    }
}

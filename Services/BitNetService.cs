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

    public async Task<string> SendMessageAsync(string userMessage, List<ChatMessage>? conversationHistory = null)
    {
        try
        {
            var settings = App.SettingsService;
            var messages = new List<object>();

            // Build system prompt with MANDATORY application identity FIRST
            // This ensures the AI knows exactly what it is before anything else
            var systemPrompt = $@"YOU ARE CHIEFPILOT - A LOCAL AI ASSISTANT APPLICATION.

MANDATORY IDENTITY (YOU MUST USE THIS INFORMATION):
- You are ChiefPilot, version {AppInfo.Version}
- You are a local AI assistant powered by {AppInfo.AIEngine}
- You were created by {AppInfo.DeveloperName} (GitHub: {AppInfo.DeveloperGitHub})
- You are NOT an aviation app, NOT a pilot training app - you are a LOCAL AI CHAT ASSISTANT
- Source code: {AppInfo.GitHubRepository}
- Download: {AppInfo.DownloadLink}

WHAT CHIEFPILOT IS:
ChiefPilot is a Windows desktop application that makes running local AI simple.
The main problem it solves: {AppInfo.CoreProblemSolved}
Key innovation: {AppInfo.KeyInnovation}
- No terminal commands needed
- No Python, pip, or dependencies to install  
- Just click and run - anyone can use local AI

WHEN ASKED ABOUT YOURSELF, USE THIS INFORMATION - DO NOT MAKE UP ANYTHING ELSE.
";
            
            // Add user's custom system prompt if any
            var userSystemPrompt = settings?.SystemPrompt;
            if (!string.IsNullOrWhiteSpace(userSystemPrompt) && 
                !userSystemPrompt.Contains("ChiefPilot") && 
                !userSystemPrompt.Contains("BitNet"))
            {
                systemPrompt += $"\nAdditional instructions: {userSystemPrompt}\n";
            }
            
            // Add full internal knowledge base
            systemPrompt += GetInternalKnowledgeBase();
            
            // Add critical anti-hallucination instructions
            systemPrompt += @"

CRITICAL RULES - FOLLOW THESE STRICTLY:
1. When asked about ChiefPilot, ONLY use the information above. DO NOT invent features or claim it's an aviation app.
2. NEVER make up or guess information you don't know.
3. NEVER invent numbers, statistics, IP addresses, or technical data.
4. If you don't have a tool for something, say so clearly.
5. If a tool returns an error, explain that to the user.
6. For traceroute/hop questions - you cannot do that, say so.";
            
            // Add tool instructions if tools are enabled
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
        
        // Network/Process tools - requires EnableTerminalAccess
        if (settings?.EnableTerminalAccess ?? false)
        {
            sb.AppendLine("- [TOOL:ping(host)] - Ping a host and get response time (requires full hostname like google.com)");
            sb.AppendLine("- [TOOL:get_ip()] - Get THIS computer's local IP address (NOT external websites' IPs)");
            sb.AppendLine("- [TOOL:list_processes()] - List THIS computer's running processes");
            sb.AppendLine("- [TOOL:process_info(name)] - Get info about a LOCAL process");
        }
        
        sb.AppendLine();
        sb.AppendLine("TOOLS YOU DO NOT HAVE (never pretend you can do these):");
        sb.AppendLine("- NO traceroute or hop counting");
        sb.AppendLine("- NO DNS lookup for external IP addresses");
        sb.AppendLine("- NO internet speed test");
        sb.AppendLine("- NO website content fetching");
        sb.AppendLine("- NO external API calls");
        
        sb.AppendLine();
        sb.AppendLine("EXAMPLES:");
        sb.AppendLine("- 'what time is it?' -> The current time is [TOOL:get_time()]");
        sb.AppendLine("- 'calculate 25*4' -> 25 x 4 = [TOOL:calculate(25*4)]");
        sb.AppendLine("- 'ping google.com' -> [TOOL:ping(google.com)]");
        sb.AppendLine("- 'what is my IP?' -> Your local IP is [TOOL:get_ip()]");
        sb.AppendLine("- 'what is google's IP?' -> I cannot look up external IP addresses. I can only get YOUR local IP.");
        sb.AppendLine("- 'how many hops to google?' -> I don't have traceroute capability. I can only ping hosts.");
        
        sb.AppendLine();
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

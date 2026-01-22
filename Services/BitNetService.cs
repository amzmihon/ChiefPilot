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

            // Build system prompt with tool instructions if enabled
            var systemPrompt = settings?.SystemPrompt ?? "You are ChiefPilot, a helpful AI assistant powered by BitNet b1.58 2B4T running locally. Be concise, accurate, and helpful.";
            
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

            // Process any tool calls in the response
            if (settings?.EnableTools ?? true)
            {
                result = await _toolService.ProcessToolCallsAsync(result);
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
        return @"You have access to tools to help answer questions. When you need real-time information or to perform calculations, use tools by including them in your response with this format: [TOOL:function_name(arguments)]

AVAILABLE TOOLS:
- [TOOL:get_time()] - Get current time
- [TOOL:get_date()] - Get current date  
- [TOOL:get_datetime()] - Get date and time
- [TOOL:calculate(expression)] - Math calculation (e.g., [TOOL:calculate(15*7+3)])
- [TOOL:system_info()] - Get computer info
- [TOOL:cpu_info()] - Get CPU details
- [TOOL:memory_info()] - Get RAM usage
- [TOOL:disk_info()] - Get disk space
- [TOOL:list_files(path)] - List files in a directory
- [TOOL:file_exists(path)] - Check if file exists
- [TOOL:random_number(min,max)] - Generate random number
- [TOOL:ping(host)] - Ping a network host
- [TOOL:get_ip()] - Get local IP address

EXAMPLES:
- User asks ""what time is it?"" → Respond: The current time is [TOOL:get_time()]
- User asks ""calculate 25 * 4"" → Respond: 25 × 4 = [TOOL:calculate(25*4)]
- User asks ""how much RAM?"" → Respond: [TOOL:memory_info()]

Use tools naturally in your responses when they would be helpful.";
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

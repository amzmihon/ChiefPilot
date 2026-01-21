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
    private string _serverUrl;

    public BitNetService(string serverUrl = "http://127.0.0.1:9999")
    {
        _serverUrl = serverUrl;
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

            // Add system prompt from settings
            messages.Add(new 
            { 
                role = "system", 
                content = settings?.SystemPrompt ?? "You are ChiefPilot, a helpful AI assistant powered by BitNet b1.58 2B4T running locally. Be concise, accurate, and helpful." 
            });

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

            return assistantMessage ?? "No response received.";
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

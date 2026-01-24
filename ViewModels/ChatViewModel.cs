using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Management;
using ChiefPilot.Models;
using ChiefPilot.Services;

namespace ChiefPilot.ViewModels;

/// <summary>
/// ViewModel for chat messages with observable properties
/// </summary>
public class ChatMessageViewModel : INotifyPropertyChanged
{
    private string _content = string.Empty;
    private string _role = "user";
    private string _timestamp = DateTime.Now.ToString("HH:mm");
    private bool _isUser;

    public string Content
    {
        get => _content;
        set { _content = value; OnPropertyChanged(); }
    }

    public string Role
    {
        get => _role;
        set { _role = value; OnPropertyChanged(); }
    }

    public string Timestamp
    {
        get => _timestamp;
        set { _timestamp = value; OnPropertyChanged(); }
    }

    public bool IsUser
    {
        get => _isUser;
        set { _isUser = value; OnPropertyChanged(); }
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    protected void OnPropertyChanged([CallerMemberName] string? propertyName = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }

    public ChatMessageViewModel(string content, string role)
    {
        Content = content;
        Role = role;
        IsUser = role.Equals("user", StringComparison.OrdinalIgnoreCase);
        Timestamp = DateTime.Now.ToString("HH:mm");
    }

    public static ChatMessageViewModel FromModel(ChatMessage message)
    {
        return new ChatMessageViewModel(message.Content, message.Role)
        {
            Timestamp = message.Timestamp.ToString("HH:mm")
        };
    }
}

/// <summary>
/// ViewModel for the Chat Page
/// </summary>
public class ChatViewModel : INotifyPropertyChanged
{
    public ObservableCollection<ChatMessageViewModel> Messages { get; } = new();
    
    private readonly List<ChatMessage> _conversationHistory = new();
    private readonly ChatHistoryService _historyService;
    private string? _currentSessionId;

    public event PropertyChangedEventHandler? PropertyChanged;
    
    /// <summary>
    /// Current session ID for history tracking
    /// </summary>
    public string? CurrentSessionId => _currentSessionId;

    protected void OnPropertyChanged([CallerMemberName] string? propertyName = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }

    public ChatViewModel()
    {
        _historyService = App.ChatHistoryService;
        
        // Add welcome message
        AddWelcomeMessage();
    }

    private void AddWelcomeMessage()
    {
        var cpuName = GetCpuName();
        var welcomeMessage = new ChatMessageViewModel(
            "Welcome to ChiefPilot!\n\n" +
            $"I'm your local AI assistant powered by BitNet b1.58 2B4T running on your {cpuName}.\n\n" +
            "Type a message below to start chatting!",
            "assistant");
        
        Messages.Add(welcomeMessage);
    }

    private static string GetCpuName()
    {
        try
        {
            using var searcher = new ManagementObjectSearcher("SELECT Name FROM Win32_Processor");
            foreach (var obj in searcher.Get())
            {
                var name = obj["Name"]?.ToString();
                if (!string.IsNullOrEmpty(name))
                {
                    // Clean up the CPU name (remove extra spaces)
                    return System.Text.RegularExpressions.Regex.Replace(name.Trim(), @"\s+", " ");
                }
            }
        }
        catch { }
        
        return "CPU";
    }

    public async Task SendMessageAsync(string userMessage)
    {
        if (string.IsNullOrWhiteSpace(userMessage)) return;

        // Create session if this is the first message
        if (_currentSessionId == null)
        {
            var session = _historyService.CreateSession();
            _currentSessionId = session.Id;
        }

        // Add user message to UI
        var userViewModel = new ChatMessageViewModel(userMessage, "user");
        Messages.Add(userViewModel);
        
        // Add to history
        var userChatMessage = new ChatMessage 
        { 
            Role = "user", 
            Content = userMessage,
            Timestamp = DateTime.Now
        };
        _conversationHistory.Add(userChatMessage);
        
        // Save to persistent history
        _historyService.AddMessageToSession(_currentSessionId, userChatMessage);

        try
        {
            // Get AI response
            var response = await App.BitNetService.SendMessageAsync(
                userMessage, 
                _conversationHistory.SkipLast(1).ToList());

            // Add assistant response to UI
            var assistantViewModel = new ChatMessageViewModel(response, "assistant");
            Messages.Add(assistantViewModel);
            
            // Add to history
            var assistantChatMessage = new ChatMessage 
            { 
                Role = "assistant", 
                Content = response,
                Timestamp = DateTime.Now
            };
            _conversationHistory.Add(assistantChatMessage);
            
            // Save to persistent history
            _historyService.AddMessageToSession(_currentSessionId, assistantChatMessage);
        }
        catch (Exception ex)
        {
            // Show error as system message
            var errorViewModel = new ChatMessageViewModel(
                $"Error: {ex.Message}", 
                "assistant");
            Messages.Add(errorViewModel);
        }
    }

    public void ClearConversation()
    {
        Messages.Clear();
        _conversationHistory.Clear();
        _currentSessionId = null; // Start fresh session on next message
        AddWelcomeMessage();
    }

    /// <summary>
    /// Start a new chat session
    /// </summary>
    public void StartNewSession()
    {
        ClearConversation();
    }

    /// <summary>
    /// Load a previous chat session
    /// </summary>
    public void LoadSession(string sessionId)
    {
        var session = _historyService.GetSession(sessionId);
        if (session == null) return;

        Messages.Clear();
        _conversationHistory.Clear();
        _currentSessionId = sessionId;

        // Add welcome message first
        AddWelcomeMessage();

        // Load all messages from session
        foreach (var message in session.Messages)
        {
            var viewModel = ChatMessageViewModel.FromModel(message);
            Messages.Add(viewModel);
            _conversationHistory.Add(message);
        }
    }
}

using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Management;
using ChiefPilot.Models;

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

    public event PropertyChangedEventHandler? PropertyChanged;

    protected void OnPropertyChanged([CallerMemberName] string? propertyName = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }

    public ChatViewModel()
    {
        // Add welcome message
        AddWelcomeMessage();
    }

    private void AddWelcomeMessage()
    {
        var cpuName = GetCpuName();
        var welcomeMessage = new ChatMessageViewModel(
            "?? Welcome to ChiefPilot!\n\n" +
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

        // Add user message to UI
        var userViewModel = new ChatMessageViewModel(userMessage, "user");
        Messages.Add(userViewModel);
        
        // Add to history
        _conversationHistory.Add(new ChatMessage 
        { 
            Role = "user", 
            Content = userMessage 
        });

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
            _conversationHistory.Add(new ChatMessage 
            { 
                Role = "assistant", 
                Content = response 
            });
        }
        catch (Exception ex)
        {
            // Show error as system message
            var errorViewModel = new ChatMessageViewModel(
                $"?? Error: {ex.Message}", 
                "assistant");
            Messages.Add(errorViewModel);
        }
    }

    public void ClearConversation()
    {
        Messages.Clear();
        _conversationHistory.Clear();
        AddWelcomeMessage();
    }
}

using System.Text.Json;
using ChiefPilot.Models;

namespace ChiefPilot.Services;

/// <summary>
/// Service for managing chat history persistence
/// Supports per-user history when UserService is active
/// </summary>
public class ChatHistoryService
{
    private string _historyPath;
    private List<ChatSession> _sessions = new();
    
    public event EventHandler? HistoryChanged;

    public ChatHistoryService()
    {
        var appDataPath = GetDefaultDataPath();
        Directory.CreateDirectory(appDataPath);
        _historyPath = Path.Combine(appDataPath, "chat_history.json");
        
        LoadHistory();
    }

    private static string GetDefaultDataPath()
    {
        return Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "ChiefPilot");
    }

    /// <summary>
    /// Load history for a specific user
    /// </summary>
    public void LoadForUser(string userDataPath)
    {
        _historyPath = Path.Combine(userDataPath, "chat_history.json");
        LoadHistory();
    }

    /// <summary>
    /// Reset to default (non-user) history path
    /// </summary>
    public void ResetToDefault()
    {
        _historyPath = Path.Combine(GetDefaultDataPath(), "chat_history.json");
        LoadHistory();
    }

    /// <summary>
    /// Load all chat sessions from disk
    /// </summary>
    private void LoadHistory()
    {
        try
        {
            if (File.Exists(_historyPath))
            {
                var json = File.ReadAllText(_historyPath);
                _sessions = JsonSerializer.Deserialize<List<ChatSession>>(json) ?? new List<ChatSession>();
            }
            else
            {
                _sessions = new List<ChatSession>();
            }
        }
        catch
        {
            _sessions = new List<ChatSession>();
        }
        
        HistoryChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>
    /// Save all chat sessions to disk
    /// </summary>
    public void SaveHistory()
    {
        try
        {
            var json = JsonSerializer.Serialize(_sessions, new JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(_historyPath, json);
        }
        catch { }
    }

    /// <summary>
    /// Get all chat sessions, ordered by most recent first
    /// </summary>
    public List<ChatSession> GetAllSessions()
    {
        return _sessions.OrderByDescending(s => s.LastUpdated).ToList();
    }

    /// <summary>
    /// Get a specific session by ID
    /// </summary>
    public ChatSession? GetSession(string sessionId)
    {
        return _sessions.FirstOrDefault(s => s.Id == sessionId);
    }

    /// <summary>
    /// Create a new chat session
    /// </summary>
    public ChatSession CreateSession(string? title = null)
    {
        var session = new ChatSession
        {
            Id = Guid.NewGuid().ToString(),
            Title = title ?? $"Chat {DateTime.Now:MMM d, h:mm tt}",
            CreatedAt = DateTime.Now,
            LastUpdated = DateTime.Now,
            Messages = new List<ChatMessage>()
        };
        
        _sessions.Add(session);
        SaveHistory();
        HistoryChanged?.Invoke(this, EventArgs.Empty);
        
        return session;
    }

    /// <summary>
    /// Update an existing session with new messages
    /// </summary>
    public void UpdateSession(string sessionId, List<ChatMessage> messages)
    {
        var session = _sessions.FirstOrDefault(s => s.Id == sessionId);
        if (session != null)
        {
            session.Messages = messages;
            session.LastUpdated = DateTime.Now;
            
            // Auto-generate title from first user message if title is default
            if (session.Title.StartsWith("Chat ") && messages.Count > 0)
            {
                var firstUserMessage = messages.FirstOrDefault(m => m.Role == "user");
                if (firstUserMessage != null)
                {
                    // Take first 50 characters as title
                    var title = firstUserMessage.Content.Length > 50 
                        ? firstUserMessage.Content.Substring(0, 47) + "..." 
                        : firstUserMessage.Content;
                    session.Title = title.Replace("\n", " ").Trim();
                }
            }
            
            SaveHistory();
            HistoryChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    /// <summary>
    /// Add a message to a session
    /// </summary>
    public void AddMessageToSession(string sessionId, ChatMessage message)
    {
        var session = _sessions.FirstOrDefault(s => s.Id == sessionId);
        if (session != null)
        {
            session.Messages.Add(message);
            session.LastUpdated = DateTime.Now;
            
            // Auto-generate title from first user message
            if (session.Title.StartsWith("Chat ") && message.Role == "user" && session.Messages.Count(m => m.Role == "user") == 1)
            {
                var title = message.Content.Length > 50 
                    ? message.Content.Substring(0, 47) + "..." 
                    : message.Content;
                session.Title = title.Replace("\n", " ").Trim();
            }
            
            SaveHistory();
            HistoryChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    /// <summary>
    /// Delete a session
    /// </summary>
    public void DeleteSession(string sessionId)
    {
        var session = _sessions.FirstOrDefault(s => s.Id == sessionId);
        if (session != null)
        {
            _sessions.Remove(session);
            SaveHistory();
            HistoryChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    /// <summary>
    /// Delete all sessions
    /// </summary>
    public void ClearAllHistory()
    {
        _sessions.Clear();
        SaveHistory();
        HistoryChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>
    /// Rename a session
    /// </summary>
    public void RenameSession(string sessionId, string newTitle)
    {
        var session = _sessions.FirstOrDefault(s => s.Id == sessionId);
        if (session != null)
        {
            session.Title = newTitle;
            SaveHistory();
            HistoryChanged?.Invoke(this, EventArgs.Empty);
        }
    }
}

/// <summary>
/// Represents a saved chat session
/// </summary>
public class ChatSession
{
    public string Id { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
    public DateTime LastUpdated { get; set; }
    public List<ChatMessage> Messages { get; set; } = new();
    
    /// <summary>
    /// Get a preview of the conversation (last message)
    /// </summary>
    public string Preview
    {
        get
        {
            var lastMessage = Messages.LastOrDefault();
            if (lastMessage == null) return "No messages";
            
            var preview = lastMessage.Content.Length > 80 
                ? lastMessage.Content.Substring(0, 77) + "..." 
                : lastMessage.Content;
            return preview.Replace("\n", " ");
        }
    }
    
    /// <summary>
    /// Get message count
    /// </summary>
    public int MessageCount => Messages.Count;
    
    /// <summary>
    /// Get formatted date for display
    /// </summary>
    public string FormattedDate
    {
        get
        {
            var today = DateTime.Today;
            if (LastUpdated.Date == today)
                return $"Today, {LastUpdated:h:mm tt}";
            if (LastUpdated.Date == today.AddDays(-1))
                return $"Yesterday, {LastUpdated:h:mm tt}";
            if (LastUpdated.Date > today.AddDays(-7))
                return LastUpdated.ToString("dddd, h:mm tt");
            return LastUpdated.ToString("MMM d, yyyy");
        }
    }
}

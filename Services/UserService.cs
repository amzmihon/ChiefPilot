using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace ChiefPilot.Services;

/// <summary>
/// Service for managing multiple user profiles with password protection
/// </summary>
public class UserService
{
    private readonly string _usersFilePath;
    private UserDatabase _database;
    private UserProfile? _currentUser;
    
    public event EventHandler<UserProfile>? UserLoggedIn;
    public event EventHandler? UserLoggedOut;
    
    /// <summary>
    /// Currently logged in user (null if no user logged in)
    /// </summary>
    public UserProfile? CurrentUser => _currentUser;
    
    /// <summary>
    /// Check if any user is logged in
    /// </summary>
    public bool IsLoggedIn => _currentUser != null;
    
    /// <summary>
    /// Get the data directory for the current user
    /// </summary>
    public string CurrentUserDataPath
    {
        get
        {
            if (_currentUser == null)
                return GetDefaultDataPath();
            
            // Use custom path if set, otherwise use default user folder
            if (!string.IsNullOrEmpty(_currentUser.CustomDataPath) && Directory.Exists(_currentUser.CustomDataPath))
                return _currentUser.CustomDataPath;
            
            var userPath = Path.Combine(GetDefaultDataPath(), "Users", _currentUser.Id);
            Directory.CreateDirectory(userPath);
            return userPath;
        }
    }

    public UserService()
    {
        var appDataPath = GetDefaultDataPath();
        Directory.CreateDirectory(appDataPath);
        _usersFilePath = Path.Combine(appDataPath, "users.json");
        _database = LoadDatabase();
    }

    private static string GetDefaultDataPath()
    {
        return Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "ChiefPilot");
    }

    private UserDatabase LoadDatabase()
    {
        try
        {
            if (File.Exists(_usersFilePath))
            {
                var json = File.ReadAllText(_usersFilePath);
                return JsonSerializer.Deserialize<UserDatabase>(json) ?? new UserDatabase();
            }
        }
        catch { }
        
        return new UserDatabase();
    }

    private void SaveDatabase()
    {
        try
        {
            var json = JsonSerializer.Serialize(_database, new JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(_usersFilePath, json);
        }
        catch { }
    }

    /// <summary>
    /// Get all user profiles
    /// </summary>
    public List<UserProfile> GetAllUsers()
    {
        return _database.Users.OrderBy(u => u.DisplayName).ToList();
    }

    /// <summary>
    /// Get user by ID
    /// </summary>
    public UserProfile? GetUser(string userId)
    {
        return _database.Users.FirstOrDefault(u => u.Id == userId);
    }

    /// <summary>
    /// Create a new user profile
    /// </summary>
    public UserProfile CreateUser(string displayName, string? password = null, string? customDataPath = null)
    {
        var user = new UserProfile
        {
            Id = Guid.NewGuid().ToString(),
            DisplayName = displayName,
            CreatedAt = DateTime.Now,
            LastLoginAt = DateTime.Now,
            HasPassword = !string.IsNullOrEmpty(password),
            PasswordHash = string.IsNullOrEmpty(password) ? "" : HashPassword(password),
            CustomDataPath = customDataPath ?? ""
        };
        
        _database.Users.Add(user);
        SaveDatabase();
        
        // Create user's data directory
        var userPath = Path.Combine(GetDefaultDataPath(), "Users", user.Id);
        Directory.CreateDirectory(userPath);
        
        return user;
    }

    /// <summary>
    /// Update an existing user profile
    /// </summary>
    public void UpdateUser(UserProfile user)
    {
        var existing = _database.Users.FirstOrDefault(u => u.Id == user.Id);
        if (existing != null)
        {
            var index = _database.Users.IndexOf(existing);
            _database.Users[index] = user;
            SaveDatabase();
            
            // Update current user if it's the same
            if (_currentUser?.Id == user.Id)
            {
                _currentUser = user;
            }
        }
    }

    /// <summary>
    /// Delete a user profile and optionally their data
    /// </summary>
    public void DeleteUser(string userId, bool deleteData = false)
    {
        var user = _database.Users.FirstOrDefault(u => u.Id == userId);
        if (user != null)
        {
            _database.Users.Remove(user);
            SaveDatabase();
            
            if (deleteData)
            {
                var userPath = Path.Combine(GetDefaultDataPath(), "Users", userId);
                if (Directory.Exists(userPath))
                {
                    try { Directory.Delete(userPath, true); } catch { }
                }
            }
            
            // Log out if current user was deleted
            if (_currentUser?.Id == userId)
            {
                Logout();
            }
        }
    }

    /// <summary>
    /// Attempt to log in a user
    /// </summary>
    public bool Login(string userId, string? password = null)
    {
        var user = _database.Users.FirstOrDefault(u => u.Id == userId);
        if (user == null) return false;
        
        // Check password if required
        if (user.HasPassword)
        {
            if (string.IsNullOrEmpty(password)) return false;
            if (!VerifyPassword(password, user.PasswordHash)) return false;
        }
        
        // Update last login
        user.LastLoginAt = DateTime.Now;
        SaveDatabase();
        
        _currentUser = user;
        _database.LastUserId = userId;
        SaveDatabase();
        
        UserLoggedIn?.Invoke(this, user);
        return true;
    }

    /// <summary>
    /// Log out the current user
    /// </summary>
    public void Logout()
    {
        _currentUser = null;
        UserLoggedOut?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>
    /// Change user's password
    /// </summary>
    public bool ChangePassword(string userId, string? oldPassword, string newPassword)
    {
        var user = _database.Users.FirstOrDefault(u => u.Id == userId);
        if (user == null) return false;
        
        // Verify old password if user has one
        if (user.HasPassword)
        {
            if (string.IsNullOrEmpty(oldPassword)) return false;
            if (!VerifyPassword(oldPassword, user.PasswordHash)) return false;
        }
        
        user.PasswordHash = HashPassword(newPassword);
        user.HasPassword = true;
        SaveDatabase();
        
        return true;
    }

    /// <summary>
    /// Remove user's password
    /// </summary>
    public bool RemovePassword(string userId, string currentPassword)
    {
        var user = _database.Users.FirstOrDefault(u => u.Id == userId);
        if (user == null || !user.HasPassword) return false;
        
        if (!VerifyPassword(currentPassword, user.PasswordHash)) return false;
        
        user.PasswordHash = "";
        user.HasPassword = false;
        SaveDatabase();
        
        return true;
    }

    /// <summary>
    /// Set custom data path for a user
    /// </summary>
    public void SetCustomDataPath(string userId, string path)
    {
        var user = _database.Users.FirstOrDefault(u => u.Id == userId);
        if (user != null)
        {
            user.CustomDataPath = path;
            SaveDatabase();
        }
    }

    /// <summary>
    /// Get the last logged in user ID (for auto-login)
    /// </summary>
    public string? GetLastUserId()
    {
        return _database.LastUserId;
    }

    /// <summary>
    /// Check if this is first run (no users exist)
    /// </summary>
    public bool IsFirstRun => _database.Users.Count == 0;

    /// <summary>
    /// Hash a password using SHA256
    /// </summary>
    private static string HashPassword(string password)
    {
        using var sha256 = SHA256.Create();
        var bytes = sha256.ComputeHash(Encoding.UTF8.GetBytes(password + "ChiefPilot_Salt_2024"));
        return Convert.ToBase64String(bytes);
    }

    /// <summary>
    /// Verify a password against a hash
    /// </summary>
    private static bool VerifyPassword(string password, string hash)
    {
        return HashPassword(password) == hash;
    }
}

/// <summary>
/// Database of all user profiles
/// </summary>
public class UserDatabase
{
    public List<UserProfile> Users { get; set; } = new();
    public string? LastUserId { get; set; }
}

/// <summary>
/// Represents a user profile
/// </summary>
public class UserProfile
{
    public string Id { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
    public DateTime LastLoginAt { get; set; }
    public bool HasPassword { get; set; }
    public string PasswordHash { get; set; } = string.Empty;
    public string CustomDataPath { get; set; } = string.Empty;
    
    /// <summary>
    /// Avatar color (generated from name hash)
    /// </summary>
    public string AvatarColor
    {
        get
        {
            var colors = new[] { "#0078D4", "#107C10", "#D83B01", "#8764B8", "#00B294", "#E81123", "#FFB900" };
            var hash = Math.Abs(DisplayName.GetHashCode());
            return colors[hash % colors.Length];
        }
    }
    
    /// <summary>
    /// Avatar initials (first letter or two letters)
    /// </summary>
    public string Initials
    {
        get
        {
            if (string.IsNullOrEmpty(DisplayName)) return "?";
            var parts = DisplayName.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length >= 2)
                return $"{parts[0][0]}{parts[1][0]}".ToUpper();
            return DisplayName.Length >= 2 
                ? DisplayName.Substring(0, 2).ToUpper() 
                : DisplayName.ToUpper();
        }
    }
    
    /// <summary>
    /// Formatted last login time
    /// </summary>
    public string FormattedLastLogin
    {
        get
        {
            var today = DateTime.Today;
            if (LastLoginAt.Date == today)
                return $"Today at {LastLoginAt:h:mm tt}";
            if (LastLoginAt.Date == today.AddDays(-1))
                return $"Yesterday at {LastLoginAt:h:mm tt}";
            return LastLoginAt.ToString("MMM d, yyyy");
        }
    }
}

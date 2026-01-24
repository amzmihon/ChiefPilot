using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using ChiefPilot.Services;
using System.Collections.ObjectModel;

namespace ChiefPilot.Pages;

/// <summary>
/// History Page - Displays saved conversation history
/// </summary>
public sealed partial class HistoryPage : Page
{
    private readonly ChatHistoryService _historyService;
    
    public ObservableCollection<ChatSession> Sessions { get; } = new();

    public HistoryPage()
    {
        this.InitializeComponent();
        _historyService = App.ChatHistoryService;
        _historyService.HistoryChanged += OnHistoryChanged;
    }

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        LoadHistory();
    }

    private void OnHistoryChanged(object? sender, EventArgs e)
    {
        DispatcherQueue.TryEnqueue(() => LoadHistory());
    }

    private void LoadHistory()
    {
        Sessions.Clear();
        
        var sessions = _historyService.GetAllSessions();
        foreach (var session in sessions)
        {
            Sessions.Add(session);
        }
        
        // Update UI state
        UpdateEmptyState();
        SessionCountText.Text = $"{Sessions.Count} conversation{(Sessions.Count != 1 ? "s" : "")}";
    }

    private void UpdateEmptyState()
    {
        if (Sessions.Count == 0)
        {
            EmptyState.Visibility = Visibility.Visible;
            HistoryListView.Visibility = Visibility.Collapsed;
        }
        else
        {
            EmptyState.Visibility = Visibility.Collapsed;
            HistoryListView.Visibility = Visibility.Visible;
        }
    }

    private void NewChatButton_Click(object sender, RoutedEventArgs e)
    {
        // Navigate to chat page with new session
        if (Frame.CanGoBack)
        {
            Frame.GoBack();
        }
        else
        {
            Frame.Navigate(typeof(ChatPage));
        }
    }

    private async void ClearAllButton_Click(object sender, RoutedEventArgs e)
    {
        if (Sessions.Count == 0) return;

        var dialog = new ContentDialog
        {
            Title = "Clear All History",
            Content = $"Are you sure you want to delete all {Sessions.Count} conversation(s)? This cannot be undone.",
            PrimaryButtonText = "Delete All",
            CloseButtonText = "Cancel",
            DefaultButton = ContentDialogButton.Close,
            XamlRoot = this.XamlRoot
        };

        var result = await dialog.ShowAsync();
        if (result == ContentDialogResult.Primary)
        {
            _historyService.ClearAllHistory();
            LoadHistory();
        }
    }

    private void HistoryListView_ItemClick(object sender, ItemClickEventArgs e)
    {
        if (e.ClickedItem is ChatSession session)
        {
            // Navigate to chat page and load the session
            Frame.Navigate(typeof(ChatPage), session.Id);
        }
    }

    private async void DeleteSessionButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button button && button.Tag is string sessionId)
        {
            var session = Sessions.FirstOrDefault(s => s.Id == sessionId);
            if (session == null) return;

            var dialog = new ContentDialog
            {
                Title = "Delete Conversation",
                Content = $"Delete \"{session.Title}\"? This cannot be undone.",
                PrimaryButtonText = "Delete",
                CloseButtonText = "Cancel",
                DefaultButton = ContentDialogButton.Close,
                XamlRoot = this.XamlRoot
            };

            var result = await dialog.ShowAsync();
            if (result == ContentDialogResult.Primary)
            {
                _historyService.DeleteSession(sessionId);
                LoadHistory();
            }
        }
    }
}

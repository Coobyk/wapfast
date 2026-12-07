using System.Collections.Specialized;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Windows.ApplicationModel.DataTransfer;
using Windows.Storage;
using WapFast.WinUI.Controls;
using WapFast.WinUI.Models;
using WapFast.WinUI.State;

namespace WapFast.WinUI.Views;

public sealed partial class ConversationView : UserControl
{
    private AppState? _state;
    private Window? _window;
    private ScrollViewer? _messagesScroller;
    private bool _initialScrollPending = true;
    private bool _olderLoadCheckQueued;
    private DispatcherQueueTimer? _olderLoadTimer;
    private string? _pendingScrollMessageId;

    public event Action? BackRequested;
    public event Action? CreatePollRequested;
    public event Action? ShareLocationRequested;

    public ConversationView()
    {
        InitializeComponent();
        BackButton.Click += (_, _) => BackRequested?.Invoke();
        VoiceCallButton.Click += (_, _) =>
        {
            if (_state?.OpenChat is not null) _state.StartCall(_state.OpenChat.Id, false);
        };
        VideoCallButton.Click += (_, _) =>
        {
            if (_state?.OpenChat is not null) _state.StartCall(_state.OpenChat.Id, true);
        };
        SearchButton.Click += (_, _) =>
        {
            if (_state is not null) _state.ShowChatSearch = !_state.ShowChatSearch;
        };
        InfoButton.Click += (_, _) => ToggleInfoPanel();
        ChatIdentityButton.Click += (_, _) => ToggleInfoPanel();
        UnpinButton.Click += (_, _) => UnpinCurrent();
        PinnedBanner.Tapped += (_, e) =>
        {
            JumpToPinned();
            e.Handled = true;
        };
        ForwardSelectedButton.Click += (_, _) => ForwardSelected();
        DeleteSelectedButton.Click += (_, _) => DeleteSelected();
        CancelSelectionButton.Click += (_, _) =>
        {
            if (_state is not null) _state.SelectionMode = false;
        };
        ScrollToBottomButton.Click += (_, _) => ScrollToBottom(false);
        MessagesList.Loaded += (_, _) =>
        {
            EnsureMessagesScroller();
            if (_initialScrollPending) ScrollToBottom(true);
            else QueueOlderLoadCheck();
        };
        MessagesList.AddHandler(UIElement.PointerWheelChangedEvent, new PointerEventHandler(OnMessagesPointerWheelChanged), true);
        RootGrid.DragOver += OnDragOver;
        RootGrid.Drop += OnDrop;
        SizeChanged += (_, _) => UpdateBackVisibility();
        Composer.CreatePollRequested += () => CreatePollRequested?.Invoke();
        Composer.ShareLocationRequested += () => ShareLocationRequested?.Invoke();
    }

    public void Bind(AppState state, Window window)
    {
        if (_state is not null)
        {
            _state.PropertyChanged -= OnStatePropertyChanged;
            _state.OpenChatChanged -= OnOpenChatChanged;
            _state.AccountConnected -= OnAccountConnected;
            _state.ScrollToMessageRequested -= OnScrollToMessageRequested;
            _state.OpenMessages.CollectionChanged -= OnMessagesChanged;
            _state.OpenChatPins.CollectionChanged -= OnPinsChanged;
        }

        _state = state;
        _window = window;
        MessageBubbleControl.ConfigureAmbient(state, window);
        MessageBubbleControl.MessageJumpRequested -= OnBubbleJumpRequested;
        MessageBubbleControl.MessageJumpRequested += OnBubbleJumpRequested;
        ChatSearchPane.JumpToMessageRequested -= OnBubbleJumpRequested;
        ChatSearchPane.JumpToMessageRequested += OnBubbleJumpRequested;
        MessagesList.ItemsSource = state.OpenMessages;
        Composer.Bind(state, window);

        state.PropertyChanged -= OnStatePropertyChanged;
        state.PropertyChanged += OnStatePropertyChanged;
        state.OpenChatChanged -= OnOpenChatChanged;
        state.OpenChatChanged += OnOpenChatChanged;
        state.AccountConnected -= OnAccountConnected;
        state.AccountConnected += OnAccountConnected;
        state.ScrollToMessageRequested -= OnScrollToMessageRequested;
        state.ScrollToMessageRequested += OnScrollToMessageRequested;
        state.OpenMessages.CollectionChanged -= OnMessagesChanged;
        state.OpenMessages.CollectionChanged += OnMessagesChanged;
        state.OpenChatPins.CollectionChanged -= OnPinsChanged;
        state.OpenChatPins.CollectionChanged += OnPinsChanged;
        _initialScrollPending = true;
        Refresh();
        UpdateBackVisibility();
    }

    private void ToggleInfoPanel()
    {
        if (_state is not null) _state.ShowInfoPanel = !_state.ShowInfoPanel;
    }

    private void UpdateBackVisibility()
    {
        var width = ActualWidth;
        try
        {
            if (_window?.AppWindow.Size.Width is int windowWidth && windowWidth > 0) width = windowWidth;
        }
        catch { }
        BackButton.Visibility = width is > 0 and < 780 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void OnOpenChatChanged(ChatItemVm? chat)
    {
        _initialScrollPending = true;
        _pendingScrollMessageId = null;
        Refresh();
    }

    private void OnAccountConnected() => QueueOlderLoadCheck();

    private void EnsureMessagesScroller()
    {
        var scroller = FindDescendant<ScrollViewer>(MessagesList);
        if (scroller is null || ReferenceEquals(scroller, _messagesScroller)) return;
        if (_messagesScroller is not null)
        {
            _messagesScroller.ViewChanged -= OnMessagesViewChanged;
            _messagesScroller.SizeChanged -= OnMessagesScrollerSizeChanged;
        }
        _messagesScroller = scroller;
        _messagesScroller.ViewChanged += OnMessagesViewChanged;
        _messagesScroller.SizeChanged += OnMessagesScrollerSizeChanged;
    }

    private void OnMessagesViewChanged(object? sender, ScrollViewerViewChangedEventArgs e)
    {
        UpdateScrollButton();
        QueueOlderLoadCheck();
    }

    private void OnMessagesScrollerSizeChanged(object sender, SizeChangedEventArgs e) => QueueOlderLoadCheck();

    private void OnMessagesPointerWheelChanged(object sender, PointerRoutedEventArgs e)
    {
        EnsureMessagesScroller();
        if (_messagesScroller is null || _state?.OpenChat is null) return;
        var delta = e.GetCurrentPoint(MessagesList).Properties.MouseWheelDelta;
        if (delta > 0 && _messagesScroller.VerticalOffset <= 200)
        {
            LoadOlderWhenNearTop(explicitRequest: true);
        }
    }

    private void OnPinsChanged(object? sender, NotifyCollectionChangedEventArgs e) => RefreshPins();

    private void OnMessagesChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        QueueOlderLoadCheck();
        if (!string.IsNullOrEmpty(_pendingScrollMessageId))
        {
            var pending = _pendingScrollMessageId;
            DispatcherQueue.TryEnqueue(() => ScrollToMessage(pending));
            return;
        }

        var appended = e.Action == NotifyCollectionChangedAction.Add &&
            e.NewItems is not null &&
            _state is not null &&
            e.NewStartingIndex == _state.OpenMessages.Count - e.NewItems.Count;
        if ((_initialScrollPending && _state is { OpenMessages.Count: > 0 }) || appended)
        {
            DispatcherQueue.TryEnqueue(() => ScrollToBottom(true));
        }
    }

    private void OnScrollToMessageRequested(string messageId) => ScrollToMessage(messageId);

    private void OnBubbleJumpRequested(string messageId) => ScrollToMessage(messageId);

    private void OnStatePropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(AppState.SelectionMode) or nameof(AppState.SelectedMessageIds) or
            nameof(AppState.LoadingOlder) or nameof(AppState.HasMoreOlder) or nameof(AppState.ShowInfoPanel) or
            nameof(AppState.ShowChatSearch))
        {
            Refresh();
        }
    }

    private void Refresh()
    {
        if (_state is null) return;
        var chat = _state.OpenChat;
        ChatNameText.Text = chat?.Name ?? "";
        ChatAvatar.DisplayName = chat?.Name ?? "";
        ChatAvatar.AvatarPath = chat?.AvatarPath;
        ChatSubtitleText.Text = SubtitleFor(chat);
        ChatSubtitleText.Foreground = chat?.HasActivity == true
            ? ResolveBrush("ZapAccentBrush")
            : ResolveBrush("TextFillColorSecondaryBrush");

        var enabled = chat is not null;
        VoiceCallButton.IsEnabled = enabled && chat?.IsBroadcast != true;
        VideoCallButton.IsEnabled = enabled && chat?.IsBroadcast != true;
        SearchButton.IsEnabled = enabled;
        InfoButton.IsEnabled = enabled;
        ChatIdentityButton.IsEnabled = enabled;

        RefreshPins();
        RefreshSelection();
        LoadingOlderRing.Visibility = _state.LoadingOlder ? Visibility.Visible : Visibility.Collapsed;
        LoadingOlderRing.IsActive = _state.LoadingOlder;

        var composerDisabled = chat is not null && (chat.IsBroadcast || (chat.Data.AnnounceOnly && !chat.Data.AmAdmin));
        Composer.Visibility = composerDisabled ? Visibility.Collapsed : Visibility.Visible;
        ComposerDisabledBanner.Visibility = composerDisabled ? Visibility.Visible : Visibility.Collapsed;
        ComposerDisabledText.Text = chat?.IsBroadcast == true
            ? "Only the channel owner can post in this broadcast channel"
            : "Only admins can post in this group";
        QueueOlderLoadCheck();
    }

    private static string SubtitleFor(ChatItemVm? chat)
    {
        if (chat is null) return "";
        if (!string.IsNullOrWhiteSpace(chat.ActivityText)) return chat.ActivityText!;
        if (chat.IsBroadcast) return "Broadcast channel";
        if (chat.IsGroup && chat.Data.ParticipantCount > 0) return $"{chat.Data.ParticipantCount} participants";
        return chat.Data.Phone ?? "";
    }

    private void RefreshPins()
    {
        if (_state is null) return;
        var pin = _state.OpenChatPins.FirstOrDefault();
        PinnedBanner.Visibility = pin is not null ? Visibility.Visible : Visibility.Collapsed;
        if (pin is not null)
        {
            PinnedSenderText.Text = pin.SenderName;
            PinnedPreviewText.Text = pin.Preview;
        }
    }

    private void RefreshSelection()
    {
        if (_state is null) return;
        SelectionToolbar.Visibility = _state.SelectionMode ? Visibility.Visible : Visibility.Collapsed;
        SelectionCountText.Text = $"{_state.SelectedMessageIds.Count} selected";
    }

    private void UnpinCurrent()
    {
        if (_state?.OpenChat is null) return;
        var pin = _state.OpenChatPins.FirstOrDefault();
        if (pin is not null) _state.TogglePinMessage(_state.OpenChat.Id, pin.MessageId, false);
    }

    private void JumpToPinned()
    {
        if (_state?.OpenChat is null) return;
        var pin = _state.OpenChatPins.FirstOrDefault();
        if (pin is not null) ScrollToMessage(pin.MessageId);
    }

    private void ForwardSelected()
    {
        if (_state is null || _state.SelectedMessageIds.Count == 0) return;
        _state.RequestForward(_state.SelectedMessageIds.ToList());
    }

    private void DeleteSelected()
    {
        if (_state?.OpenChat is null) return;
        var ids = _state.SelectedMessageIds.ToList();
        foreach (var id in ids)
        {
            _state.DeleteMessage(_state.OpenChat.Id, id, false);
        }
        _state.SelectionMode = false;
    }

    private void QueueOlderLoadCheck()
    {
        if (_olderLoadCheckQueued) return;
        _olderLoadCheckQueued = true;
        if (_olderLoadTimer is null)
        {
            _olderLoadTimer = DispatcherQueue.CreateTimer();
            _olderLoadTimer.IsRepeating = false;
            _olderLoadTimer.Tick += (_, _) =>
            {
                _olderLoadCheckQueued = false;
                LoadOlderWhenNearTop();
            };
        }
        // Let the prepend-aware items panel finish its scroll-anchor pass first.
        // Otherwise a page inserted above the reader is measured at the pre-insert
        // offset and looks like another request for the top of the transcript.
        _olderLoadTimer.Stop();
        _olderLoadTimer.Interval = TimeSpan.FromMilliseconds(60);
        _olderLoadTimer.Start();
    }

    private void LoadOlderWhenNearTop(bool? explicitRequest = null)
    {
        EnsureMessagesScroller();
        if (_state?.OpenChat is null || _messagesScroller is null || _initialScrollPending) return;
        if (!_state.HasMoreOlder || _state.LoadingOlder) return;
        var fits = _messagesScroller.ScrollableHeight <= 1;
        if (fits || _messagesScroller.VerticalOffset <= 200)
        {
            _state.LoadOlderMessages(explicitRequest ?? !fits);
        }
    }

    private void ScrollToMessage(string messageId)
    {
        if (_state is null) return;
        var item = _state.OpenMessages.FirstOrDefault(m => m.Id == messageId);
        if (item is null)
        {
            if (!_state.HasMoreOlder)
            {
                _pendingScrollMessageId = null;
                return;
            }
            _pendingScrollMessageId = messageId;
            if (_state.OpenMessages.Count > 0 && !_state.LoadingOlder) _state.LoadOlderMessages();
            return;
        }
        _pendingScrollMessageId = null;
        MessagesList.ScrollIntoView(item);
        DispatcherQueue.TryEnqueue(() => MessagesList.ScrollIntoView(item));
    }

    private void ScrollToBottom(bool instant)
    {
        EnsureMessagesScroller();
        if (_messagesScroller is not null)
        {
            MessagesList.UpdateLayout();
            if (_state is { OpenMessages.Count: > 0 })
            {
                MessagesList.ScrollIntoView(_state.OpenMessages[^1]);
            }
            _messagesScroller.ChangeView(null, _messagesScroller.ScrollableHeight, null, instant);
        }
        if (_state is { OpenMessages.Count: > 0 })
        {
            _initialScrollPending = false;
        }
        UpdateScrollButton();
        QueueOlderLoadCheck();
    }

    private void UpdateScrollButton()
    {
        if (_messagesScroller is null)
        {
            ScrollToBottomButton.Visibility = Visibility.Collapsed;
            return;
        }
        var remaining = _messagesScroller.ScrollableHeight - _messagesScroller.VerticalOffset;
        ScrollToBottomButton.Visibility = remaining > 180 ? Visibility.Visible : Visibility.Collapsed;
    }

    private static void OnDragOver(object sender, DragEventArgs e)
    {
        if (e.DataView.Contains(StandardDataFormats.StorageItems))
        {
            e.AcceptedOperation = DataPackageOperation.Copy;
        }
    }

    private async void OnDrop(object sender, DragEventArgs e)
    {
        if (_state?.OpenChat is null || !e.DataView.Contains(StandardDataFormats.StorageItems)) return;
        try
        {
            var items = await e.DataView.GetStorageItemsAsync();
            var file = items.OfType<IStorageItem>().FirstOrDefault(i => i.IsOfType(StorageItemTypes.File));
            if (file is null || string.IsNullOrWhiteSpace(file.Path)) return;
            var extension = Path.GetExtension(file.Path).ToLowerInvariant();
            _state.StagedAttachment = new StagedAttachment
            {
                FilePath = file.Path,
                FileName = file.Name,
                Mime = MimeFor(extension),
                IsImage = extension is ".jpg" or ".jpeg" or ".png" or ".webp" or ".gif" or ".bmp",
                ViewOnce = false,
            };
        }
        catch { }
    }

    private static string MimeFor(string extension) => extension switch
    {
        ".jpg" or ".jpeg" => "image/jpeg",
        ".png" => "image/png",
        ".webp" => "image/webp",
        ".gif" => "image/gif",
        ".bmp" => "image/bmp",
        ".mp4" => "video/mp4",
        ".mov" => "video/quicktime",
        ".mkv" => "video/x-matroska",
        ".webm" => "video/webm",
        ".pdf" => "application/pdf",
        ".txt" => "text/plain",
        _ => "application/octet-stream",
    };

    private static T? FindDescendant<T>(DependencyObject root) where T : DependencyObject
    {
        var count = VisualTreeHelper.GetChildrenCount(root);
        for (var i = 0; i < count; i++)
        {
            var child = VisualTreeHelper.GetChild(root, i);
            if (child is T match) return match;
            var nested = FindDescendant<T>(child);
            if (nested is not null) return nested;
        }
        return null;
    }

    private static Brush ResolveBrush(string key)
    {
        try
        {
            if (Application.Current?.Resources is ResourceDictionary resources &&
                resources.TryGetValue(key, out var resource) && resource is Brush brush) return brush;
        }
        catch { }
        return new SolidColorBrush(key == "ZapAccentBrush"
            ? Windows.UI.Color.FromArgb(255, 0, 168, 132)
            : Windows.UI.Color.FromArgb(255, 134, 150, 160));
    }
}

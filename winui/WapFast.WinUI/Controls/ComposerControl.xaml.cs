using System.Collections.Specialized;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Animation;
using Microsoft.UI.Xaml.Media.Imaging;
using Windows.ApplicationModel.DataTransfer;
using Windows.Graphics.Imaging;
using Windows.Storage.Streams;
using Windows.System;
using WapFast.WinUI.Models;
using WapFast.WinUI.Services;
using WapFast.WinUI.State;
using DispatcherQueueTimer = Microsoft.UI.Dispatching.DispatcherQueueTimer;

namespace WapFast.WinUI.Controls;

public sealed partial class ComposerControl : UserControl
{
    private AppState? _state;
    private Window? _window;
    private bool _updatingText;
    private string? _loadedEditId;
    private DispatcherQueueTimer? _typingTimer;
    private string? _typingChatId;

    public event Action? CreatePollRequested;
    public event Action? ShareLocationRequested;

    public ComposerControl()
    {
        InitializeComponent();
        CloseBannerButton.Click += (_, _) => CloseBanner();
        RemoveAttachmentButton.Click += (_, _) =>
        {
            if (_state is not null) _state.StagedAttachment = null;
        };
        ViewOnceCheck.Click += (_, _) =>
        {
            if (_state?.StagedAttachment is not null) _state.StagedAttachment.ViewOnce = ViewOnceCheck.IsChecked == true;
        };
        AttachButton.Click += (_, _) => ShowAttachMenu();
        EmojiButton.Click += (_, _) => ShowEmojiGifStickerFlyout();
        SendButton.Click += (_, _) => SendCurrent();
        MicButton.Click += (_, _) => _state?.StartVoiceRecording();
        CancelRecordingButton.Click += (_, _) => _state?.StopVoiceRecording(false);
        SendRecordingButton.Click += (_, _) => _state?.StopVoiceRecording(true);
        MessageBox.TextChanged += OnMessageTextChanged;
        MessageBox.PreviewKeyDown += OnPreviewKeyDown;
    }

    public void Bind(AppState state, Window window)
    {
        if (_state is not null)
        {
            _state.PropertyChanged -= OnStatePropertyChanged;
            _state.OpenChatChanged -= OnOpenChatChanged;
        }
        _state = state;
        _window = window;
        _state.PropertyChanged -= OnStatePropertyChanged;
        _state.PropertyChanged += OnStatePropertyChanged;
        _state.OpenChatChanged -= OnOpenChatChanged;
        _state.OpenChatChanged += OnOpenChatChanged;
        LoadDraftForOpenChat();
        Refresh();
    }

    private void OnOpenChatChanged(ChatItemVm? chat)
    {
        _loadedEditId = null;
        LoadDraftForOpenChat();
        Refresh();
    }

    private void OnStatePropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(AppState.ReplyingTo) or nameof(AppState.StagedAttachment) or
            nameof(AppState.ComposerLinkPreview) or nameof(AppState.VoiceRecording) or nameof(AppState.EditingMessage))
        {
            if (e.PropertyName == nameof(AppState.EditingMessage)) LoadEditingText();
            Refresh();
        }
    }

    private void LoadDraftForOpenChat()
    {
        if (_state?.OpenChat is null) return;
        _updatingText = true;
        MessageBox.Text = _state.OpenChat.Draft ?? "";
        MessageBox.SelectionStart = MessageBox.Text.Length;
        _updatingText = false;
        // WhatsApp behavior: opening a chat moves the caret into the composer, which also
        // keeps the keyboard-focus rectangle off the navigation pane toggle at startup.
        if (IsLoaded) MessageBox.Focus(FocusState.Programmatic);
    }

    private void LoadEditingText()
    {
        if (_state?.EditingMessage is null) return;
        if (_loadedEditId == _state.EditingMessage.Id) return;
        _loadedEditId = _state.EditingMessage.Id;
        _updatingText = true;
        MessageBox.Text = _state.EditingMessage.Data.Text;
        MessageBox.SelectionStart = MessageBox.Text.Length;
        _updatingText = false;
        MessageBox.Focus(FocusState.Programmatic);
    }

    private void OnMessageTextChanged(object sender, TextChangedEventArgs e)
    {
        if (_updatingText || _state?.OpenChat is null) return;
        var chat = _state.OpenChat;
        _state.SetDraft(chat.Id, MessageBox.Text);
        if (!string.IsNullOrWhiteSpace(MessageBox.Text))
        {
            _state.SetComposing(chat.Id, true);
            RestartTypingTimer(chat.Id);
        }
        else
        {
            _state.SetComposing(chat.Id, false);
        }
        Refresh();
    }

    private void RestartTypingTimer(string chatId)
    {
        if (_state is null) return;
        _typingChatId = chatId;
        if (_typingTimer is null)
        {
            _typingTimer = DispatcherQueue.CreateTimer();
            _typingTimer.Tick += OnTypingTimerTick;
        }
        _typingTimer.Stop();
        _typingTimer.Interval = TimeSpan.FromMilliseconds(1600);
        _typingTimer.IsRepeating = false;
        _typingTimer.Start();
    }

    private void OnTypingTimerTick(DispatcherQueueTimer sender, object args)
    {
        if (_state is not null && !string.IsNullOrEmpty(_typingChatId))
        {
            _state.SetComposing(_typingChatId, false);
        }
    }

    private void OnPreviewKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (_state is null) return;
        if (e.Key == VirtualKey.Enter && !IsKeyDown(VirtualKey.Shift))
        {
            SendCurrent();
            e.Handled = true;
            return;
        }

        if (e.Key == VirtualKey.V && IsKeyDown(VirtualKey.Control))
        {
            try
            {
                if (Clipboard.GetContent().Contains(StandardDataFormats.Bitmap))
                {
                    e.Handled = true;
                    _ = TryStageClipboardImageAsync();
                }
            }
            catch { }
        }
    }

    private static bool IsKeyDown(VirtualKey key)
    {
        try
        {
            return InputKeyboardSource.GetKeyStateForCurrentThread(key).HasFlag(VirtualKeyStates.Down);
        }
        catch
        {
            return false;
        }
    }

    private async Task TryStageClipboardImageAsync()
    {
        if (_state is null) return;
        try
        {
            var content = Clipboard.GetContent();
            if (!content.Contains(StandardDataFormats.Bitmap)) return;
            var reference = await content.GetBitmapAsync();
            using var input = await reference.OpenReadAsync();
            var decoder = await BitmapDecoder.CreateAsync(input);
            using var bitmap = await decoder.GetSoftwareBitmapAsync(BitmapPixelFormat.Bgra8, BitmapAlphaMode.Premultiplied);
            using var encoded = new InMemoryRandomAccessStream();
            var encoder = await BitmapEncoder.CreateAsync(BitmapEncoder.PngEncoderId, encoded);
            encoder.SetSoftwareBitmap(bitmap);
            await encoder.FlushAsync();
            var bytes = new byte[encoded.Size];
            using var reader = new DataReader(encoded.GetInputStreamAt(0));
            await reader.LoadAsync((uint)encoded.Size);
            reader.ReadBytes(bytes);
            var path = Path.Combine(Path.GetTempPath(), $"wapfast-paste-{DateTimeOffset.Now.ToUnixTimeMilliseconds()}.png");
            await File.WriteAllBytesAsync(path, bytes);
            StageFile(path);
        }
        catch { }
    }

    private void Refresh()
    {
        if (_state is null) return;

        var replying = _state.ReplyingTo;
        var editing = _state.EditingMessage;
        ReplyBanner.Visibility = replying is not null || editing is not null ? Visibility.Visible : Visibility.Collapsed;
        if (editing is not null)
        {
            ReplyTitle.Text = "Edit message";
            ReplyText.Text = PreviewFor(editing);
        }
        else if (replying is not null)
        {
            ReplyTitle.Text = replying.FromMe ? "Replying to yourself" : $"Replying to {replying.Data.SenderName}";
            ReplyText.Text = PreviewFor(replying);
        }

        var attachment = _state.StagedAttachment;
        AttachmentBar.Visibility = attachment is not null ? Visibility.Visible : Visibility.Collapsed;
        if (attachment is not null)
        {
            AttachmentName.Text = attachment.FileName;
            AttachmentSubtext.Text = attachment.IsImage ? "Image attachment" : attachment.Mime;
            AttachmentThumb.Source = attachment.IsImage ? MediaHelper.LoadBitmap(attachment.FilePath, 160) : null;
            AttachmentThumb.Visibility = AttachmentThumb.Source is null ? Visibility.Collapsed : Visibility.Visible;
            AttachmentIcon.Visibility = AttachmentThumb.Source is null ? Visibility.Visible : Visibility.Collapsed;
            ViewOnceCheck.IsEnabled = attachment.IsImage;
            ViewOnceCheck.Visibility = attachment.IsImage ? Visibility.Visible : Visibility.Collapsed;
            ViewOnceCheck.IsChecked = attachment.ViewOnce;
        }

        var preview = _state.ComposerLinkPreview;
        LinkPreviewBar.Visibility = preview is not null ? Visibility.Visible : Visibility.Collapsed;
        if (preview is not null)
        {
            LinkPreviewTitle.Text = preview.Title ?? preview.Url;
            LinkPreviewDomain.Text = preview.Domain ?? preview.Url;
            LinkPreviewImage.Source = MediaHelper.LoadBitmap(preview.ThumbnailPath, 120) ?? MediaHelper.LoadBitmapBase64(preview.ThumbnailBase64);
            LinkPreviewImage.Visibility = LinkPreviewImage.Source is null ? Visibility.Collapsed : Visibility.Visible;
        }

        var recording = _state.VoiceRecording;
        var recordingActive = recording.Active && recording.ChatId == _state.OpenChat?.Id;
        RecordingRow.Visibility = recordingActive ? Visibility.Visible : Visibility.Collapsed;
        ComposerRow.Visibility = recordingActive ? Visibility.Collapsed : Visibility.Visible;
        if (recordingActive)
        {
            RecordingElapsed.Text = FormatSeconds(recording.ElapsedSecs);
            RecordingLevel.Value = Math.Clamp(recording.Level, 0f, 1f);
            if (Resources.TryGetValue("RecordingPulse", out var value) && value is Storyboard storyboard)
            {
                storyboard.Begin();
            }
        }
        else if (Resources.TryGetValue("RecordingPulse", out var value) && value is Storyboard pulse)
        {
            pulse.Stop();
        }

        var canSend = attachment is not null || !string.IsNullOrWhiteSpace(MessageBox.Text);
        SendButton.Visibility = canSend ? Visibility.Visible : Visibility.Collapsed;
        MicButton.Visibility = canSend ? Visibility.Collapsed : Visibility.Visible;
    }

    private void CloseBanner()
    {
        if (_state is null) return;
        _state.ReplyingTo = null;
        _state.EditingMessage = null;
        _loadedEditId = null;
    }

    private void SendCurrent()
    {
        if (_state?.OpenChat is null) return;
        var text = MessageBox.Text.TrimEnd();
        var attachment = _state.StagedAttachment;
        if (attachment is not null)
        {
            _state.SendAttachment(attachment.FilePath, text, attachment.ViewOnce);
        }
        else if (!string.IsNullOrWhiteSpace(text))
        {
            _state.SendText(text);
        }
        else
        {
            return;
        }

        _updatingText = true;
        MessageBox.Text = "";
        _updatingText = false;
        _state.SetDraft(_state.OpenChat.Id, "");
        _state.SetComposing(_state.OpenChat.Id, false);
        _state.StagedAttachment = null;
        _loadedEditId = null;
        Refresh();
    }

    private void ShowAttachMenu()
    {
        if (_state is null || _window is null) return;
        var flyout = new MenuFlyout();

        var photoVideo = new MenuFlyoutItem { Text = "Photo or video" };
        photoVideo.Click += async (_, _) =>
        {
            var path = await MediaHelper.PickSingleFileAsync(_window, ".jpg", ".jpeg", ".png", ".webp", ".gif", ".mp4", ".mov", ".mkv", ".webm");
            if (!string.IsNullOrWhiteSpace(path)) StageFile(path);
        };
        flyout.Items.Add(photoVideo);

        var document = new MenuFlyoutItem { Text = "Document" };
        document.Click += async (_, _) =>
        {
            var path = await MediaHelper.PickSingleFileAsync(_window, "*");
            if (!string.IsNullOrWhiteSpace(path)) StageFile(path);
        };
        flyout.Items.Add(document);

        var poll = new MenuFlyoutItem { Text = "Poll" };
        poll.Click += (_, _) => CreatePollRequested?.Invoke();
        flyout.Items.Add(poll);

        var location = new MenuFlyoutItem { Text = "Location" };
        location.Click += (_, _) => ShareLocationRequested?.Invoke();
        flyout.Items.Add(location);

        flyout.ShowAt(AttachButton);
    }

    private void StageFile(string path)
    {
        if (_state is null) return;
        var extension = Path.GetExtension(path).ToLowerInvariant();
        var isImage = extension is ".jpg" or ".jpeg" or ".png" or ".webp" or ".gif" or ".bmp";
        _state.StagedAttachment = new StagedAttachment
        {
            FilePath = path,
            FileName = Path.GetFileName(path),
            Mime = MimeFor(extension),
            IsImage = isImage,
            ViewOnce = false,
        };
    }

    private void ShowEmojiGifStickerFlyout()
    {
        if (_state is null) return;

        var flyout = new Flyout();
        var root = new Grid { Width = 392, Height = 430 };
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

        var tabs = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 5, Margin = new Thickness(0, 0, 0, 7) };
        var emojiTab = new Button { Content = "Emoji", Padding = new Thickness(13, 5, 13, 5) };
        var gifTab = new Button { Content = "GIF", Padding = new Thickness(13, 5, 13, 5) };
        var stickerTab = new Button { Content = "Stickers", Padding = new Thickness(13, 5, 13, 5) };
        tabs.Children.Add(emojiTab);
        tabs.Children.Add(gifTab);
        tabs.Children.Add(stickerTab);
        root.Children.Add(tabs);

        var pages = new Grid();
        Grid.SetRow(pages, 1);
        root.Children.Add(pages);

        var emojiPage = BuildEmojiPage(flyout);
        var gifPage = BuildGifPage(flyout);
        var stickerPage = BuildStickerPage(flyout);
        pages.Children.Add(emojiPage);
        pages.Children.Add(gifPage);
        pages.Children.Add(stickerPage);
        gifPage.Visibility = Visibility.Collapsed;
        stickerPage.Visibility = Visibility.Collapsed;

        emojiTab.Click += (_, _) => SelectPickerTab(emojiPage, gifPage, stickerPage);
        gifTab.Click += (_, _) => SelectPickerTab(gifPage, emojiPage, stickerPage);
        stickerTab.Click += (_, _) =>
        {
            _state.LoadStickers();
            SelectPickerTab(stickerPage, emojiPage, gifPage);
        };

        flyout.Content = root;
        flyout.ShowAt(EmojiButton);
    }

    private static void SelectPickerTab(params UIElement[] pages)
    {
        if (pages.Length == 0) return;
        for (var i = 0; i < pages.Length; i++) pages[i].Visibility = i == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private UIElement BuildEmojiPage(Flyout flyout)
    {
        var panel = new Grid();
        panel.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        panel.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        var search = new TextBox { PlaceholderText = "Search emoji", Margin = new Thickness(0, 0, 0, 7) };
        panel.Children.Add(search);
        var scroll = new ScrollViewer { VerticalScrollMode = ScrollMode.Auto, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        var grid = new Grid();
        scroll.Content = grid;
        Grid.SetRow(scroll, 1);
        panel.Children.Add(scroll);

        var emojis = CuratedEmojis();
        void Rebuild()
        {
            var q = search.Text.Trim().ToLowerInvariant();
            var filtered = emojis.Where(e => string.IsNullOrEmpty(q) || e.Keywords.Contains(q, StringComparison.OrdinalIgnoreCase)).ToList();
            FillTileGrid(grid, filtered.Count, 8, index =>
            {
                var item = filtered[index];
                var button = new Button
                {
                    Content = item.Emoji,
                    FontSize = 20,
                    Padding = new Thickness(0),
                    MinHeight = 40,
                    Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent),
                    BorderThickness = new Thickness(0),
                };
                button.Click += (_, _) =>
                {
                    InsertAtCursor(item.Emoji);
                    flyout.Hide();
                };
                return button;
            });
        }
        search.TextChanged += (_, _) => Rebuild();
        Rebuild();
        return panel;
    }

    private UIElement BuildGifPage(Flyout flyout)
    {
        if (_state is null) return new Grid();
        var state = _state;
        var panel = new Grid();
        panel.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        panel.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        var search = new TextBox { PlaceholderText = "Search GIFs", Margin = new Thickness(0, 0, 0, 7) };
        panel.Children.Add(search);
        var scroll = new ScrollViewer { VerticalScrollMode = ScrollMode.Auto, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        var grid = new Grid();
        scroll.Content = grid;
        Grid.SetRow(scroll, 1);
        panel.Children.Add(scroll);

        void Rebuild()
        {
            FillTileGrid(grid, state.GifResults.Count, 3, index =>
            {
                var gif = state.GifResults[index];
                var image = new Image { Stretch = Stretch.UniformToFill, Height = 100, Margin = new Thickness(2) };
                try { image.Source = new BitmapImage(new Uri(gif.PreviewUrl)); } catch { }
                var button = new Button { Padding = new Thickness(0), Content = image, BorderThickness = new Thickness(0) };
                ToolTipService.SetToolTip(button, gif.Title);
                button.Click += (_, _) =>
                {
                    state.SendGif(gif);
                    flyout.Hide();
                };
                return button;
            });
        }

        NotifyCollectionChangedEventHandler handler = (_, _) => DispatcherQueue.TryEnqueue(Rebuild);
        state.GifResults.CollectionChanged += handler;
        flyout.Closed += (_, _) => state.GifResults.CollectionChanged -= handler;
        search.TextChanged += (_, _) => state.SearchGifs(search.Text.Trim());
        Rebuild();
        return panel;
    }

    private UIElement BuildStickerPage(Flyout flyout)
    {
        if (_state is null) return new Grid();
        var state = _state;
        var scroll = new ScrollViewer { VerticalScrollMode = ScrollMode.Auto, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        var root = new StackPanel { Spacing = 9 };
        scroll.Content = root;

        void Rebuild()
        {
            root.Children.Clear();
            if (state.RecentStickers.Count > 0)
            {
                root.Children.Add(new TextBlock { Text = "Recent", FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, FontSize = 12 });
                var recentGrid = new Grid();
                FillTileGrid(recentGrid, state.RecentStickers.Count, 5, index => StickerButton(state.RecentStickers[index], state, flyout));
                root.Children.Add(recentGrid);
            }
            foreach (var pack in state.StickerPacks)
            {
                root.Children.Add(new TextBlock
                {
                    Text = string.IsNullOrWhiteSpace(pack.Author) ? pack.Name : $"{pack.Name} · {pack.Author}",
                    FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
                    FontSize = 12,
                });
                var packGrid = new Grid();
                FillTileGrid(packGrid, pack.Paths.Count, 5, index => StickerButton(pack.Paths[index], state, flyout));
                root.Children.Add(packGrid);
            }
            if (state.RecentStickers.Count == 0 && state.StickerPacks.Count == 0)
            {
                root.Children.Add(new TextBlock { Text = "No stickers yet", Foreground = (Brush)Application.Current.Resources["TextFillColorSecondaryBrush"] });
            }
        }

        NotifyCollectionChangedEventHandler recentHandler = (_, _) => DispatcherQueue.TryEnqueue(Rebuild);
        NotifyCollectionChangedEventHandler packHandler = (_, _) => DispatcherQueue.TryEnqueue(Rebuild);
        state.RecentStickers.CollectionChanged += recentHandler;
        state.StickerPacks.CollectionChanged += packHandler;
        flyout.Closed += (_, _) =>
        {
            state.RecentStickers.CollectionChanged -= recentHandler;
            state.StickerPacks.CollectionChanged -= packHandler;
        };
        Rebuild();
        return scroll;
    }

    private static Button StickerButton(string path, AppState state, Flyout flyout)
    {
        var image = new Image
        {
            Source = MediaHelper.LoadBitmap(path, 150),
            Width = 60,
            Height = 60,
            Stretch = Stretch.Uniform,
        };
        var button = new Button
        {
            Content = image,
            Padding = new Thickness(2),
            Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent),
            BorderThickness = new Thickness(0),
        };
        button.Click += (_, _) =>
        {
            state.SendSticker(path);
            flyout.Hide();
        };
        return button;
    }

    private static void FillTileGrid(Grid grid, int count, int columns, Func<int, UIElement> create)
    {
        grid.Children.Clear();
        grid.RowDefinitions.Clear();
        grid.ColumnDefinitions.Clear();
        for (var c = 0; c < columns; c++)
        {
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        }
        var rows = (int)Math.Ceiling(count / (double)columns);
        for (var r = 0; r < rows; r++)
        {
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        }
        for (var i = 0; i < count; i++)
        {
            var element = create(i);
            Grid.SetRow((FrameworkElement)element, i / columns);
            Grid.SetColumn((FrameworkElement)element, i % columns);
            grid.Children.Add(element);
        }
    }

    private void InsertAtCursor(string text)
    {
        var position = MessageBox.SelectionStart;
        MessageBox.Text = MessageBox.Text.Insert(position, text);
        MessageBox.SelectionStart = position + text.Length;
        MessageBox.Focus(FocusState.Programmatic);
    }

    private static string PreviewFor(MessageItemVm msg)
    {
        if (!string.IsNullOrWhiteSpace(msg.Data.Text)) return msg.Data.Text;
        if (!string.IsNullOrWhiteSpace(msg.Data.Caption)) return msg.Data.Caption;
        return msg.Kind switch
        {
            "image" => "Photo",
            "video" => "Video",
            "video_note" => "Video note",
            "voice" => "Voice message",
            "audio" => "Audio",
            "sticker" => "Sticker",
            "document" => msg.Data.FileName ?? "Document",
            "location" => "Location",
            "contact" => "Contact",
            "poll" => "Poll",
            "call" => "Call",
            _ => msg.Kind,
        };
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

    private static string FormatSeconds(double seconds)
    {
        var ts = TimeSpan.FromSeconds(Math.Max(0, seconds));
        return ts.TotalHours >= 1 ? ts.ToString(@"h\:mm\:ss") : ts.ToString(@"m\:ss");
    }

    private static List<(string Emoji, string Keywords)> CuratedEmojis() => new()
    {
        ("😀", "grinning happy smile"), ("😃", "smiley happy"), ("😄", "smile happy"), ("😁", "beaming grin"),
        ("😆", "laughing"), ("😅", "sweat smile"), ("😂", "joy tears laugh"), ("🤣", "rolling laughing"),
        ("🙂", "slight smile"), ("😉", "wink"), ("😊", "blush happy"), ("😍", "heart eyes love"),
        ("😘", "kiss love"), ("😜", "winking tongue"), ("🤪", "zany crazy"), ("🤔", "thinking"),
        ("😐", "neutral"), ("😴", "sleeping tired"), ("😷", "mask sick"), ("🤒", "sick fever"),
        ("🥳", "party celebrate"), ("😎", "cool sunglasses"), ("🥺", "pleading"), ("😢", "cry sad"),
        ("😭", "sob cry"), ("😡", "angry mad"), ("🤯", "mind blown"), ("😱", "scream shock"),
        ("🙄", "eye roll"), ("🤗", "hug"), ("🤝", "handshake"), ("👍", "thumbs up yes"),
        ("👎", "thumbs down no"), ("👏", "clap applause"), ("🙏", "pray thanks please"), ("💪", "muscle strong"),
        ("👋", "wave hello"), ("✌️", "victory peace"), ("🤞", "fingers crossed"), ("👌", "ok perfect"),
        ("❤️", "red heart love"), ("🧡", "orange heart"), ("💛", "yellow heart"), ("💚", "green heart"),
        ("💙", "blue heart"), ("💜", "purple heart"), ("🖤", "black heart"), ("🤍", "white heart"),
        ("💯", "hundred perfect"), ("🔥", "fire hot"), ("✨", "sparkles"), ("🎉", "party confetti"),
        ("🎂", "birthday cake"), ("☕", "coffee"), ("🍕", "pizza"), ("🍔", "burger food"),
        ("⚽", "soccer football"), ("🏀", "basketball"), ("🚗", "car"), ("✈️", "airplane travel"),
        ("🏠", "home house"), ("📌", "pin"), ("📎", "paperclip attachment"), ("📷", "camera photo"),
    };
}

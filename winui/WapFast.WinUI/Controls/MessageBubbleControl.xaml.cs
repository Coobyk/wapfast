using Microsoft.UI;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Windows.UI;
using WapFast.WinUI.Models;
using WapFast.WinUI.Services;
using WapFast.WinUI.State;

namespace WapFast.WinUI.Controls;

public sealed partial class MessageBubbleControl : UserControl
{
    public static readonly DependencyProperty MessageProperty =
        DependencyProperty.Register(nameof(Message), typeof(MessageItemVm), typeof(MessageBubbleControl),
            new PropertyMetadata(null, OnMessageDependencyChanged));

    private static AppState? _ambientState;
    private static Window? _ambientWindow;

    public static event Action<string>? MessageJumpRequested;

    private MessageItemVm? _msg;
    private AppState? _state;
    private Window? _window;
    private bool _updatingSelection;
    private string? _autoDownloadMessageId;
    private ProgressBar? _mediaProgressBar;

    public MessageBubbleControl()
    {
        InitializeComponent();
        SelectionCheck.Click += (_, _) =>
        {
            if (_updatingSelection || _msg is null || _state is null) return;
            _state.ToggleMessageSelected(_msg);
        };
        QuoteButton.Click += (_, _) => JumpToQuote();
        BubbleBorder.RightTapped += (_, e) =>
        {
            if (_msg is not null && _state is not null && _msg.Kind != "system")
            {
                ShowContextFlyout();
                e.Handled = true;
            }
        };
        Loaded += (_, _) =>
        {
            if (_msg is not null)
            {
                _msg.PropertyChanged -= OnMessagePropertyChanged;
                _msg.PropertyChanged += OnMessagePropertyChanged;
            }
            if (_state is not null)
            {
                _state.PropertyChanged -= OnStatePropertyChanged;
                _state.PropertyChanged += OnStatePropertyChanged;
                _state.AccountConnected -= OnAccountConnected;
                _state.AccountConnected += OnAccountConnected;
            }
            if (_msg is not null && _state is not null)
            {
                Render();
            }
        };
        Unloaded += (_, _) =>
        {
            if (_msg is not null) _msg.PropertyChanged -= OnMessagePropertyChanged;
            if (_state is not null)
            {
                _state.PropertyChanged -= OnStatePropertyChanged;
                _state.AccountConnected -= OnAccountConnected;
            }
        };
    }

    public MessageItemVm? Message
    {
        get => (MessageItemVm?)GetValue(MessageProperty);
        set => SetValue(MessageProperty, value);
    }

    public static void ConfigureAmbient(AppState state, Window window)
    {
        _ambientState = state;
        _ambientWindow = window;
    }

    private static void OnMessageDependencyChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is MessageBubbleControl control && e.NewValue is MessageItemVm msg &&
            _ambientState is not null && _ambientWindow is not null)
        {
            control.SetMessage(msg, _ambientState, _ambientWindow);
        }
    }

    public void SetMessage(MessageItemVm msg, AppState state, Window window)
    {
        if (!ReferenceEquals(_msg, msg) && _msg is not null)
        {
            _msg.PropertyChanged -= OnMessagePropertyChanged;
        }
        if (!ReferenceEquals(_state, state) && _state is not null)
        {
            _state.PropertyChanged -= OnStatePropertyChanged;
            _state.AccountConnected -= OnAccountConnected;
        }

        if (!ReferenceEquals(_msg, msg)) _autoDownloadMessageId = null;
        _msg = msg;
        _state = state;
        _window = window;
        _msg.PropertyChanged -= OnMessagePropertyChanged;
        _msg.PropertyChanged += OnMessagePropertyChanged;
        _state.PropertyChanged -= OnStatePropertyChanged;
        _state.PropertyChanged += OnStatePropertyChanged;
        _state.AccountConnected -= OnAccountConnected;
        _state.AccountConnected += OnAccountConnected;
        Render();
    }

    private void OnAccountConnected()
    {
        _autoDownloadMessageId = null;
        if (_msg is not null) MaybeAutoDownload(_msg.Data);
    }

    private void OnMessagePropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(MessageItemVm.DownloadPercent) && _mediaProgressBar is not null && _msg is not null)
        {
            _mediaProgressBar.Value = _msg.Data.DownloadPercent ?? 0;
            return;
        }
        Render();
    }

    private void OnStatePropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(AppState.SelectionMode) ||
            (e.PropertyName == nameof(AppState.AudioPlayback) && _msg?.Kind is "voice" or "audio"))
        {
            Render();
        }
    }

    private void Render()
    {
        if (_msg is null || _state is null) return;
        var msg = _msg;
        var data = msg.Data;
        var isSystem = data.Kind == "system";

        ContentHost.Children.Clear();
        ReactionsHost.Children.Clear();
        _mediaProgressBar = null;

        DateHeaderPill.Visibility = msg.ShowDateHeader ? Visibility.Visible : Visibility.Collapsed;
        DateHeaderText.Text = msg.DateHeaderText;

        BubbleColumn.HorizontalAlignment = isSystem
            ? HorizontalAlignment.Center
            : msg.FromMe ? HorizontalAlignment.Right : HorizontalAlignment.Left;
        ReactionsHost.HorizontalAlignment = BubbleColumn.HorizontalAlignment;

        SystemPill.Visibility = isSystem ? Visibility.Visible : Visibility.Collapsed;
        BubbleBorder.Visibility = isSystem ? Visibility.Collapsed : Visibility.Visible;
        SystemText.Text = isSystem ? data.Text : "";

        _updatingSelection = true;
        SelectionCheck.IsChecked = msg.IsSelected;
        SelectionCheck.Visibility = _state.SelectionMode && !isSystem ? Visibility.Visible : Visibility.Collapsed;
        _updatingSelection = false;

        if (isSystem)
        {
            return;
        }

        var transparent = new SolidColorBrush(Colors.Transparent);
        var isSticker = data.Kind == "sticker";
        BubbleBorder.Background = isSticker
            ? transparent
            : ThemeBrush(msg.FromMe ? "ZapOutgoingBubbleBrush" : "ZapIncomingBubbleBrush",
                msg.FromMe ? Color.FromArgb(255, 0, 92, 75) : Color.FromArgb(255, 32, 44, 51));
        BubbleSurface.Margin = isSticker ? new Thickness(0) : new Thickness(9, 6, 9, 6);

        // Fluent/WhatsApp asymmetric bubble: rounded card with a tight "tail" corner on the sender side.
        if (isSticker)
        {
            BubbleBorder.BorderThickness = new Thickness(0);
            BubbleBorder.CornerRadius = new CornerRadius(0);
        }
        else
        {
            BubbleBorder.CornerRadius = msg.FromMe
                ? new CornerRadius(10, 10, 2, 10)
                : new CornerRadius(10, 10, 10, 2);
            BubbleBorder.BorderThickness = new Thickness(1);
            BubbleBorder.BorderBrush = msg.FromMe
                ? ThemeBrush("ZapOutgoingBorderBrush", Color.FromArgb(51, 37, 211, 102))
                : ThemeBrush("CardStrokeColorDefaultBrush", Color.FromArgb(24, 255, 255, 255));
        }

        SenderNameText.Visibility = msg.ShowSenderName ? Visibility.Visible : Visibility.Collapsed;
        SenderNameText.Text = data.SenderName;
        SenderNameText.Foreground = SenderColor(data.SenderName);

        var forwarded = data.FrequentlyForwarded ? "Forwarded many times" : data.Forwarded ? "Forwarded" : "";
        ForwardedText.Visibility = string.IsNullOrEmpty(forwarded) ? Visibility.Collapsed : Visibility.Visible;
        ForwardedText.Text = forwarded;

        if (data.Quoted is not null)
        {
            QuoteButton.Visibility = Visibility.Visible;
            QuoteSenderText.Text = data.Quoted.FromMe ? "You" : data.Quoted.SenderName;
            QuotePreviewText.Text = data.Quoted.Preview;
            QuoteThumbnail.Source = MediaHelper.LoadBitmap(data.Quoted.ThumbnailPath, 96);
            QuoteThumbnail.Visibility = QuoteThumbnail.Source is null ? Visibility.Collapsed : Visibility.Visible;
        }
        else
        {
            QuoteButton.Visibility = Visibility.Collapsed;
        }

        BuildContent(msg, data);

        EditedText.Visibility = data.Edited ? Visibility.Visible : Visibility.Collapsed;
        StarIcon.Visibility = data.Starred ? Visibility.Visible : Visibility.Collapsed;
        TimeText.Text = msg.TimeText;
        RenderDelivery(data);
        BuildReactions(msg, data);
        MaybeAutoDownload(data);
    }

    private void MaybeAutoDownload(MessageDto data)
    {
        if (_state is null || _state.ActiveAccount?.LinkStatus != "connected") return;
        if (!_state.Settings.AutoDownload && data.Kind != "sticker") return;
        if (data.Kind is not ("image" or "video" or "video_note" or "audio" or "voice" or "document" or "sticker")) return;
        if (data.ViewOnce || data.Downloading || data.MediaError is not null || HasFile(data.MediaPath)) return;
        const ulong automaticDownloadLimit = 64UL * 1024 * 1024;
        if (data.FileSize > automaticDownloadLimit) return;
        if (_autoDownloadMessageId == data.Id) return;
        _autoDownloadMessageId = data.Id;
        var chatId = data.Chat;
        var messageId = data.Id;
        var state = _state;
        DispatcherQueue.TryEnqueue(() => state.DownloadMedia(chatId, messageId, manual: false));
    }

    private void RenderDelivery(MessageDto data)
    {
        DeliveryText.Visibility = Visibility.Collapsed;
        DeliveryTicks.Visibility = Visibility.Collapsed;
        DeliverySecondTick.Visibility = Visibility.Collapsed;

        if (!data.FromMe || string.IsNullOrEmpty(data.Delivery) || data.Delivery == "none")
        {
            DeliveryText.Text = "";
            return;
        }

        var brush = data.Delivery switch
        {
            "read" or "played" => ThemeBrush("ZapReadTickBrush", Color.FromArgb(255, 83, 189, 235)),
            "failed" => ThemeBrush("ZapDangerBrush", Color.FromArgb(255, 241, 92, 109)),
            _ => ThemeBrush("ZapBubbleMetaBrush", Color.FromArgb(153, 255, 255, 255)),
        };
        DeliveryText.Foreground = brush;
        DeliveryFirstTick.Stroke = brush;
        DeliverySecondTick.Stroke = brush;

        switch (data.Delivery)
        {
            case "sending":
                DeliveryText.Text = "🕒";
                DeliveryText.Visibility = Visibility.Visible;
                break;
            case "failed":
                DeliveryText.Text = "⚠";
                DeliveryText.Visibility = Visibility.Visible;
                break;
            case "sent":
                DeliveryTicks.Width = 8.8;
                DeliveryTicks.Visibility = Visibility.Visible;
                break;
            case "delivered" or "read" or "played":
                DeliveryTicks.Width = 13.4;
                DeliverySecondTick.Visibility = Visibility.Visible;
                DeliveryTicks.Visibility = Visibility.Visible;
                break;
            default:
                DeliveryText.Text = "";
                break;
        }
    }

    private void BuildContent(MessageItemVm msg, MessageDto data)
    {
        switch (data.Kind)
        {
            case "text":
                BuildTextContent(data);
                break;
            case "image":
            case "video":
            case "video_note":
                BuildMediaContent(msg, data);
                break;
            case "voice":
            case "audio":
                BuildAudioContent(msg, data);
                break;
            case "sticker":
                BuildStickerContent(msg, data);
                break;
            case "document":
                BuildDocumentContent(msg, data);
                break;
            case "location":
                BuildLocationContent(data);
                break;
            case "contact":
                BuildContactContent(data);
                break;
            case "poll":
                BuildPollContent(msg, data);
                break;
            case "interactive":
                BuildInteractiveContent(msg, data);
                break;
            case "view_once":
                ContentHost.Children.Add(MakePill("🔒 View once message", true));
                break;
            case "call":
                BuildCallContent(data);
                break;
            case "deleted":
                ContentHost.Children.Add(new TextBlock
                {
                    Text = "This message was deleted",
                    FontStyle = Windows.UI.Text.FontStyle.Italic,
                    Foreground = ThemeBrush("ZapBubbleMetaBrush", Color.FromArgb(153, 255, 255, 255)),
                    FontSize = 13,
                });
                break;
            default:
                BuildTextContent(data);
                break;
        }
    }

    private void BuildTextContent(MessageDto data)
    {
        // ContentHost is a Grid, whose children share one cell. Text and a
        // preview card are separate rows, so gather them before adding them.
        var panel = new StackPanel();
        var formatted = new FormattedTextControl();
        formatted.SetText(data.Text);
        panel.Children.Add(formatted);

        if (data.LinkPreview is not null)
        {
            panel.Children.Add(BuildLinkPreviewCard(data.LinkPreview));
        }
        ContentHost.Children.Add(panel);
    }

    private UIElement BuildLinkPreviewCard(LinkPreviewDto preview)
    {
        var thumbnailBitmap = MediaHelper.LoadBitmap(preview.ThumbnailPath, 160) ?? MediaHelper.LoadBitmapBase64(preview.ThumbnailBase64);
        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var textPanel = new StackPanel
        {
            Margin = new Thickness(10, 8, thumbnailBitmap is null ? 10 : 4, 8),
            VerticalAlignment = VerticalAlignment.Center,
            Spacing = 2,
        };
        if (!string.IsNullOrWhiteSpace(preview.Title))
        {
            textPanel.Children.Add(new TextBlock
            {
                Text = preview.Title,
                FontWeight = FontWeights.SemiBold,
                FontSize = 13,
                TextTrimming = TextTrimming.CharacterEllipsis,
                MaxLines = 2,
                TextWrapping = TextWrapping.Wrap,
            });
        }
        if (!string.IsNullOrWhiteSpace(preview.Description))
        {
            textPanel.Children.Add(new TextBlock
            {
                Text = preview.Description,
                FontSize = 12,
                Foreground = ThemeBrush("TextFillColorSecondaryBrush", Color.FromArgb(190, 255, 255, 255)),
                TextTrimming = TextTrimming.CharacterEllipsis,
                MaxLines = 2,
                TextWrapping = TextWrapping.Wrap,
            });
        }
        textPanel.Children.Add(new TextBlock
        {
            Text = preview.Domain ?? preview.Url,
            FontSize = 11,
            Foreground = ThemeBrush("ZapAccentBrush", Color.FromArgb(255, 0, 168, 132)),
            TextTrimming = TextTrimming.CharacterEllipsis,
        });
        grid.Children.Add(textPanel);

        if (thumbnailBitmap is not null)
        {
            // Keep the picture inside the card rather than flush against its edge;
            // its own radius therefore cannot fight the card's rounded corners.
            var thumbnail = new Border
            {
                Width = 72,
                Height = 72,
                Margin = new Thickness(6),
                CornerRadius = new CornerRadius(6),
                Background = new ImageBrush
                {
                    ImageSource = thumbnailBitmap,
                    Stretch = Stretch.UniformToFill,
                },
            };
            Grid.SetColumn(thumbnail, 1);
            grid.Children.Add(thumbnail);
        }

        var border = new Border
        {
            Margin = new Thickness(0, 7, 0, 0),
            Background = ThemeBrush("ZapQuoteBgBrush", Color.FromArgb(31, 255, 255, 255)),
            CornerRadius = new CornerRadius(8),
            Child = grid,
        };
        border.Tapped += (_, e) =>
        {
            MediaHelper.OpenExternal(preview.Url);
            e.Handled = true;
        };
        return border;
    }

    private void BuildMediaContent(MessageItemVm msg, MessageDto data)
    {
        if (_state is null) return;
        var panel = new StackPanel();
        var mediaGrid = new Grid { MaxWidth = data.Kind == "video_note" ? 230 : 430 };
        var mediaPath = data.MediaPath;
        var hasMedia = HasFile(mediaPath);
        var thumbPath = !string.IsNullOrWhiteSpace(data.ThumbnailPath) ? data.ThumbnailPath : data.Kind == "image" ? mediaPath : null;
        var visualHost = new Grid();
        var (boxWidth, boxHeight) = ComputeMediaBoxSize(data.Width, data.Height, data.Kind == "video_note");
        if (boxWidth is > 0 && boxHeight is > 0)
        {
            visualHost.Width = boxWidth.Value;
            visualHost.Height = boxHeight.Value;
        }
        else
        {
            visualHost.MinWidth = data.Kind == "video_note" ? 220 : 180;
            visualHost.MinHeight = data.Kind == "video_note" ? 220 : 120;
            visualHost.MaxWidth = data.Kind == "video_note" ? 230 : 360;
            visualHost.MaxHeight = data.Kind == "video_note" ? 230 : 330;
        }

        UIElement MakeMediaPlaceholder(string? note = null)
        {
            var stack = new StackPanel
            {
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                Spacing = 6,
            };
            stack.Children.Add(new FontIcon
            {
                Glyph = data.Kind == "image" ? "\uEB9F" : "\uE714",
                FontSize = 42,
                HorizontalAlignment = HorizontalAlignment.Center,
                Foreground = ThemeBrush("ZapBubbleMetaBrush", Color.FromArgb(153, 255, 255, 255)),
            });
            if (!string.IsNullOrWhiteSpace(note))
            {
                stack.Children.Add(new TextBlock
                {
                    Text = note,
                    FontSize = 11,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    Foreground = ThemeBrush("ZapBubbleMetaBrush", Color.FromArgb(190, 255, 255, 255)),
                });
            }
            return new Border
            {
                Width = boxWidth ?? (data.Kind == "video_note" ? 220 : 320),
                Height = boxHeight ?? (data.Kind == "video_note" ? 220 : 180),
                Background = ThemeBrush("ZapQuoteBgBrush", Color.FromArgb(31, 255, 255, 255)),
                CornerRadius = new CornerRadius(8),
                Child = stack,
            };
        }

        void ShowVisual(Microsoft.UI.Xaml.Media.ImageSource source, Action? onImageFailed)
        {
            visualHost.Children.Clear();
            if (data.Kind == "video_note")
            {
                visualHost.Children.Add(new Ellipse
                {
                    Width = 220,
                    Height = 220,
                    Fill = new ImageBrush { ImageSource = source, Stretch = Stretch.UniformToFill },
                });
            }
            else
            {
                var image = new Image
                {
                    Source = source,
                    Stretch = boxWidth is > 0 && boxHeight is > 0 ? Stretch.UniformToFill : Stretch.Uniform,
                    MaxHeight = 330,
                    MaxWidth = 360,
                };
                if (onImageFailed is not null) image.ImageFailed += (_, _) => onImageFailed();
                visualHost.Children.Add(new Border
                {
                    CornerRadius = new CornerRadius(9),
                    Background = ThemeBrush("ZapQuoteBgBrush", Color.FromArgb(31, 255, 255, 255)),
                    Child = image,
                });
            }
        }

        if (data.ViewOnce && !hasMedia)
        {
            mediaGrid.Children.Add(MakePill("🔒 View once photo", true));
        }
        else
        {
            void ShowFallbackThumbnailOrPlaceholder(string? failureNote)
            {
                var fallback = MediaHelper.LoadBitmapBase64(data.ThumbnailBase64, onFailed: () =>
                {
                    visualHost.Children.Clear();
                    visualHost.Children.Add(MakeMediaPlaceholder(failureNote));
                });
                if (fallback is not null)
                {
                    ShowVisual(fallback, () =>
                    {
                        visualHost.Children.Clear();
                        visualHost.Children.Add(MakeMediaPlaceholder(failureNote));
                    });
                }
                else
                {
                    visualHost.Children.Clear();
                    visualHost.Children.Add(MakeMediaPlaceholder(failureNote));
                }
            }

            var fileBitmap = MediaHelper.LoadBitmap(thumbPath, 900, onFailed: () => ShowFallbackThumbnailOrPlaceholder("Could not display image"));
            if (fileBitmap is not null)
            {
                ShowVisual(fileBitmap, null);
            }
            else
            {
                ShowFallbackThumbnailOrPlaceholder(null);
            }
            mediaGrid.Children.Add(visualHost);
        }

        if ((data.Kind == "video" || data.Kind == "video_note") && data.DurationSecs is not null)
        {
            var duration = new Border
            {
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Bottom,
                Margin = new Thickness(0, 0, 7, 7),
                Padding = new Thickness(6, 2, 6, 2),
                Background = new SolidColorBrush(Color.FromArgb(170, 0, 0, 0)),
                CornerRadius = new CornerRadius(8),
                Child = new TextBlock
                {
                    Text = MessageItemVm.FormatDuration(data.DurationSecs),
                    FontSize = 11,
                    Foreground = new SolidColorBrush(Colors.White),
                },
            };
            mediaGrid.Children.Add(duration);
        }

        if (data.Kind is "video" or "video_note")
        {
            var play = new FontIcon
            {
                Glyph = "\uE768",
                FontSize = data.Kind == "video_note" ? 30 : 42,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                Foreground = new SolidColorBrush(Color.FromArgb(230, 255, 255, 255)),
                IsHitTestVisible = false,
            };
            mediaGrid.Children.Add(play);
        }

        if (!hasMedia && !data.ViewOnce)
        {
            if (data.Downloading)
            {
                var progress = new ProgressBar
                {
                    Minimum = 0,
                    Maximum = 100,
                    Value = data.DownloadPercent ?? 0,
                    VerticalAlignment = VerticalAlignment.Bottom,
                    Height = 4,
                };
                _mediaProgressBar = progress;
                mediaGrid.Children.Add(progress);
            }
            else
            {
                var download = MakeOverlayButton("\uE896", "Download media");
                download.HorizontalAlignment = HorizontalAlignment.Center;
                download.VerticalAlignment = VerticalAlignment.Center;
                download.Click += (_, e) => _state.DownloadMedia(msg.Chat, msg.Id);
                mediaGrid.Children.Add(download);
            }
        }

        mediaGrid.Tapped += (_, e) =>
        {
            if (!hasMedia || string.IsNullOrWhiteSpace(mediaPath)) return;
            if (data.Kind == "image") _state.RequestImagePreview(mediaPath, data.Caption);
            else MediaHelper.OpenExternal(mediaPath);
            e.Handled = true;
        };
        panel.Children.Add(mediaGrid);

        if (data.HasMotionClip)
        {
            var motion = new Button
            {
                Margin = new Thickness(0, 5, 0, 0),
                Padding = new Thickness(9, 3, 9, 3),
                HorizontalAlignment = HorizontalAlignment.Left,
                Content = string.IsNullOrWhiteSpace(data.MotionPath) ? "◉ Motion photo — download" : "▶ Play motion photo",
            };
            motion.Click += (_, _) =>
            {
                if (!string.IsNullOrWhiteSpace(data.MotionPath)) MediaHelper.OpenExternal(data.MotionPath);
                else _state.DownloadMotion(msg.Chat, msg.Id);
            };
            panel.Children.Add(motion);
        }

        if (!string.IsNullOrWhiteSpace(data.Caption))
        {
            var caption = new FormattedTextControl { Margin = new Thickness(0, 5, 0, 0) };
            caption.SetText(data.Caption);
            panel.Children.Add(caption);
        }

        if (!string.IsNullOrWhiteSpace(data.MediaError))
        {
            panel.Children.Add(new TextBlock
            {
                Text = data.MediaError,
                FontSize = 11,
                Foreground = ThemeBrush("ZapDangerBrush", Color.FromArgb(255, 241, 92, 109)),
                TextWrapping = TextWrapping.Wrap,
            });
        }

        ContentHost.Children.Add(panel);
    }

    private void BuildAudioContent(MessageItemVm msg, MessageDto data)
    {
        if (_state is null) return;
        var playback = _state.AudioPlayback;
        var isThis = playback.MessageId == msg.Id && playback.ChatId == msg.Chat;
        var playing = isThis && playback.Playing;
        var duration = isThis && playback.DurationSecs > 0 ? playback.DurationSecs : data.DurationSecs ?? 0;
        var position = isThis ? playback.PositionSecs : 0;
        var hasFile = HasFile(data.MediaPath);

        var row = new Grid { MinWidth = 270 };
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var play = new Button
        {
            Width = 38,
            Height = 38,
            Padding = new Thickness(0),
            CornerRadius = new CornerRadius(19),
            Background = ThemeBrush("ZapAccentBrush", Color.FromArgb(255, 0, 168, 132)),
            IsEnabled = hasFile,
            Content = new FontIcon { Glyph = playing ? "\uE769" : "\uE768", FontSize = 15, Foreground = new SolidColorBrush(Colors.White) },
        };
        play.Click += (_, _) =>
        {
            if (!string.IsNullOrWhiteSpace(data.MediaPath)) _state.TogglePlayVoice(msg.Chat, msg.Id, data.MediaPath);
        };
        row.Children.Add(play);

        var center = new StackPanel { Margin = new Thickness(8, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center };
        var waveform = new AudioWaveformControl { Width = 190 };
        waveform.SetWaveform(data.Waveform, duration > 0 ? position / duration : 0);
        waveform.SeekRequested += fraction =>
        {
            if (duration > 0) _state.SeekVoice(fraction * duration);
        };
        center.Children.Add(waveform);

        var meta = new Grid();
        meta.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        meta.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        meta.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var posText = new TextBlock
        {
            Text = $"{FormatSeconds(position)} / {FormatSeconds(duration)}",
            FontSize = 10,
            Foreground = ThemeBrush("ZapBubbleMetaBrush", Color.FromArgb(153, 255, 255, 255)),
        };
        meta.Children.Add(posText);

        var speed = new Button
        {
            Padding = new Thickness(7, 1, 7, 1),
            Margin = new Thickness(0),
            MinHeight = 20,
            FontSize = 10,
            Content = $"{(isThis ? playback.Speed : 1.0f):0.#}x",
            HorizontalAlignment = HorizontalAlignment.Right,
        };
        Grid.SetColumn(speed, 2);
        speed.Click += (_, _) => _state.CycleVoiceSpeed();
        meta.Children.Add(speed);
        center.Children.Add(meta);
        Grid.SetColumn(center, 1);
        row.Children.Add(center);

        if (!hasFile)
        {
            if (data.Downloading)
            {
                var progress = new ProgressBar { Width = 42, Maximum = 100, Value = data.DownloadPercent ?? 0, VerticalAlignment = VerticalAlignment.Center };
                Grid.SetColumn(progress, 2);
                row.Children.Add(progress);
            }
            else
            {
                var download = MakeOverlayButton("\uE896", "Download audio");
                download.Width = 32;
                download.Height = 32;
                Grid.SetColumn(download, 2);
                download.Click += (_, _) => _state.DownloadMedia(msg.Chat, msg.Id);
                row.Children.Add(download);
            }
        }

        ContentHost.Children.Add(row);
    }

    private void BuildStickerContent(MessageItemVm msg, MessageDto data)
    {
        var bitmap = MediaHelper.LoadBitmap(data.MediaPath, 280);
        if (bitmap is not null)
        {
            ContentHost.Children.Add(new Image
            {
                Source = bitmap,
                Width = 140,
                Height = 140,
                Stretch = Stretch.Uniform,
            });
        }
        else
        {
            var download = new Button
            {
                Content = data.Downloading ? "Downloading…" : "Download sticker",
                IsEnabled = !data.Downloading,
                Padding = new Thickness(10, 5, 10, 5),
            };
            download.Click += (_, _) => _state?.DownloadMedia(msg.Chat, msg.Id);
            ContentHost.Children.Add(download);
        }
    }

    private void BuildDocumentContent(MessageItemVm msg, MessageDto data)
    {
        if (_state is null) return;
        var grid = new Grid { MinWidth = 250 };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var iconBorder = new Border
        {
            Width = 42,
            Height = 42,
            CornerRadius = new CornerRadius(8),
            Background = ThemeBrush("ZapAccentSubtleBrush", Color.FromArgb(38, 0, 168, 132)),
            Child = new FontIcon
            {
                Glyph = "\uE8A5",
                FontSize = 20,
                Foreground = ThemeBrush("ZapAccentBrush", Color.FromArgb(255, 0, 168, 132)),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
            },
        };
        grid.Children.Add(iconBorder);

        var text = new StackPanel { Margin = new Thickness(9, 0, 9, 0), VerticalAlignment = VerticalAlignment.Center };
        text.Children.Add(new TextBlock { Text = data.FileName ?? "Document", FontSize = 13, FontWeight = FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis });
        var details = string.Join(" • ", new[] { MessageItemVm.FormatSize(data.FileSize), data.Mime }.Where(s => !string.IsNullOrWhiteSpace(s)));
        text.Children.Add(new TextBlock { Text = details, FontSize = 11, Foreground = ThemeBrush("ZapBubbleMetaBrush", Color.FromArgb(153, 255, 255, 255)), TextTrimming = TextTrimming.CharacterEllipsis });
        Grid.SetColumn(text, 1);
        grid.Children.Add(text);

        var hasFile = HasFile(data.MediaPath);
        var action = new Button
        {
            Content = hasFile ? "Open" : data.Downloading ? "…" : "Download",
            IsEnabled = !data.Downloading,
            VerticalAlignment = VerticalAlignment.Center,
            Padding = new Thickness(10, 4, 10, 4),
        };
        action.Click += (_, _) =>
        {
            if (hasFile && !string.IsNullOrWhiteSpace(data.MediaPath)) MediaHelper.OpenExternal(data.MediaPath);
            else _state.DownloadMedia(msg.Chat, msg.Id);
        };
        Grid.SetColumn(action, 2);
        grid.Children.Add(action);

        if (!string.IsNullOrWhiteSpace(data.Caption))
        {
            var panel = new StackPanel();
            panel.Children.Add(grid);
            var caption = new FormattedTextControl { Margin = new Thickness(0, 5, 0, 0) };
            caption.SetText(data.Caption);
            panel.Children.Add(caption);
            ContentHost.Children.Add(panel);
        }
        else
        {
            ContentHost.Children.Add(grid);
        }
    }

    private void BuildLocationContent(MessageDto data)
    {
        var panel = new StackPanel { MinWidth = 235 };
        var title = new Grid();
        title.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        title.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        title.Children.Add(new FontIcon { Glyph = "\uE707", FontSize = 22, Foreground = ThemeBrush("ZapAccentBrush", Color.FromArgb(255, 0, 168, 132)), Margin = new Thickness(0, 0, 8, 0) });
        var lines = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        Grid.SetColumn(lines, 1);
        lines.Children.Add(new TextBlock { Text = data.LocationName ?? "Location", FontWeight = FontWeights.SemiBold, FontSize = 13, TextWrapping = TextWrapping.Wrap });
        if (!string.IsNullOrWhiteSpace(data.LocationAddress))
        {
            lines.Children.Add(new TextBlock { Text = data.LocationAddress, FontSize = 12, Foreground = ThemeBrush("ZapBubbleMetaBrush", Color.FromArgb(153, 255, 255, 255)), TextWrapping = TextWrapping.Wrap });
        }
        if (data.Latitude is not null && data.Longitude is not null)
        {
            lines.Children.Add(new TextBlock { Text = $"{data.Latitude:0.00000}, {data.Longitude:0.00000}", FontSize = 11, Foreground = ThemeBrush("ZapBubbleMetaBrush", Color.FromArgb(153, 255, 255, 255)) });
        }
        title.Children.Add(lines);
        panel.Children.Add(title);

        if (data.Latitude is not null && data.Longitude is not null)
        {
            var open = new HyperlinkButton
            {
                Content = "Open in Maps",
                Margin = new Thickness(0, 5, 0, 0),
                Padding = new Thickness(0),
            };
            var url = $"https://www.google.com/maps/search/?api=1&query={data.Latitude.Value.ToString(System.Globalization.CultureInfo.InvariantCulture)},{data.Longitude.Value.ToString(System.Globalization.CultureInfo.InvariantCulture)}";
            open.Click += (_, _) => MediaHelper.OpenExternal(url);
            panel.Children.Add(open);
        }
        ContentHost.Children.Add(panel);
    }

    private void BuildContactContent(MessageDto data)
    {
        var row = new Grid { MinWidth = 220 };
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        var avatar = new AvatarControl { DisplayName = data.ContactName ?? "?", Size = 42, Margin = new Thickness(0, 0, 9, 0) };
        row.Children.Add(avatar);
        var text = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        text.Children.Add(new TextBlock { Text = data.ContactName ?? "Contact", FontWeight = FontWeights.SemiBold, FontSize = 13, TextTrimming = TextTrimming.CharacterEllipsis });
        text.Children.Add(new TextBlock { Text = data.ContactPhone ?? "", FontSize = 12, Foreground = ThemeBrush("ZapBubbleMetaBrush", Color.FromArgb(153, 255, 255, 255)), TextTrimming = TextTrimming.CharacterEllipsis });
        Grid.SetColumn(text, 1);
        row.Children.Add(text);
        ContentHost.Children.Add(row);
    }

    private void BuildPollContent(MessageItemVm msg, MessageDto data)
    {
        if (_state is null) return;
        var panel = new StackPanel { MinWidth = 260 };
        panel.Children.Add(new TextBlock
        {
            Text = data.PollQuestion ?? data.Text,
            FontSize = 14,
            FontWeight = FontWeights.SemiBold,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 0, 0, 6),
        });

        var options = data.PollOptions ?? new List<PollOptionDto>();
        var totalVotes = Math.Max(1, options.Sum(o => o.Votes));
        foreach (var option in options)
        {
            var percent = (int)Math.Round(option.Votes * 100.0 / totalVotes);
            var button = new Button
            {
                HorizontalAlignment = HorizontalAlignment.Stretch,
                HorizontalContentAlignment = HorizontalAlignment.Stretch,
                Padding = new Thickness(0),
                Margin = new Thickness(0, 2, 0, 2),
                Background = ThemeBrush("ZapQuoteBgBrush", Color.FromArgb(31, 255, 255, 255)),
                BorderBrush = option.VotedByMe ? ThemeBrush("ZapAccentBrush", Color.FromArgb(255, 0, 168, 132)) : new SolidColorBrush(Colors.Transparent),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(7),
            };

            var outer = new Grid { MinHeight = 34 };
            outer.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(percent, GridUnitType.Star) });
            outer.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(100 - percent, GridUnitType.Star) });
            var fill = new Border { Background = ThemeBrush("ZapAccentSubtleBrush", Color.FromArgb(38, 0, 168, 132)) };
            outer.Children.Add(fill);
            var content = new Grid { Margin = new Thickness(9, 5, 9, 5) };
            Grid.SetColumnSpan(content, 2);
            content.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            content.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            content.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            content.Children.Add(new TextBlock { Text = option.VotedByMe ? "●" : "○", Foreground = ThemeBrush("ZapAccentBrush", Color.FromArgb(255, 0, 168, 132)), Margin = new Thickness(0, 0, 6, 0) });
            content.Children.Add(new TextBlock { Text = option.Label, TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center });
            Grid.SetColumn((FrameworkElement)content.Children[1], 1);
            content.Children.Add(new TextBlock { Text = $"{option.Votes} · {percent}%", FontSize = 11, Foreground = ThemeBrush("ZapBubbleMetaBrush", Color.FromArgb(153, 255, 255, 255)), VerticalAlignment = VerticalAlignment.Center });
            Grid.SetColumn((FrameworkElement)content.Children[2], 2);
            outer.Children.Add(content);
            button.Content = outer;

            button.Click += (_, _) =>
            {
                var multiple = (data.PollMaxChoices ?? 1) != 1;
                List<int> choices;
                if (!multiple)
                {
                    choices = option.VotedByMe ? new List<int>() : new List<int> { option.Index };
                }
                else
                {
                    choices = options.Where(o => o.VotedByMe && o.Index != option.Index).Select(o => o.Index).ToList();
                    if (!option.VotedByMe) choices.Add(option.Index);
                    var max = data.PollMaxChoices ?? int.MaxValue;
                    if (max > 0 && choices.Count > max) choices = choices.Take(max).ToList();
                }
                _state.VotePoll(msg.Chat, msg.Id, choices);
            };
            panel.Children.Add(button);
        }

        var footer = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Margin = new Thickness(0, 5, 0, 0) };
        var viewVotes = new HyperlinkButton { Content = "View votes", Padding = new Thickness(0) };
        viewVotes.Click += (_, _) => _state.RequestPollVotes(msg);
        footer.Children.Add(viewVotes);
        if (data.PollIncomplete)
        {
            footer.Children.Add(new TextBlock
            {
                Text = "Some votes may be missing",
                FontSize = 11,
                Foreground = ThemeBrush("ZapBubbleMetaBrush", Color.FromArgb(153, 255, 255, 255)),
                VerticalAlignment = VerticalAlignment.Center,
            });
        }
        panel.Children.Add(footer);
        ContentHost.Children.Add(panel);
    }

    private void BuildInteractiveContent(MessageItemVm msg, MessageDto data)
    {
        if (_state is null) return;
        var panel = new StackPanel { MinWidth = 240 };
        if (!string.IsNullOrWhiteSpace(data.Text))
        {
            var body = new FormattedTextControl();
            body.SetText(data.Text);
            panel.Children.Add(body);
        }

        if (data.InteractiveCards is { Count: > 0 })
        {
            var scroller = new ScrollViewer
            {
                HorizontalScrollMode = ScrollMode.Enabled,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
                VerticalScrollMode = ScrollMode.Disabled,
                Margin = new Thickness(0, 7, 0, 0),
                MaxWidth = 460,
            };
            var strip = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
            foreach (var card in data.InteractiveCards)
            {
                strip.Children.Add(BuildInteractiveCard(msg, card));
            }
            scroller.Content = strip;
            panel.Children.Add(scroller);
        }

        if (data.InteractiveButtons is { Count: > 0 })
        {
            var buttons = new StackPanel { Margin = new Thickness(0, 7, 0, 0), Spacing = 4 };
            foreach (var buttonDto in data.InteractiveButtons)
            {
                buttons.Children.Add(BuildInteractiveButton(msg, buttonDto));
            }
            panel.Children.Add(buttons);
        }

        if (!string.IsNullOrWhiteSpace(data.InteractiveFooter))
        {
            panel.Children.Add(new TextBlock
            {
                Text = data.InteractiveFooter,
                FontSize = 11,
                Foreground = ThemeBrush("ZapBubbleMetaBrush", Color.FromArgb(153, 255, 255, 255)),
                Margin = new Thickness(0, 5, 0, 0),
                TextWrapping = TextWrapping.Wrap,
            });
        }
        ContentHost.Children.Add(panel);
    }

    private UIElement BuildInteractiveCard(MessageItemVm msg, InteractiveCardDto card)
    {
        var panel = new StackPanel { Width = 218, Spacing = 5 };
        if (!string.IsNullOrWhiteSpace(card.Header))
        {
            panel.Children.Add(new TextBlock { Text = card.Header, FontWeight = FontWeights.SemiBold, FontSize = 12, TextTrimming = TextTrimming.CharacterEllipsis });
        }
        var imageSource = MediaHelper.LoadBitmap(card.ImagePath, 440) ?? MediaHelper.LoadBitmapBase64(card.ThumbnailBase64);
        if (imageSource is not null)
        {
            var image = new Image
            {
                Source = imageSource,
                Height = 118,
                Stretch = Stretch.UniformToFill,
            };
            if (!string.IsNullOrWhiteSpace(card.ImagePath) && File.Exists(card.ImagePath))
            {
                image.Tapped += (_, e) =>
                {
                    _state?.RequestImagePreview(card.ImagePath, card.Body);
                    e.Handled = true;
                };
            }
            panel.Children.Add(image);
        }
        if ((string.IsNullOrWhiteSpace(card.ImagePath) || !File.Exists(card.ImagePath)) && card.HasImage && _state is not null)
        {
            var download = new Button { Content = "Download image", HorizontalAlignment = HorizontalAlignment.Stretch };
            download.Click += (_, _) => _state.DownloadMedia(msg.Chat, msg.Id, card.CardIndex);
            panel.Children.Add(download);
        }
        var body = new FormattedTextControl();
        body.SetText(card.Body);
        panel.Children.Add(body);
        foreach (var button in card.Buttons)
        {
            panel.Children.Add(BuildInteractiveButton(msg, button));
        }
        if (!string.IsNullOrWhiteSpace(card.Footer))
        {
            panel.Children.Add(new TextBlock { Text = card.Footer, FontSize = 10, Foreground = ThemeBrush("ZapBubbleMetaBrush", Color.FromArgb(153, 255, 255, 255)) });
        }
        return new Border
        {
            Width = 228,
            Padding = new Thickness(7),
            Background = ThemeBrush("ZapQuoteBgBrush", Color.FromArgb(31, 255, 255, 255)),
            CornerRadius = new CornerRadius(9),
            Child = panel,
        };
    }

    private UIElement BuildInteractiveButton(MessageItemVm msg, InteractiveButtonDto dto)
    {
        var button = new Button
        {
            Content = dto.Label,
            IsEnabled = dto.Enabled,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            Padding = new Thickness(9, 5, 9, 5),
        };

        switch (dto.Kind)
        {
            case "reply":
                button.Click += (_, _) => _state?.ReplyInteractive(msg.Chat, msg.Id, dto.Index);
                return button;
            case "copy":
                button.Click += (_, _) =>
                {
                    MediaHelper.CopyText(dto.CopyCode ?? dto.Label);
                    _state?.ShowToast("Copied");
                };
                return button;
            case "url":
                button.Click += (_, _) => MediaHelper.OpenExternal(dto.Url ?? "");
                return button;
            case "list":
                var flyout = new MenuFlyout();
                foreach (var group in dto.Choices.GroupBy(c => c.Section))
                {
                    if (!string.IsNullOrWhiteSpace(group.Key))
                    {
                        flyout.Items.Add(new MenuFlyoutItem { Text = group.Key, IsEnabled = false });
                    }
                    foreach (var choice in group)
                    {
                        var item = new MenuFlyoutItem
                        {
                            Text = string.IsNullOrWhiteSpace(choice.Description) ? choice.Title : $"{choice.Title} — {choice.Description}",
                        };
                        item.Click += (_, _) => _state?.ReplyInteractive(msg.Chat, msg.Id, dto.Index, choice.Index);
                        flyout.Items.Add(item);
                    }
                }
                button.Click += (_, _) => flyout.ShowAt(button);
                return button;
            default:
                button.IsEnabled = false;
                return button;
        }
    }

    private void BuildCallContent(MessageDto data)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, MinWidth = 190 };
        row.Children.Add(new FontIcon
        {
            Glyph = data.CallVideo ? "\uE714" : "\uE717",
            FontSize = 17,
            Foreground = ThemeBrush("ZapAccentBrush", Color.FromArgb(255, 0, 168, 132)),
            VerticalAlignment = VerticalAlignment.Center,
        });
        var text = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        var status = data.CallStatus switch
        {
            "missed" => "Missed",
            "declined" => "Declined",
            "failed" => "Failed",
            "cancelled" => "Cancelled",
            _ => data.FromMe ? "Outgoing" : "Incoming",
        };
        text.Children.Add(new TextBlock { Text = $"{status} {(data.CallVideo ? "video" : "voice")} call", FontSize = 13, FontWeight = FontWeights.SemiBold });
        if (data.DurationSecs is not null)
        {
            text.Children.Add(new TextBlock { Text = MessageItemVm.FormatDuration(data.DurationSecs), FontSize = 11, Foreground = ThemeBrush("ZapBubbleMetaBrush", Color.FromArgb(153, 255, 255, 255)) });
        }
        row.Children.Add(text);
        ContentHost.Children.Add(row);
    }

    private void BuildReactions(MessageItemVm msg, MessageDto data)
    {
        if (_state is null || data.Reactions.Count == 0)
        {
            ReactionsHost.Visibility = Visibility.Collapsed;
            return;
        }

        foreach (var group in data.Reactions.GroupBy(r => r.Emoji).OrderByDescending(g => g.Count()))
        {
            var own = group.Any(r => r.FromMe);
            var content = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 3 };
            content.Children.Add(new TextBlock { Text = group.Key, FontSize = 13 });
            if (group.Count() > 1)
            {
                content.Children.Add(new TextBlock { Text = group.Count().ToString(), FontSize = 11, Foreground = own ? ThemeBrush("ZapAccentBrush", Color.FromArgb(255, 0, 168, 132)) : ThemeBrush("ZapBubbleMetaBrush", Color.FromArgb(153, 255, 255, 255)) });
            }
            var pill = new Button
            {
                Content = content,
                Padding = new Thickness(7, 2, 7, 2),
                MinHeight = 24,
                CornerRadius = new CornerRadius(12),
                Background = own
                    ? ThemeBrush("ZapAccentSubtleBrush", Color.FromArgb(38, 0, 168, 132))
                    : ThemeBrush("ZapIncomingBubbleBrush", Color.FromArgb(255, 32, 44, 51)),
                BorderThickness = new Thickness(1),
                BorderBrush = own ? ThemeBrush("ZapAccentBrush", Color.FromArgb(255, 0, 168, 132)) : new SolidColorBrush(Colors.Transparent),
            };
            pill.Click += (_, _) => _state.React(msg.Chat, msg.Id, group.Key);
            ReactionsHost.Children.Add(pill);
        }
        ReactionsHost.Visibility = Visibility.Visible;
    }

    private void ShowContextFlyout()
    {
        if (_msg is null || _state is null) return;
        var msg = _msg;
        var data = msg.Data;
        var flyout = new MenuFlyout();

        var quickEmojis = new[] { "👍", "❤️", "😂", "😮", "😢", "🙏" };
        var reactionRow = new MenuFlyoutItem
        {
            Text = "👍   ❤️   😂   😮   😢   🙏",
            Width = 218,
        };
        reactionRow.Tapped += (_, e) =>
        {
            var pos = e.GetPosition(reactionRow);
            var index = Math.Clamp((int)(pos.X / Math.Max(1, reactionRow.ActualWidth) * quickEmojis.Length), 0, quickEmojis.Length - 1);
            _state.React(msg.Chat, msg.Id, quickEmojis[index]);
            flyout.Hide();
            e.Handled = true;
        };
        flyout.Items.Add(reactionRow);
        flyout.Items.Add(new MenuFlyoutSeparator());

        AddMenuItem(flyout, "Reply", () => _state.ReplyingTo = msg);
        AddMenuItem(flyout, "Forward", () => _state.RequestForward(new List<string> { msg.Id }));
        AddMenuItem(flyout, data.Starred ? "Unstar" : "Star", () => _state.ToggleStar(msg.Chat, msg.Id, !data.Starred));
        AddMenuItem(flyout, data.Pinned ? "Unpin message" : "Pin message", () => _state.TogglePinMessage(msg.Chat, msg.Id, !data.Pinned));

        var copyText = !string.IsNullOrWhiteSpace(data.Text) ? data.Text : data.Caption;
        if (!string.IsNullOrWhiteSpace(copyText))
        {
            AddMenuItem(flyout, "Copy text", () => MediaHelper.CopyText(copyText));
        }
        if (data.FromMe && data.Kind == "text")
        {
            AddMenuItem(flyout, "Edit", () => _state.EditingMessage = msg);
        }
        AddMenuItem(flyout, "Message info", () => _state.RequestMessageInfo(msg));
        AddMenuItem(flyout, "Select messages", () =>
        {
            _state.SelectionMode = true;
            if (!msg.IsSelected) _state.ToggleMessageSelected(msg);
        });
        flyout.Items.Add(new MenuFlyoutSeparator());
        AddMenuItem(flyout, "Delete for me", () => _state.DeleteMessage(msg.Chat, msg.Id, false));
        if (data.FromMe)
        {
            AddMenuItem(flyout, "Delete for everyone", () => _state.DeleteMessage(msg.Chat, msg.Id, true));
        }

        flyout.ShowAt(BubbleBorder);
    }

    private static void AddMenuItem(MenuFlyout flyout, string text, Action action)
    {
        var item = new MenuFlyoutItem { Text = text };
        item.Click += (_, _) => action();
        flyout.Items.Add(item);
    }

    private void JumpToQuote()
    {
        if (_msg?.Data.Quoted is null || _state is null) return;
        var quoted = _msg.Data.Quoted;
        var targetChat = string.IsNullOrWhiteSpace(quoted.Chat) ? _msg.Chat : quoted.Chat!;
        if (targetChat == _msg.Chat && MessageJumpRequested is not null)
        {
            MessageJumpRequested.Invoke(quoted.Id);
        }
        else
        {
            _state.SelectChat(targetChat, quoted.Id);
        }
    }

    private Border MakePill(string text, bool muted)
    {
        return new Border
        {
            Padding = new Thickness(10, 6, 10, 6),
            Background = ThemeBrush("ZapQuoteBgBrush", Color.FromArgb(31, 255, 255, 255)),
            CornerRadius = new CornerRadius(9),
            Child = new TextBlock
            {
                Text = text,
                FontSize = 12,
                Foreground = muted ? ThemeBrush("ZapBubbleMetaBrush", Color.FromArgb(153, 255, 255, 255)) : null,
                TextWrapping = TextWrapping.Wrap,
            },
        };
    }

    private static Button MakeOverlayButton(string glyph, string tooltip)
    {
        var button = new Button
        {
            Width = 46,
            Height = 46,
            Padding = new Thickness(0),
            CornerRadius = new CornerRadius(23),
            Background = new SolidColorBrush(Color.FromArgb(190, 0, 0, 0)),
            Content = new FontIcon { Glyph = glyph, FontSize = 18, Foreground = new SolidColorBrush(Colors.White) },
        };
        ToolTipService.SetToolTip(button, tooltip);
        return button;
    }

    private static string FormatSeconds(double seconds)
    {
        var ts = TimeSpan.FromSeconds(Math.Max(0, seconds));
        return ts.TotalHours >= 1 ? ts.ToString(@"h\:mm\:ss") : ts.ToString(@"m\:ss");
    }

    private static (double? Width, double? Height) ComputeMediaBoxSize(int? width, int? height, bool videoNote)
    {
        if (videoNote) return (220, 220);
        if (width is not > 0 || height is not > 0) return (null, null);
        const double maxWidth = 360;
        const double maxHeight = 330;
        const double minWidth = 140;
        const double minHeight = 100;
        double w = width.Value;
        double h = height.Value;
        var scale = Math.Min(maxWidth / w, maxHeight / h);
        if (scale < 1.0)
        {
            w *= scale;
            h *= scale;
        }
        else if (w < minWidth && h < minHeight)
        {
            var up = Math.Min(minWidth / w, minHeight / h);
            w = Math.Min(maxWidth, w * up);
            h = Math.Min(maxHeight, h * up);
        }
        return (Math.Max(minWidth, Math.Round(w)), Math.Max(minHeight, Math.Round(h)));
    }

    private static bool HasFile(string? path) => !string.IsNullOrWhiteSpace(path) && File.Exists(path);

    private static Brush ThemeBrush(string key, Color fallback)
    {
        try
        {
            if (Application.Current?.Resources is ResourceDictionary resources &&
                resources.TryGetValue(key, out var value) && value is Brush brush)
            {
                return brush;
            }
        }
        catch { }
        return new SolidColorBrush(fallback);
    }

    private static Brush SenderColor(string? sender)
    {
        var palette = new[]
        {
            Color.FromArgb(255, 53, 189, 235), Color.FromArgb(255, 0, 168, 132),
            Color.FromArgb(255, 236, 105, 92), Color.FromArgb(255, 186, 104, 200),
            Color.FromArgb(255, 255, 179, 71), Color.FromArgb(255, 100, 181, 246),
            Color.FromArgb(255, 129, 199, 132), Color.FromArgb(255, 240, 98, 146),
        };
        var hash = 0;
        foreach (var c in sender ?? "") hash = unchecked(hash * 31 + c);
        return new SolidColorBrush(palette[Math.Abs(hash) % palette.Length]);
    }
}

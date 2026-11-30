using System.Collections.ObjectModel;
using System.Collections.Specialized;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Media;
using WapFast.WinUI.Models;
using WapFast.WinUI.Services;
using WapFast.WinUI.State;

namespace WapFast.WinUI.Dialogs;

public sealed partial class LabelsDialog : ContentDialog
{
    private readonly AppState _state;
    private readonly string? _chatId;
    private readonly ObservableCollection<LabelRow> _rows = new();
    private string _selectedColor = "#00A884";

    public LabelsDialog(AppState state, string? chatId = null)
    {
        _state = state;
        _chatId = chatId;
        InitializeComponent();

        LabelsList.ItemsSource = _rows;
        ReloadLabels();

        _state.Labels.CollectionChanged += OnLabelsChanged;
        Closed += OnDialogClosed;
    }

    public sealed class LabelRow : ObservableObject
    {
        private bool _isAssigned;

        public LabelRow(LabelDto label, bool canAssign, bool isAssigned)
        {
            Label = label;
            CanAssign = canAssign;
            _isAssigned = isAssigned;
            ColorBrush = ThemeService.TryParseHex(label.ColorHex, out var color)
                ? new SolidColorBrush(color)
                : new SolidColorBrush(Microsoft.UI.Colors.Gray);
        }

        public LabelDto Label { get; }
        public string Id => Label.Id;
        public string Name => Label.Name;
        public SolidColorBrush ColorBrush { get; }
        public bool CanAssign { get; }
        public Visibility AssignVisibility => CanAssign ? Visibility.Visible : Visibility.Collapsed;

        public bool IsAssigned
        {
            get => _isAssigned;
            set => SetField(ref _isAssigned, value);
        }
    }

    private void OnLabelsChanged(object? sender, NotifyCollectionChangedEventArgs e) => ReloadLabels();

    private void ReloadLabels()
    {
        var assignedIds = AssignedLabelIds().ToHashSet();
        _rows.Clear();
        foreach (var label in _state.Labels.OrderBy(l => l.Name, StringComparer.CurrentCultureIgnoreCase))
        {
            _rows.Add(new LabelRow(label, _chatId is not null, assignedIds.Contains(label.Id)));
        }
        NoLabelsText.Visibility = _rows.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private IEnumerable<string> AssignedLabelIds()
    {
        if (_chatId is null) yield break;
        var chat = _state.AllChats.FirstOrDefault(c => c.Id == _chatId);
        if (chat is null) yield break;
        foreach (var labelId in chat.Data.Labels) yield return labelId;
    }

    private void OnColorSwatchClick(object sender, RoutedEventArgs e)
    {
        if (sender is not ToggleButton selected) return;
        _selectedColor = selected.Tag?.ToString() ?? _selectedColor;
        foreach (var button in ColorSwatchPanel.Children.OfType<ToggleButton>())
        {
            button.IsChecked = ReferenceEquals(button, selected);
        }
    }

    private void OnAddLabelClick(object sender, RoutedEventArgs e)
    {
        var name = LabelNameBox.Text.Trim();
        if (string.IsNullOrWhiteSpace(name))
        {
            CreateErrorText.Text = "Enter a label name.";
            CreateErrorText.Visibility = Visibility.Visible;
            return;
        }

        CreateErrorText.Visibility = Visibility.Collapsed;
        _state.CreateLabel(name, _selectedColor);
        LabelNameBox.Text = "";
    }

    private void OnAssignLabelClick(object sender, RoutedEventArgs e)
    {
        if (_chatId is null) return;
        if (sender is CheckBox checkBox && checkBox.DataContext is LabelRow row)
        {
            var assigned = checkBox.IsChecked == true;
            row.IsAssigned = assigned;
            _state.SetChatLabel(_chatId, row.Id, assigned);
        }
    }

    private void OnDeleteLabelClick(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement element && element.DataContext is LabelRow row)
        {
            _state.DeleteLabel(row.Id);
        }
    }

    private void OnDialogClosed(ContentDialog sender, ContentDialogClosedEventArgs args)
    {
        Closed -= OnDialogClosed;
        _state.Labels.CollectionChanged -= OnLabelsChanged;
    }
}

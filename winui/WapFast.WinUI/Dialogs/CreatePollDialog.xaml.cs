using System.Collections.ObjectModel;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using WapFast.WinUI.Models;
using WapFast.WinUI.State;

namespace WapFast.WinUI.Dialogs;

public sealed partial class CreatePollDialog : ContentDialog
{
    private const int MinOptions = 2;
    private const int MaxOptions = 12;

    private readonly AppState _state;
    private readonly string _chatId;
    private readonly ObservableCollection<PollOptionInput> _options = new();

    public CreatePollDialog(AppState state, string chatId)
    {
        _state = state;
        _chatId = chatId;
        InitializeComponent();

        OptionsList.ItemsSource = _options;
        AddOption();
        AddOption();
        UpdateValidationState();
    }

    public sealed class PollOptionInput : ObservableObject
    {
        private string _text = "";
        private string _placeholder = "Option";
        private bool _canRemove;

        public string Text
        {
            get => _text;
            set => SetField(ref _text, value);
        }

        public string Placeholder
        {
            get => _placeholder;
            private set => SetField(ref _placeholder, value);
        }

        public bool CanRemove
        {
            get => _canRemove;
            private set
            {
                if (SetField(ref _canRemove, value)) OnPropertyChanged(nameof(RemoveVisibility));
            }
        }

        public Visibility RemoveVisibility => CanRemove ? Visibility.Visible : Visibility.Collapsed;

        public void SetMetadata(int index, bool canRemove)
        {
            Placeholder = $"Option {index + 1}";
            CanRemove = canRemove;
        }
    }

    private void AddOption()
    {
        if (_options.Count >= MaxOptions) return;
        _options.Add(new PollOptionInput());
        RefreshOptionMetadata();
    }

    private void RefreshOptionMetadata()
    {
        for (var i = 0; i < _options.Count; i++)
        {
            _options[i].SetMetadata(i, i >= MinOptions);
        }
        AddOptionButton.IsEnabled = _options.Count < MaxOptions;
        UpdateValidationState();
    }

    private void OnAddOptionClick(object sender, RoutedEventArgs e) => AddOption();

    private void OnRemoveOptionClick(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement element && element.DataContext is PollOptionInput input && _options.Count > MinOptions)
        {
            _options.Remove(input);
            RefreshOptionMetadata();
        }
    }

    private void OnQuestionChanged(object sender, TextChangedEventArgs e) => UpdateValidationState();

    private void OnOptionTextChanged(object sender, TextChangedEventArgs e)
    {
        if (sender is TextBox box && box.DataContext is PollOptionInput input)
        {
            input.Text = box.Text;
        }
        UpdateValidationState();
    }

    private bool TryGetValidPoll(out string question, out List<string> options, out string error)
    {
        question = QuestionBox.Text.Trim();
        options = _options.Select(o => o.Text.Trim()).Where(o => o.Length > 0).ToList();

        if (string.IsNullOrWhiteSpace(question))
        {
            error = "Enter a poll question.";
            return false;
        }
        if (options.Count < MinOptions)
        {
            error = "Enter at least two poll options.";
            return false;
        }

        error = "";
        return true;
    }

    private void UpdateValidationState()
    {
        var valid = TryGetValidPoll(out _, out _, out var error);
        IsPrimaryButtonEnabled = valid;

        var hasInput = !string.IsNullOrWhiteSpace(QuestionBox.Text)
            || _options.Any(o => !string.IsNullOrWhiteSpace(o.Text))
            || _options.Count > MinOptions;
        ErrorText.Text = valid ? "" : error;
        ErrorText.Visibility = !valid && hasInput ? Visibility.Visible : Visibility.Collapsed;
    }

    private void OnPrimaryClick(ContentDialog sender, ContentDialogButtonClickEventArgs args)
    {
        if (!TryGetValidPoll(out var question, out var options, out var error))
        {
            ErrorText.Text = error;
            ErrorText.Visibility = Visibility.Visible;
            args.Cancel = true;
            return;
        }

        _state.CreatePoll(_chatId, question, options, AllowMultipleBox.IsChecked == true);
    }
}

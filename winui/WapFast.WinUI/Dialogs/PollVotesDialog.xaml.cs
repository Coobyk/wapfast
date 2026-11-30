using System.Collections.ObjectModel;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using WapFast.WinUI.Models;

namespace WapFast.WinUI.Dialogs;

public sealed partial class PollVotesDialog : ContentDialog
{
    private readonly ObservableCollection<PollOptionVotesRow> _rows = new();

    public PollVotesDialog(MessageItemVm message)
    {
        InitializeComponent();

        var data = message.Data;
        QuestionText.Text = !string.IsNullOrWhiteSpace(data.PollQuestion)
            ? data.PollQuestion
            : (!string.IsNullOrWhiteSpace(data.Text) ? data.Text : "Poll");
        IncompleteBanner.IsOpen = data.PollIncomplete;

        var options = data.PollOptions ?? new List<PollOptionDto>();
        var totalVotes = Math.Max(0, options.Sum(o => o.Votes));
        foreach (var option in options.OrderBy(o => o.Index))
        {
            _rows.Add(new PollOptionVotesRow(option, totalVotes));
        }

        OptionsList.ItemsSource = _rows;
        EmptyText.Visibility = _rows.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    public sealed class PollOptionVotesRow
    {
        public PollOptionVotesRow(PollOptionDto option, int totalVotes)
        {
            Label = option.Label;
            Votes = option.Votes;
            Percent = totalVotes > 0 ? option.Votes * 100.0 / totalVotes : 0;
            VoterRows = option.Voters
                .OrderByDescending(v => v.Timestamp)
                .Select(v => new PollVoterRow(v))
                .ToList();
        }

        public string Label { get; }
        public int Votes { get; }
        public double Percent { get; }
        public List<PollVoterRow> VoterRows { get; }
        public string VoteCountText => Votes == 1 ? "1 vote" : $"{Votes} votes";
        public string PercentText => $"{Percent:0.#}%";
        public Visibility VotersVisibility => VoterRows.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        public Visibility NoVotesVisibility => VoterRows.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    public sealed class PollVoterRow
    {
        public PollVoterRow(PollVoterDto voter)
        {
            Name = voter.Name;
            TimestampText = FormatTimestamp(voter.Timestamp);
        }

        public string Name { get; }
        public string TimestampText { get; }

        private static string FormatTimestamp(long unixSeconds)
        {
            if (unixSeconds <= 0) return "Time unknown";
            return DateTimeOffset.FromUnixTimeSeconds(unixSeconds).LocalDateTime.ToString("MMM d, HH:mm");
        }
    }
}

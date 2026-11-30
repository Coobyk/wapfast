using System.Globalization;
using System.Text.RegularExpressions;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using WapFast.WinUI.State;

namespace WapFast.WinUI.Dialogs;

public sealed partial class LocationDialog : ContentDialog
{
    private static readonly Regex DirectPairRegex = new(
        @"^\s*(-?\d+(?:\.\d+)?)\s*,\s*(-?\d+(?:\.\d+)?)\s*$",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex QueryPairRegex = new(
        @"[?&](?:q|query|ll|center)=\s*(-?\d+(?:\.\d+)?)\s*,\s*(-?\d+(?:\.\d+)?)",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex AtPairRegex = new(
        @"@\s*(-?\d+(?:\.\d+)?)\s*,\s*(-?\d+(?:\.\d+)?)",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex BangPairRegex = new(
        @"!3d\s*(-?\d+(?:\.\d+)?)\s*!4d\s*(-?\d+(?:\.\d+)?)",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private readonly AppState _state;
    private readonly string _chatId;
    private bool _updatingCoordinates;

    public LocationDialog(AppState state, string chatId)
    {
        _state = state;
        _chatId = chatId;
        InitializeComponent();
        ValidateCoordinates();
    }

    private void OnCoordinateTextChanged(object sender, TextChangedEventArgs e)
    {
        if (!_updatingCoordinates && ReferenceEquals(sender, LatitudeBox))
        {
            var pasted = LatitudeBox.Text;
            var looksLikePairOrUrl = pasted.Contains(',')
                || pasted.Contains("google.", StringComparison.OrdinalIgnoreCase)
                || pasted.Contains("maps.app.goo.gl", StringComparison.OrdinalIgnoreCase);
            if (looksLikePairOrUrl && TryExtractCoordinates(pasted, out var lat, out var lon))
            {
                _updatingCoordinates = true;
                LatitudeBox.Text = lat.ToString("0.######", CultureInfo.InvariantCulture);
                LongitudeBox.Text = lon.ToString("0.######", CultureInfo.InvariantCulture);
                _updatingCoordinates = false;
            }
        }

        ValidateCoordinates();
    }

    private bool ValidateCoordinates()
    {
        var latText = LatitudeBox.Text.Trim();
        var lonText = LongitudeBox.Text.Trim();
        var hasInput = latText.Length > 0 || lonText.Length > 0;
        string? error = null;
        var valid = false;

        if (latText.Length == 0 || lonText.Length == 0)
        {
            error = "Enter both latitude and longitude.";
        }
        else if (!TryParseNumber(latText, out var lat) || lat < -90 || lat > 90)
        {
            error = "Latitude must be a number between -90 and 90.";
        }
        else if (!TryParseNumber(lonText, out var lon) || lon < -180 || lon > 180)
        {
            error = "Longitude must be a number between -180 and 180.";
        }
        else
        {
            valid = true;
        }

        IsPrimaryButtonEnabled = valid;
        ErrorText.Text = error ?? "";
        ErrorText.Visibility = !valid && hasInput ? Visibility.Visible : Visibility.Collapsed;
        return valid;
    }

    private void OnPrimaryClick(ContentDialog sender, ContentDialogButtonClickEventArgs args)
    {
        if (!ValidateCoordinates()
            || !TryParseNumber(LatitudeBox.Text.Trim(), out var lat)
            || !TryParseNumber(LongitudeBox.Text.Trim(), out var lon))
        {
            ErrorText.Visibility = Visibility.Visible;
            args.Cancel = true;
            return;
        }

        _state.SendLocation(_chatId, lat, lon);
    }

    private static bool TryParseNumber(string text, out double value)
    {
        return double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out value)
            || double.TryParse(text, NumberStyles.Float, CultureInfo.CurrentCulture, out value);
    }

    private static bool TryExtractCoordinates(string input, out double lat, out double lon)
    {
        lat = 0;
        lon = 0;
        if (string.IsNullOrWhiteSpace(input)) return false;

        var decoded = DecodeUrl(input.Trim());
        if (TryReadPair(DirectPairRegex.Match(decoded), out lat, out lon)
            || TryReadPair(QueryPairRegex.Match(decoded), out lat, out lon)
            || TryReadPair(AtPairRegex.Match(decoded), out lat, out lon)
            || TryReadPair(BangPairRegex.Match(decoded), out lat, out lon))
        {
            return lat is >= -90 and <= 90 && lon is >= -180 and <= 180;
        }
        return false;
    }

    private static string DecodeUrl(string input)
    {
        try
        {
            return Uri.UnescapeDataString(input);
        }
        catch (UriFormatException)
        {
            return input;
        }
    }

    private static bool TryReadPair(Match match, out double lat, out double lon)
    {
        lat = 0;
        lon = 0;
        return match.Success
            && double.TryParse(match.Groups[1].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out lat)
            && double.TryParse(match.Groups[2].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out lon);
    }
}

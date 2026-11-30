using System.Collections.ObjectModel;
using System.Collections.Specialized;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using WapFast.WinUI.Models;
using WapFast.WinUI.State;

namespace WapFast.WinUI.Dialogs;

public sealed partial class NewChatDialog : ContentDialog
{
    private readonly AppState _state;
    private readonly ObservableCollection<ContactDto> _visibleContacts = new();
    private readonly List<ContactSelectionRow> _groupRows = new();
    private readonly ObservableCollection<ContactSelectionRow> _visibleGroupRows = new();

    public NewChatDialog(AppState state)
    {
        _state = state;
        InitializeComponent();

        ChatContactsList.ItemsSource = _visibleContacts;
        GroupContactsList.ItemsSource = _visibleGroupRows;
        ReloadContacts();

        _state.Contacts.CollectionChanged += OnContactsChanged;
        Closed += OnDialogClosed;
    }

    public sealed class ContactSelectionRow : ObservableObject
    {
        private bool _isSelected;

        public ContactSelectionRow(ContactDto contact) => Contact = contact;

        public ContactDto Contact { get; }
        public string Id => Contact.Id;
        public string Name => Contact.Name;
        public string? Phone => Contact.Phone;
        public string? AvatarPath => Contact.AvatarPath;

        public bool IsSelected
        {
            get => _isSelected;
            set => SetField(ref _isSelected, value);
        }
    }

    private void OnContactsChanged(object? sender, NotifyCollectionChangedEventArgs e) => ReloadContacts();

    private void ReloadContacts()
    {
        var selectedIds = _groupRows.Where(r => r.IsSelected).Select(r => r.Id).ToHashSet();
        var contacts = _state.Contacts.OrderBy(c => c.Name, StringComparer.CurrentCultureIgnoreCase).ToList();

        _groupRows.Clear();
        foreach (var contact in contacts)
        {
            _groupRows.Add(new ContactSelectionRow(contact) { IsSelected = selectedIds.Contains(contact.Id) });
        }

        ApplyContactFilter();
        ApplyGroupContactFilter();
    }

    private void ApplyContactFilter()
    {
        var query = ContactSearchBox.Text?.Trim() ?? "";
        _visibleContacts.Clear();
        foreach (var contact in _groupRows.Select(r => r.Contact))
        {
            if (Matches(contact, query)) _visibleContacts.Add(contact);
        }
        NoChatContactsText.Visibility = _visibleContacts.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void ApplyGroupContactFilter()
    {
        var query = GroupContactSearchBox.Text?.Trim() ?? "";
        _visibleGroupRows.Clear();
        foreach (var row in _groupRows)
        {
            if (Matches(row.Contact, query)) _visibleGroupRows.Add(row);
        }
        NoGroupContactsText.Visibility = _visibleGroupRows.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private static bool Matches(ContactDto contact, string query)
    {
        if (string.IsNullOrWhiteSpace(query)) return true;
        return contact.Name.Contains(query, StringComparison.OrdinalIgnoreCase)
            || (contact.Phone?.Contains(query, StringComparison.OrdinalIgnoreCase) ?? false)
            || (contact.About?.Contains(query, StringComparison.OrdinalIgnoreCase) ?? false);
    }

    private void OnContactSearchChanged(object sender, TextChangedEventArgs e) => ApplyContactFilter();

    private void OnGroupContactSearchChanged(object sender, TextChangedEventArgs e) => ApplyGroupContactFilter();

    private void OnNewChatTabClick(object sender, RoutedEventArgs e) => ShowNewChatTab();

    private void OnNewGroupTabClick(object sender, RoutedEventArgs e) => ShowNewGroupTab();

    private void ShowNewChatTab()
    {
        NewChatTabButton.IsChecked = true;
        NewGroupTabButton.IsChecked = false;
        NewChatPanel.Visibility = Visibility.Visible;
        NewGroupPanel.Visibility = Visibility.Collapsed;
        PrimaryButtonText = "Start chat";
        HideError();
    }

    private void ShowNewGroupTab()
    {
        NewChatTabButton.IsChecked = false;
        NewGroupTabButton.IsChecked = true;
        NewChatPanel.Visibility = Visibility.Collapsed;
        NewGroupPanel.Visibility = Visibility.Visible;
        PrimaryButtonText = "Create group";
        HideError();
    }

    private void OnChatContactClick(object sender, ItemClickEventArgs e)
    {
        if (e.ClickedItem is not ContactDto contact) return;

        var existingChat = FindExistingChat(contact);
        if (existingChat is not null)
        {
            _state.SelectChat(existingChat.Id);
        }
        else
        {
            _state.StartNewChat(PhoneOrContactId(contact), contact.Name);
        }
        Hide();
    }

    private ChatItemVm? FindExistingChat(ContactDto contact)
    {
        var contactDigits = Digits(contact.Phone ?? contact.Id);
        return _state.AllChats.FirstOrDefault(chat =>
            string.Equals(chat.Id, contact.Id, StringComparison.OrdinalIgnoreCase)
            || (contactDigits.Length > 0 && Digits(chat.Id).StartsWith(contactDigits, StringComparison.Ordinal))
            || (contactDigits.Length > 0 && Digits(chat.Data.Phone) == contactDigits));
    }

    private static string PhoneOrContactId(ContactDto contact)
    {
        if (!string.IsNullOrWhiteSpace(contact.Phone)) return contact.Phone.Trim();
        var id = contact.Id.Trim();
        var at = id.IndexOf('@');
        return at > 0 ? id[..at] : id;
    }

    private static string Digits(string? value)
        => string.IsNullOrEmpty(value) ? "" : new string(value.Where(char.IsDigit).ToArray());

    private void OnPrimaryClick(ContentDialog sender, ContentDialogButtonClickEventArgs args)
    {
        if (NewChatPanel.Visibility == Visibility.Visible)
        {
            var phone = PhoneBox.Text.Trim();
            if (string.IsNullOrWhiteSpace(phone))
            {
                ShowError("Enter a phone number or choose an existing contact.");
                args.Cancel = true;
                return;
            }

            var name = string.IsNullOrWhiteSpace(ContactNameBox.Text) ? null : ContactNameBox.Text.Trim();
            _state.StartNewChat(phone, name);
            return;
        }

        var subject = GroupSubjectBox.Text.Trim();
        if (string.IsNullOrWhiteSpace(subject))
        {
            ShowError("Enter a group subject.");
            args.Cancel = true;
            return;
        }

        var selectedIds = _groupRows.Where(r => r.IsSelected).Select(r => r.Id).ToList();
        if (selectedIds.Count == 0)
        {
            ShowError("Select at least one contact for the group.");
            args.Cancel = true;
            return;
        }

        _state.CreateGroup(subject, selectedIds);
    }

    private void ShowError(string message)
    {
        ErrorText.Text = message;
        ErrorText.Visibility = Visibility.Visible;
    }

    private void HideError()
    {
        ErrorText.Text = "";
        ErrorText.Visibility = Visibility.Collapsed;
    }

    private void OnDialogClosed(ContentDialog sender, ContentDialogClosedEventArgs args)
    {
        Closed -= OnDialogClosed;
        _state.Contacts.CollectionChanged -= OnContactsChanged;
    }
}

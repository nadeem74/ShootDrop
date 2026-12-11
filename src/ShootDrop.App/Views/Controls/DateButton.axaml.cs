using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;

namespace ShootDrop.App.Views.Controls;

public partial class DateButton : UserControl
{
    public static readonly StyledProperty<DateTime?> SelectedDateProperty =
        AvaloniaProperty.Register<DateButton, DateTime?>(nameof(SelectedDate), defaultBindingMode: BindingMode.TwoWay);

    public static readonly StyledProperty<string> PlaceholderProperty =
        AvaloniaProperty.Register<DateButton, string>(nameof(Placeholder), "Pick a day");

    /// <summary>Shown when no date is chosen, and offered by "Clear" (e.g. "same day").</summary>
    public string Placeholder
    {
        get => GetValue(PlaceholderProperty);
        set => SetValue(PlaceholderProperty, value);
    }

    public DateTime? SelectedDate
    {
        get => GetValue(SelectedDateProperty);
        set => SetValue(SelectedDateProperty, value);
    }

    /// <summary>Show "Clear" in the calendar (for optional dates like the end of a range).</summary>
    public bool CanClear { get; set; }

    private bool _syncing;
    private bool _picked;

    public DateButton()
    {
        InitializeComponent();
        Trigger.Click += (_, _) =>
        {
            if (CalendarPanel.IsVisible) { Close(); return; }
            ClearButton.IsVisible = CanClear;
            _syncing = true;
            Picker.SelectedDate = SelectedDate;
            Picker.DisplayDate = SelectedDate ?? DateTime.Today;
            _syncing = false;
            CalendarPanel.IsVisible = true;
        };
        // A day is selected when the mouse goes down; close only when it comes up again, so the release
        // doesn't land on whatever moves under the pointer once the calendar folds away.
        Picker.SelectedDatesChanged += (_, _) =>
        {
            if (_syncing || Picker.SelectedDate is null) return;
            SelectedDate = Picker.SelectedDate;
            _picked = true;
        };
        Picker.AddHandler(PointerReleasedEvent, (_, _) =>
        {
            if (_picked) Dispatcher.UIThread.Post(Close);
        }, RoutingStrategies.Tunnel | RoutingStrategies.Bubble, handledEventsToo: true);
        Picker.KeyDown += (_, e) =>
        {
            if (e.Key == Key.Enter && _picked) Close();
            if (e.Key == Key.Escape) Close();
        };
        TodayButton.Click += (_, _) => { SelectedDate = DateTime.Today; Close(); };
        ClearButton.Click += (_, _) => { SelectedDate = null; Close(); };
        CloseButton.Click += (_, _) => Close();
        Refresh();
    }

    private void Close()
    {
        _picked = false;
        CalendarPanel.IsVisible = false;
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == SelectedDateProperty || change.Property == PlaceholderProperty) Refresh();
    }

    private void Refresh()
    {
        if (Label is null) return;
        Label.Text = SelectedDate is { } d ? d.ToString("ddd d MMM yyyy", CultureInfo.CurrentCulture) : Placeholder;
        // Grey placeholder; a chosen date uses the normal text colour (ClearValue, not null: null makes it invisible).
        if (SelectedDate is null) Label.Foreground = new Avalonia.Media.SolidColorBrush(Avalonia.Media.Color.Parse("#8A8C93"));
        else Label.ClearValue(TextBlock.ForegroundProperty);
    }
}

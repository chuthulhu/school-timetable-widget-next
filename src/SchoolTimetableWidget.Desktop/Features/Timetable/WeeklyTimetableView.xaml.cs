using System.Windows.Media;
using SchoolTimetableWidget.Desktop.Features.DisplaySettings;
using SchoolTimetableWidget.Desktop.Features.PeriodScheduleEditing;
using SchoolTimetableWidget.Desktop.Features.DateOverrides;
using SchoolTimetableWidget.Desktop.Features.Vacations;
using System.Windows.Input;
using SchoolTimetableWidget.Core.Features.TimetableImport;
using SchoolTimetableWidget.Desktop.Features.TimetableImport;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using SchoolTimetableWidget.Desktop.Infrastructure.Windows;
using SchoolTimetableWidget.Desktop.Features.WidgetMenu;

namespace SchoolTimetableWidget.Desktop.Features.Timetable;

public partial class WeeklyTimetableView : UserControl
{
    private TableAppearance _appearance = TableAppearance.Default;
    private DisplayColors _palette = DisplayColors.Default;
    private FontLibrary _fonts = FontLibrary.LocalOnly;
    public TableAppearance Appearance
    {
        get => _appearance;
        set { value.Validate(); _appearance = value; ConfigureAppearance(); }
    }
    public DisplayColors Palette
    {
        get => _palette;
        set { ArgumentNullException.ThrowIfNull(value); _palette = value; ConfigureAppearance(); }
    }
    public FontLibrary Fonts
    {
        get => _fonts;
        set
        {
            WeakEventManager<FontLibrary, EventArgs>.RemoveHandler(_fonts, nameof(FontLibrary.Changed), FontsChanged);
            _fonts = value;
            WeakEventManager<FontLibrary, EventArgs>.AddHandler(_fonts, nameof(FontLibrary.Changed), FontsChanged);
            ConfigureAppearance();
        }
    }
    public WeeklyTimetableView()
    {
        InitializeComponent();
        // One menu instance also opens from the clock area (ADR 0033), so items target this view
        // instead of the placement target. Window-level commands bubble from here to MainWindow.
        WidgetContextMenu.SetCommandTargets(ContextMenu, this);
        ConfigureAppearance();
    }
    private void FontsChanged(object? sender, EventArgs e) => ConfigureAppearance();
    private void ConfigureAppearance()
    {
        Resources["TableHeaderBrush"] = Brush(Palette.HeaderBackground, Appearance.HeaderOpacity);
        Resources["TableTodayHeaderBrush"] = Brush(Palette.TodayHeaderBackground, Appearance.HeaderOpacity);
        Resources["TableCellBrush"] = Brush(Palette.CellBackground, Appearance.CellOpacity);
        Resources["TableCurrentBrush"] = Brush(Palette.CurrentBackground, Appearance.CurrentOpacity);
        Resources["TableBorderBrush"] = Brush(Palette.Border, Appearance.BorderOpacity);
        // Text is always opaque; only background and border brushes take opacity.
        Resources["TableHeaderTextBrush"] = Brush(Palette.HeaderText, 1);
        Resources["TableCellTextBrush"] = Brush(Palette.CellText, 1);
        SetType("TableHeader", Appearance.Header);
        SetType("TableCell", Appearance.Cell);
        if (Window.GetWindow(this) is { IsLoaded: true } window) WindowContentMinimum.Refresh(window);
    }
    private void SetType(string prefix, ElementTypography typography)
    {
        Resources[prefix + "Font"] = Fonts.Resolve(typography.Font);
        Resources[prefix + "Size"] = typography.Size;
        Resources[prefix + "Weight"] = SystemFontCatalog.Weight(typography.Weight);
        Resources[prefix + "Style"] = SystemFontCatalog.Style(typography.Style);
    }
    private static SolidColorBrush Brush(RgbColor color, double opacity)
    {
        var brush = new SolidColorBrush(Color.FromRgb(color.R, color.G, color.B)) { Opacity = opacity };
        brush.Freeze();
        return brush;
    }

    public TimetableImportActions ImportActions { get; set; } = new(new WindowsSpreadsheetClipboard());

    public DateOverrideEditor? DateEditor { get; set; }
    public RuntimeVacations? Vacations { get; set; }
    public Func<DateOnly?>? GetCurrentDate { get; set; }
    private LunchPresentationOption? _lunchOption;
    public LunchPresentationOption? LunchOption
    {
        get => _lunchOption;
        set
        {
            _lunchOption = value;
            if (value is null) BindingOperations.ClearBinding(LunchMenuItem, MenuItem.IsCheckedProperty);
            else LunchMenuItem.SetBinding(MenuItem.IsCheckedProperty,
                new Binding(nameof(LunchPresentationOption.Enabled)) { Source = value, Mode = BindingMode.OneWay });
        }
    }

    private void DateOverride_CanExecute(object sender, CanExecuteRoutedEventArgs e)
    { e.CanExecute = IsEnabled && DateEditor is not null && GetCurrentDate?.Invoke() is not null; e.Handled = true; }
    private void DateOverride_Executed(object sender, ExecutedRoutedEventArgs e)
    {
        e.Handled = true;
        if (DateEditor is not null && GetCurrentDate?.Invoke() is { } date && Window.GetWindow(this) is { IsVisible: true } owner)
            new DateOverrideEditorWindow(DateEditor, date) { Owner = owner }.ShowDialog();
    }
    private void Vacation_CanExecute(object sender, CanExecuteRoutedEventArgs e)
    {
        e.CanExecute = IsEnabled && Vacations is not null && DataContext is WeeklyTimetableViewModel &&
            GetCurrentDate?.Invoke() is not null;
        e.Handled = true;
    }
    private void Vacation_Executed(object sender, ExecutedRoutedEventArgs e)
    {
        e.Handled = true;
        if (Vacations is not null && DataContext is WeeklyTimetableViewModel model &&
            GetCurrentDate is { } today && Window.GetWindow(this) is { IsVisible: true } owner)
        {
            var session = new VacationEditSession(Vacations, model.CommittedTimetable, () => today()!.Value);
            new VacationEditorWindow(session) { Owner = owner }.ShowDialog();
        }
    }
    private void Lunch_CanExecute(object sender, CanExecuteRoutedEventArgs e)
    { e.CanExecute = IsEnabled && LunchOption is not null; e.Handled = true; }
    private void Lunch_Executed(object sender, ExecutedRoutedEventArgs e)
    {
        e.Handled = true;
        if (LunchOption is not null)
        {
            LunchOption.Enabled = !LunchOption.Enabled;
            if (LunchOption.ErrorText.Length != 0 && Window.GetWindow(this) is { IsVisible: true } owner)
                MessageBox.Show(owner, LunchOption.ErrorText, "저장 불가", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    public PeriodScheduleEditor? ScheduleEditor { get; set; }

    private void PeriodSchedule_CanExecute(object sender, CanExecuteRoutedEventArgs e)
    {
        e.CanExecute = IsEnabled && ScheduleEditor is not null;
        e.Handled = true;
    }
    private void PeriodSchedule_Executed(object sender, ExecutedRoutedEventArgs e)
    {
        e.Handled = true;
        if (Window.GetWindow(this) is { IsVisible: true } owner) ScheduleEditor?.ShowEditor(owner);
    }
    private void Import_CanExecute(object sender, CanExecuteRoutedEventArgs e)
    {
        e.CanExecute = IsEnabled && DataContext is WeeklyTimetableViewModel { Editor.ActiveSession: null };
        e.Handled = true;
    }
    private void SchoolImport_Executed(object sender, ExecutedRoutedEventArgs e) => OpenImport(TimetableImportMode.School, e);
    private void CanonicalImport_Executed(object sender, ExecutedRoutedEventArgs e) => OpenImport(TimetableImportMode.Canonical, e);
    private void OpenImport(TimetableImportMode mode, ExecutedRoutedEventArgs e)
    {
        e.Handled = true;
        if (DataContext is WeeklyTimetableViewModel model && Window.GetWindow(this) is { IsVisible: true } owner)
            ImportActions.ShowImport(owner, model, mode);
    }
    private void CopyTemplate_CanExecute(object sender, CanExecuteRoutedEventArgs e)
    {
        e.CanExecute = IsEnabled && DataContext is WeeklyTimetableViewModel;
        e.Handled = true;
    }
    private void CopyTemplate_Executed(object sender, ExecutedRoutedEventArgs e)
    {
        e.Handled = true;
        var message = ImportActions.CopyTemplate(((WeeklyTimetableViewModel)DataContext).VisiblePeriodCount);
        if (Window.GetWindow(this) is { IsVisible: true } owner)
            MessageBox.Show(owner, message, "표준 양식 복사", MessageBoxButton.OK, MessageBoxImage.Information);
    }

    private void Cell_EditRequested(object sender, RoutedEventArgs e)
    {
        if (sender is not TimetableCellControl { DataContext: TimetableCellViewModel cell } control ||
            DataContext is not WeeklyTimetableViewModel model ||
            Window.GetWindow(this) is not { IsVisible: true } owner) return;
        e.Handled = true;
        if (model.Editor.ActiveSession is not null) return;
        if (model.Editor.GetEditBlock(cell) is { } block)
        {
            MessageBox.Show(owner, block, "시간표 셀 편집", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        var session = model.Editor.BeginEdit(cell);
        try
        {
            var dialog = new CellEditorWindow(session) { Owner = owner };
            dialog.ShowDialog();
        }
        finally
        {
            session.Cancel();
            if (session.IsApplied) WindowContentMinimum.Refresh(owner);
            control.Focus();
        }
    }
}

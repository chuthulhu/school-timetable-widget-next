using System.Windows;

namespace SchoolTimetableWidget.Desktop.Features.Vacations;

public partial class VacationEditorWindow : Window
{
    private readonly VacationEditSession _session;

    public VacationEditorWindow(VacationEditSession session)
    {
        _session = session;
        InitializeComponent();
        DataContext = session;
    }

    private void Add_Click(object sender, RoutedEventArgs e)
    {
        _session.Add();
        PeriodList.ScrollIntoView(_session.Selected);
    }
    private void Delete_Click(object sender, RoutedEventArgs e) => _session.DeleteSelected();
    private void Copy_Click(object sender, RoutedEventArgs e) => _session.CopyBase();
    private void AddLesson_Click(object sender, RoutedEventArgs e)
    {
        _session.Selected!.AddLesson();
        AddLessonButton.BringIntoView();
    }
    private void DeleteLesson_Click(object sender, RoutedEventArgs e) =>
        _session.Selected!.Lessons.Remove((VacationLessonDraft)((FrameworkElement)sender).DataContext);
    private void Apply_Click(object sender, RoutedEventArgs e) { if (_session.TryApply()) Close(); }
    private void Cancel_Click(object sender, RoutedEventArgs e) => Close();
    protected override void OnClosed(EventArgs e) { _session.Cancel(); base.OnClosed(e); }
}

using System.Windows.Input;

namespace SchoolTimetableWidget.Desktop.Features.Vacations;

public static class VacationCommands
{
    public static RoutedUICommand Edit { get; } = new("방학 기간 설정", nameof(Edit), typeof(VacationCommands));
}

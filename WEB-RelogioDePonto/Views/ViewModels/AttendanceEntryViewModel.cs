using WEB_RelogioDePonto.Models;

namespace WEB_RelogioDePonto.ViewModels
{
    public class AttendanceEntryViewModel
    {
        public TimeClockEntry Entry { get; set; } = new TimeClockEntry();
        public AttendanceReview Review { get; set; } = new AttendanceReview
        {
            Status = ApprovalStatus.Pending,
            ManagerNotes = ""
        };
    }
}
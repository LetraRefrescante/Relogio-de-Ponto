using System.ComponentModel.DataAnnotations;

namespace WEB_RelogioDePonto.Models
{
    public enum ApprovalStatus
    {
        Pending,
        Approved,
        Rejected
    }

    public class AttendanceReview
    {
        public int Id { get; set; }
        public int TimeClockEntryId { get; set; }
        public TimeClockEntry? TimeClockEntry { get; set; }
        public int OrganizationId { get; set; }
        public ApprovalStatus Status { get; set; } = ApprovalStatus.Pending;

        [Display(Name = "Notas do Gestor")]
        public string? ManagerNotes { get; set; }
        public string? ValidatedByUserId { get; set; }
        public DateTimeOffset? ValidatedAt { get; set; }
    }
}
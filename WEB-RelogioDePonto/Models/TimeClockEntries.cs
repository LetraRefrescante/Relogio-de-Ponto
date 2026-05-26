using Microsoft.AspNetCore.Identity;

namespace WEB_RelogioDePonto.Models
{
    public enum EntryType { ClockIn, ClockOut, StartBreak, EndBreak }
    public enum Source { Web, Mobile, Backoffice, Manual }

    public class TimeClockEntry
    {
        public int Id { get; set; }
        public int OrganizationId { get; set; }
        public Organization? Organization { get; set; }
        public int EmployeeId { get; set; }
        public Employee? Employee { get; set; }
        public int? WorkLocationId { get; set; }
        public WorkLocation? WorkLocation { get; set; }
        public EntryType EntryType { get; set; }
        public DateTimeOffset EntryDateTime { get; set; } = DateTimeOffset.UtcNow;
        public double? Latitude { get; set; }
        public double? Longitude { get; set; }
        public double DistanceMeters { get; set; }
        public bool IsLocationValid { get; set; }
        public string IpAddress { get; set; } = string.Empty;
        public string UserAgent { get; set; } = string.Empty;
        public string Notes { get; set; } = string.Empty;
        public Source Source { get; set; }
        public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
        public string? CreatedByUserId { get; set; }
        public IdentityUser? CreatedByUser { get; set; }
        public virtual AttendanceReview? Review { get; set; }
        public int? BaseShiftId { get; set; }
        public BaseShift? BaseShift { get; set; }
        public int DeviationMinutes { get; set; } // Negativo = cedo, Positivo = atrasado
        public bool IsCompliant { get; set; } = true;
    }
}
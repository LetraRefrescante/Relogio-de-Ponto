using System;
using System.ComponentModel.DataAnnotations;

namespace WEB_RelogioDePonto.Models
{
    public enum ApprovalStatus
    {
        Pending = 0,
        Approved = 1,
        Rejected = 2
    }

    public class TimeOff
    {
        public int Id { get; set; }
        public int EmployeeId { get; set; }
        public Employee? Employee { get; set; }

        [DataType(DataType.Date)]
        public DateTime StartDate { get; set; }

        [DataType(DataType.Date)]
        public DateTime EndDate { get; set; }
        public string? Reason { get; set; }
        public ApprovalStatus Status { get; set; } = ApprovalStatus.Pending;
        public string? ManagerNotes { get; set; }
        public int OrganizationId { get; set; }
    }
}
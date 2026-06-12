using Microsoft.AspNetCore.Identity;
using System;

namespace WEB_RelogioDePonto.Models
{
    public class Employee
    {
        public int Id { get; set; }
        public int OrganizationId { get; set; }
        public Organization? Organization { get; set; }
        public int? DepartmentId { get; set; }
        public Department? Department { get; set; }
        public string? UserId { get; set; }
        public IdentityUser? User { get; set; }
        public string FullName { get; set; } = string.Empty;
        public string EmployeeNumber { get; set; } = string.Empty;
        public bool IsActive { get; set; } = true;
        public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
        public string? ProfilePicture { get; set; } = "default-profile.png";
    }
}
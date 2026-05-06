namespace WEB_RelogioDePonto.Models
{
    public class EmployeeWorkLocation
    {
        public int Id { get; set; }
        public int EmployeeId { get; set; }
        public Employee? Employee { get; set; }
        public int OrganizationId { get; set; }
        public int WorkLocationId { get; set; }
        public WorkLocation? WorkLocation { get; set; }
        public DateTimeOffset StartDate { get; set; } = DateTimeOffset.UtcNow;
        public DateTimeOffset? EndDate { get; set; } // Pode ser por tempo indefinido
        public bool IsActive { get; set; } = true;
    }
}

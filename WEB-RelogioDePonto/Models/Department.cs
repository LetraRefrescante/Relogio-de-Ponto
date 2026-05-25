namespace WEB_RelogioDePonto.Models
{
    public class Department
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public int OrganizationId { get; set; }
        public Organization? Organization { get; set; }
        public ICollection<Employee> Employees { get; set; } = new List<Employee>();
    }
}
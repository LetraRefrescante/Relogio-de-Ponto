using Microsoft.AspNetCore.Mvc.Rendering;
using System.ComponentModel.DataAnnotations;


namespace WEB_RelogioDePonto.ViewModels
{
    public class EditEmployeeViewModel
    {
        public int Id { get; set; }
        public string FullName { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public string EmployeeNumber { get; set; } = string.Empty;

        [Required(ErrorMessage = "O departamento é obrigatório.")]
        public int DepartmentId { get; set; } // O ID é o que vem do <select>

        public int OrganizationId { get; set; }
        public bool IsActive { get; set; }
        public string SelectedRole { get; set; } = string.Empty;

        public IEnumerable<SelectListItem>? Organizations { get; set; }
        public IEnumerable<SelectListItem>? Roles { get; set; }
        public IEnumerable<SelectListItem>? Departments { get; set; } // A lista terá Text=Nome, Value=ID
    }
}
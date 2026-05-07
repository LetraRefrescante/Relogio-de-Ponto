using Microsoft.AspNetCore.Mvc.Rendering;
using System.ComponentModel.DataAnnotations;

namespace WEB_RelogioDePonto.ViewModels
{
    public class CreateEmployeeViewModel
    {
        [Required(ErrorMessage = "O Email é obrigatório")]
        [EmailAddress]
        public string Email { get; set; }

        [Required]
        [DataType(DataType.Password)]
        public string Password { get; set; }

        [Required]
        public string FullName { get; set; }

        [Required]
        public string EmployeeNumber { get; set; }

        public string Department { get; set; }

        [Required(ErrorMessage = "Selecione uma organização")]
        [Display(Name = "Organização")]
        public int OrganizationId { get; set; }
        public List<SelectListItem>? Organizations { get; set; }

        // Novo campo para a Role
        public string SelectedRole { get; set; } = "Employee";
        public List<SelectListItem>? Roles { get; set; }
    }
}
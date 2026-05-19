using Microsoft.AspNetCore.Mvc.Rendering;
using System.ComponentModel.DataAnnotations;

namespace WEB_RelogioDePonto.ViewModels
{
    public class EditEmployeeViewModel
    {
        public int Id { get; set; }

        [Required(ErrorMessage = "O nome é obrigatório.")]
        [Display(Name = "Nome Completo")]
        public string FullName { get; set; } = string.Empty;

        [Required, EmailAddress]
        public string Email { get; set; } = string.Empty;

        [Required(ErrorMessage = "O número de funcionário é obrigatório.")]
        [Display(Name = "Nº Mecanográfico")]
        public string EmployeeNumber { get; set; } = string.Empty;

        [Display(Name = "Departamento")]
        public string Department { get; set; } = string.Empty;

        [Required(ErrorMessage = "Selecione uma organização.")]
        [Display(Name = "Organização")]
        public int OrganizationId { get; set; }

        [Display(Name = "Conta Ativa?")]
        public bool IsActive { get; set; }

        [Required(ErrorMessage = "Selecione o nível de acesso.")]
        [Display(Name = "Nível de Acesso")]
        public string SelectedRole { get; set; } = string.Empty;

        public IEnumerable<SelectListItem>? Organizations { get; set; }
        public IEnumerable<SelectListItem>? Roles { get; set; }
    }
}
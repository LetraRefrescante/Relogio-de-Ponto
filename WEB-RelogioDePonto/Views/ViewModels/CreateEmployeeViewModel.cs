using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Rendering;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;

namespace WEB_RelogioDePonto.ViewModels
{
    public class CreateEmployeeViewModel
    {
        [Required(ErrorMessage = "O Email é obrigatório")]
        [EmailAddress]
        public string Email { get; set; } = string.Empty;

        [Required(ErrorMessage = "A password é obrigatória")]
        [DataType(DataType.Password)]
        public string Password { get; set; } = string.Empty;

        [Required(ErrorMessage = "O nome é obrigatório")]
        public string FullName { get; set; } = string.Empty;

        [StringLength(50, ErrorMessage = "O número mecanográfico não pode exceder 50 caracteres.")]
        [Required(ErrorMessage = "O número mecanográfico é obrigatório")]
        [Display(Name = "Número Mecanográfico")]
        public string EmployeeNumber { get; set; } = string.Empty;

        [Required(ErrorMessage = "O departamento é obrigatório")]
        [Display(Name = "Departamento")]
        public int? DepartmentId { get; set; }

        [Required(ErrorMessage = "Selecione uma organização")]
        [Display(Name = "Organização")]
        public int OrganizationId { get; set; }
        public List<SelectListItem>? Organizations { get; set; }

        public string SelectedRole { get; set; } = "Employee";
        public List<SelectListItem>? Roles { get; set; }
        public List<SelectListItem>? Departments { get; set; }

        // --- ADICIONADO PARA O UPLOAD DA FOTO ---
        [Display(Name = "Foto de Perfil")]
        public IFormFile? ProfilePictureFile { get; set; }
    }
}
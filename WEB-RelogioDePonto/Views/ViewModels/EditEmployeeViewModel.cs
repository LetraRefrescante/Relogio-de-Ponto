using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Rendering;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;

namespace WEB_RelogioDePonto.ViewModels
{
    public class EditEmployeeViewModel
    {
        public int Id { get; set; }

        [Required]
        [Display(Name = "Nome Completo")]
        public string FullName { get; set; } = string.Empty;

        [Required]
        [EmailAddress(ErrorMessage = "O endereço de e-mail introduzido não é válido.")]
        [Display(Name = "E-mail")]
        public string Email { get; set; } = string.Empty;

        [Required]
        [Display(Name = "Número de Funcionário")]
        public string EmployeeNumber { get; set; } = string.Empty;

        [Required]
        [Display(Name = "Departamento")]
        public int DepartmentId { get; set; }

        public int OrganizationId { get; set; }

        [Display(Name = "Estado (Ativo)")]
        public bool IsActive { get; set; }

        [Display(Name = "Função / Cargo")]
        public string SelectedRole { get; set; } = string.Empty;
        public IEnumerable<SelectListItem>? Organizations { get; set; }
        public IEnumerable<SelectListItem>? Roles { get; set; }
        public IEnumerable<SelectListItem>? Departments { get; set; }

        public string? ExistingProfilePicture { get; set; }

        [Display(Name = "Alterar Foto de Perfil")]
        public IFormFile? ProfilePictureFile { get; set; }
    }
}
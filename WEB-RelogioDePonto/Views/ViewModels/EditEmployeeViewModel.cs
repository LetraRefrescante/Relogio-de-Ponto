using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Rendering;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;

namespace WEB_RelogioDePonto.ViewModels
{
    public class EditEmployeeViewModel
    {
        public int Id { get; set; }

        [Required(ErrorMessage = "O nome é obrigatório")]
        public string FullName { get; set; } = string.Empty;

        [Required(ErrorMessage = "O Email é obrigatório")]
        [EmailAddress]
        public string Email { get; set; } = string.Empty;

        [Required(ErrorMessage = "O número mecanográfico é obrigatório")]
        public string EmployeeNumber { get; set; } = string.Empty;

        [Required(ErrorMessage = "O departamento é obrigatório.")]
        public int DepartmentId { get; set; }

        public int OrganizationId { get; set; }
        public bool IsActive { get; set; }
        public string SelectedRole { get; set; } = string.Empty;

        public IEnumerable<SelectListItem>? Organizations { get; set; }
        public IEnumerable<SelectListItem>? Roles { get; set; }
        public IEnumerable<SelectListItem>? Departments { get; set; }

        // --- ADICIONADOS PARA O UPLOAD DA FOTO ---
        public string? ExistingProfilePicture { get; set; } // Guarda o nome do ficheiro atual para mostrar no ecrã

        [Display(Name = "Alterar Foto de Perfil")]
        public IFormFile? ProfilePictureFile { get; set; } // Recebe o novo ficheiro se houver upload
    }
}
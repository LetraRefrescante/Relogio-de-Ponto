using Microsoft.AspNetCore.Mvc.Rendering;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;

namespace WEB_RelogioDePonto.ViewModels
{
    public class DepartmentViewModel
    {
        public int Id { get; set; }

        [Required]
        [StringLength(100, ErrorMessage = "O nome do departamento não pode ter mais de 100 caracteres.")]
        [Display(Name = "Nome do Departamento")]
        public string Name { get; set; } = string.Empty;

        [Required]
        [Display(Name = "Empresa / Organização")]
        public int OrganizationId { get; set; }

        public List<SelectListItem> Organizations { get; set; } = new();
    }
}
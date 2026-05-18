using Microsoft.AspNetCore.Mvc.Rendering;
using System.ComponentModel.DataAnnotations;

namespace WEB_RelogioDePonto.ViewModels
{
    public class EmployeeWorkLocationViewModel
    {
        public int Id { get; set; }

        [Required(ErrorMessage = "O colaborador é obrigatório.")]
        [Display(Name = "Colaborador")]
        public int EmployeeId { get; set; }

        [Required(ErrorMessage = "O local de trabalho é obrigatório.")]
        [Display(Name = "Local de Trabalho")]
        public int WorkLocationId { get; set; }

        [Required(ErrorMessage = "A organização é obrigatória.")]
        [Display(Name = "Organização")]
        public int OrganizationId { get; set; }

        [Required(ErrorMessage = "A data de início é obrigatória.")]
        [Display(Name = "Data de Início")]
        public DateTime StartDate { get; set; } = DateTime.Today;

        [Display(Name = "Data de Fim")]
        public DateTime? EndDate { get; set; }

        [Display(Name = "Ativo")]
        public bool IsActive { get; set; } = true;

        // Listas para as Dropdowns
        public IEnumerable<SelectListItem> Organizations { get; set; } = new List<SelectListItem>();
        public IEnumerable<SelectListItem> Employees { get; set; } = new List<SelectListItem>();
        public IEnumerable<SelectListItem> WorkLocations { get; set; } = new List<SelectListItem>();
    }
}
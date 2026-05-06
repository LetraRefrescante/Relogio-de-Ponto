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

        [Display(Name = "Data de Criação")]
        public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.Now;
        public IEnumerable<SelectListItem>? Organizations { get; set; }
    }
}
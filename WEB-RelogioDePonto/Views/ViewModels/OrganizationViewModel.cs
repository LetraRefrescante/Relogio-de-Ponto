using System.ComponentModel.DataAnnotations;
using WEB_RelogioDePonto.Attributes;

namespace WEB_RelogioDePonto.ViewModels
{
    public class OrganizationViewModel
    {
        public int Id { get; set; }

        [Required]
        [Display(Name = "Nome da Empresa")]
        public string Name { get; set; } = string.Empty;

        [Required]
        [Nif] // NifAttribute personalizado para validação do NIF
        [Display]
        public string TaxNumber { get; set; } = string.Empty;

        [Required]
        [Display(Name = "Endereço Sede")]
        public string Address { get; set; } = string.Empty;

        [Display(Name = "Estado")]
        public bool IsActive { get; set; } = true;

        [Display(Name = "Data de Registo")]
        public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.Now;
    }
}
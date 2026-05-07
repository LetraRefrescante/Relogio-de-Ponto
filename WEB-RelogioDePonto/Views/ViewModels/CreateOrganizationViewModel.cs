using System.ComponentModel.DataAnnotations;
using WEB_RelogioDePonto.Attributes;

namespace WEB_RelogioDePonto.ViewModels
{
    public class CreateOrganizationViewModel
    {
        public int Id { get; set; }

        [Required(ErrorMessage = "O nome da organização é obrigatório.")]
        [Display(Name = "Nome da Empresa")]
        public string Name { get; set; } = string.Empty;

        [Required(ErrorMessage = "O NIF é obrigatório.")]
        [Nif] // NifAttribute personalizado para validação do NIF
        [Display(Name = "NIF / Tax Number")]
        public string TaxNumber { get; set; } = string.Empty;

        [Required(ErrorMessage = "O endereço é obrigatório.")]
        [Display(Name = "Endereço Sede")]
        public string Address { get; set; } = string.Empty;

        [Display(Name = "Estado")]
        public bool IsActive { get; set; } = true;

        [Display(Name = "Data de Registo")]
        public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.Now;
    }
}
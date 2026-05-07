using System.ComponentModel.DataAnnotations;
using WEB_RelogioDePonto.Attributes;

namespace WEB_RelogioDePonto.ViewModels
{
    public class EditOrganizationViewModel
    {
        public int Id { get; set; }

        [Required(ErrorMessage = "O nome da organização é obrigatório.")]
        [Display(Name = "Nome da Organização")]
        public string Name { get; set; } = string.Empty;

        [Required(ErrorMessage = "O NIF/Tax Number é obrigatório.")]
        [Nif] // NifAttribute personalizado para validação do NIF
        [Display(Name = "NIF")]
        public string TaxNumber { get; set; } = string.Empty;

        [Display(Name = "Endereço")]
        public string Address { get; set; } = string.Empty;

        [Display(Name = "Estado Ativo")]
        public bool IsActive { get; set; }
    }
}
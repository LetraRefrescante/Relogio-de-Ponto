using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.Rendering;
using WEB_RelogioDePonto.Models;

namespace WEB_RelogioDePonto.ViewModels
{
    public class WorkLocationViewModel
    {
        public int Id { get; set; }

        [Required(ErrorMessage = "A organização é obrigatória.")]
        [Display(Name = "Organização")]
        public int OrganizationId { get; set; }

        [Required(ErrorMessage = "O nome do local é obrigatório.")]
        [Display(Name = "Nome do Local")]
        public string Name { get; set; } = string.Empty;

        [Required(ErrorMessage = "O tipo de local é obrigatório.")]
        [Display(Name = "Tipo de Local")]
        public LocationType LocationType { get; set; }

        [Required(ErrorMessage = "O endereço é obrigatório.")]
        [Display(Name = "Morada / Endereço")]
        public string Address { get; set; } = string.Empty;

        [Display(Name = "Latitude (GPS)")]
        public double? Latitude { get; set; }

        [Display(Name = "Longitude (GPS)")]
        public double? Longitude { get; set; }

        [Display(Name = "Ativar Limitação por Raio (Geofence)")]
        public bool RequiresGeofence { get; set; }

        // MUDANÇA AQUI: Adicionado o limite numérico com mensagem traduzida
        [Range(100, 1000, ErrorMessage = "Por favor, introduza um valor entre 100 e 1000 metros.")]
        [Display(Name = "Raio Permitido (Metros)")]
        public double? AllowedRadiusMeters { get; set; }

        [Display(Name = "Estado")]
        public bool IsActive { get; set; } = true;

        public IEnumerable<SelectListItem>? Organizations { get; set; }
    }
}
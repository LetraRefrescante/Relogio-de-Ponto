using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.Rendering;
using WEB_RelogioDePonto.Models;

namespace WEB_RelogioDePonto.ViewModels
{
    public class WorkLocationViewModel
    {
        public int Id { get; set; }

        [Required(ErrorMessage = "O nome do local de trabalho é obrigatório.")]
        [Display(Name = "Nome do Local")]
        public string Name { get; set; } = string.Empty;

        [Display(Name = "Endereço / Morada")]
        public string? Address { get; set; }

        [Display(Name = "Tipo de Localização")]
        public LocationType? LocationType { get; set; }

        [Required(ErrorMessage = "A organização é obrigatória.")]
        [Display(Name = "Organização / Empresa")]
        public int OrganizationId { get; set; }

        [Required(ErrorMessage = "Por favor, selecione um ponto no mapa.")]
        [Display(Name = "Latitude")]
        public double? Latitude { get; set; }

        [Required(ErrorMessage = "Por favor, selecione um ponto no mapa.")]
        [Display(Name = "Longitude")]
        public double? Longitude { get; set; }

        [Display(Name = "Requer Limitação Geográfica (Geofence)")]
        public bool RequiresGeofence { get; set; }

        [Display(Name = "Raio Permitido (Metros)")]
        public int? AllowedRadiusMeters { get; set; }

        [Display(Name = "Estado")]
        public bool IsActive { get; set; }

        public List<SelectListItem> Organizations { get; set; } = new List<SelectListItem>();
    }
}
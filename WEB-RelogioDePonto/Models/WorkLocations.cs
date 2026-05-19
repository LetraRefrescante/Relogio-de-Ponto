using System;
using System.ComponentModel.DataAnnotations;

namespace WEB_RelogioDePonto.Models
{
    public enum LocationType
    {
        [Display(Name = "Escritório")]
        Office,

        [Display(Name = "Loja")]
        Shop,

        [Display(Name = "Fábrica")]
        Factory,

        [Display(Name = "Armazém")]
        Warehouse,

        [Display(Name = "Obra")]
        ConstructionSite,

        [Display(Name = "Cliente")]
        Client,

        [Display(Name = "Trabalho Remoto")]
        DistanceWork,

        [Display(Name = "Outro")]
        Other
    }

    public class WorkLocation
    {
        public int Id { get; set; }
        public int OrganizationId { get; set; }
        public Organization? Organization { get; set; }
        public string Name { get; set; } = string.Empty;
        public LocationType LocationType { get; set; }
        public string Address { get; set; } = string.Empty;
        public double Latitude { get; set; }
        public double Longitude { get; set; }
        public double AllowedRadiusMeters { get; set; } = 300; // Valor padrão
        public bool IsActive { get; set; } = true;
        public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    }
}
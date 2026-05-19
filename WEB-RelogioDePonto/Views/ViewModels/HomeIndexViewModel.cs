using WEB_RelogioDePonto.Models;

namespace WEB_RelogioDePonto.ViewModels
{
    public class HomeIndexViewModel
    {
        public Employee? Employee { get; set; }
        public List<WorkLocation> AllowedLocations { get; set; } = new List<WorkLocation>();

        // Permite saber qual foi o último movimento para bloquear/desbloquear botões
        public EntryType? LastEntryType { get; set; }
    }
}
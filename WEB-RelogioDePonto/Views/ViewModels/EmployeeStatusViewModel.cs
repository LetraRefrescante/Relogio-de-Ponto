using System;

namespace WEB_RelogioDePonto.ViewModels
{
    public class EmployeeStatusViewModel
    {
        public string FullName { get; set; } = string.Empty;
        public bool IsInside { get; set; }
        public string LastAction { get; set; } = "Sem registos";
        public DateTime? LastEntryDate { get; set; }
    }
}
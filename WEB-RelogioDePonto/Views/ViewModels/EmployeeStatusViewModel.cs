using System;
using System.ComponentModel.DataAnnotations;

namespace WEB_RelogioDePonto.ViewModels
{
    public class EmployeeStatusViewModel
    {
        [Display(Name = "Nome do Funcionário")]
        public string FullName { get; set; } = string.Empty;

        [Display(Name = "Estado de Presença")]
        public bool IsInside { get; set; }

        [Display(Name = "Última Ação")]
        public string LastAction { get; set; } = "Sem registos";

        [Display(Name = "Data/Hora do Último Registo")]
        [DisplayFormat(DataFormatString = "{0:dd/MM/yyyy HH:mm}")]
        public DateTime? LastEntryDate { get; set; }
    }
}
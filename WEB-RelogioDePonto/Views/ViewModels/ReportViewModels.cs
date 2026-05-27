using System;
using System.Collections.Generic;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace WEB_RelogioDePonto.ViewModels
{
    public class ReportFilterViewModel
    {
        public int? SelectedEmployeeId { get; set; }
        public int? SelectedOrganizationId { get; set; }
        public int? SelectedWorkLocationId { get; set; }
        public int? SelectedDepartmentId { get; set; }
        public DateTime StartDate { get; set; } = DateTime.Today.AddDays(-30);
        public DateTime EndDate { get; set; } = DateTime.Today;

        public List<SelectListItem> Employees { get; set; } = new();
        public List<SelectListItem> Organizations { get; set; } = new();
        public List<SelectListItem> WorkLocations { get; set; } = new();
        public List<SelectListItem> Departments { get; set; } = new();
        public List<DailyReportRow> DailyReportData { get; set; } = new();
        public List<MonthlyReportSummary> MonthlyReportData { get; set; } = new();
        public List<BreakReportRow> BreakReportData { get; set; } = new();
        public List<IrregularityReportRow> IrregularityReportData { get; set; } = new();
    }

    public class DailyReportRow
    {
        public DateTime Data { get; set; }
        public string EmployeeNumber { get; set; } = string.Empty;
        public string EmployeeName { get; set; } = string.Empty;
        public string DepartmentName { get; set; } = string.Empty;
        public string WorkLocationName { get; set; } = string.Empty;
        public string PrimeiraEntrada { get; set; } = "--:--";
        public string UltimaSaida { get; set; } = "--:--";
        public string HorasTrabalhadas { get; set; } = "00:00";
        public string SaldoDoDia { get; set; } = "00:00";
        public bool IsNegative { get; set; }
        public string Ocorrencia { get; set; } = "Normal"; // Férias, Baixa, Falta, etc.
    }

    public class MonthlyReportSummary
    {
        public string EmployeeNumber { get; set; } = string.Empty;
        public string EmployeeName { get; set; } = string.Empty;
        public string DepartmentName { get; set; } = string.Empty;
        public int DiasTrabalhados { get; set; }
        public int DiasAusente { get; set; } // Faltas + Anomalias
        public string TotalHorasTrabalhadas { get; set; } = "00:00";
        public string SaldoAcumulado { get; set; } = "00:00";
        public bool IsNegative { get; set; }
    }
    public class BreakReportRow
    {
        public DateTime Data { get; set; }
        public string EmployeeName { get; set; } = string.Empty;
        public string InicioPausa { get; set; } = "--:--";
        public string FimPausa { get; set; } = "--:--";
        public string TempoTotalPausa { get; set; } = "00:00";
    }

    public class IrregularityReportRow
    {
        public DateTime Data { get; set; }
        public string EmployeeName { get; set; } = string.Empty;
        public string TipoIrregularidade { get; set; } = string.Empty; // Ex: "Falta Injustificada", "Picagem Ímpar"
        public string Detalhes { get; set; } = string.Empty;
    }
}
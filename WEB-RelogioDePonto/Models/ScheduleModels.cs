using Microsoft.AspNetCore.Mvc.Rendering;
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;

namespace WEB_RelogioDePonto.Models
{
    // 1. O Molde do Turno (Ex: Geral, Piquete, Folga)
    public class BaseShift
    {
        public int Id { get; set; }
        public int OrganizationId { get; set; }
        public Organization? Organization { get; set; }
        public string Name { get; set; } = string.Empty;
        public TimeSpan StartTime { get; set; }
        public TimeSpan EndTime { get; set; }
        public bool IsDayOff { get; set; }
        public TimeSpan GracePeriod { get; set; }
    }
    public enum PeriodType
    {
        [Display(Name = "Normal")]
        Normal = 0,

        [Display(Name = "Folga")]
        Folga = 1,

        [Display(Name = "Férias")]
        Ferias = 2,

        [Display(Name = "Feriado")]
        Feriado = 3,

        [Display(Name = "Ponte")]
        Pontes = 4,

        [Display(Name = "½ Dia")]
        MeioDiaFerias = 5
    }

    public class EmployeeCalendar
    {
        public int Id { get; set; }
        public int OrganizationId { get; set; }
        public Organization? Organization { get; set; }
        public int EmployeeId { get; set; }
        public Employee? Employee { get; set; }
        public DateTime Date { get; set; }
        public int? BaseShiftId { get; set; }
        public BaseShift? BaseShift { get; set; }
        public int? WorkLocationId { get; set; }
        public WorkLocation? WorkLocation { get; set; }
        public PeriodType Period { get; set; } = PeriodType.Normal;
        public string? Description { get; set; }
    }
}

namespace WEB_RelogioDePonto.ViewModels
{
    using WEB_RelogioDePonto.Models;

    public class ScheduleMatrixViewModel
    {
        public int? SelectedLocationId { get; set; }
        public bool OnlyActive { get; set; } = true;
        public int Year { get; set; } = 2026;
        public int Month { get; set; } = 5;
        public List<DateTime> DaysInMonth { get; set; } = new List<DateTime>();
        public List<EmployeeRowViewModel> Rows { get; set; } = new List<EmployeeRowViewModel>();
        public List<BaseShift> AvailableShifts { get; set; } = new List<BaseShift>();
        public int? SelectedOrganizationId { get; set; }
        public int? SelectedDepartmentId { get; set; }
        public List<SelectListItem> Departments { get; set; } = new List<SelectListItem>();
    }

    public class EmployeeRowViewModel
    {
        public int EmployeeId { get; set; }
        public string EmployeeName { get; set; } = string.Empty;
        public string EmployeeNumber { get; set; } = string.Empty;
        public string DepartmentName { get; set; } = "Geral";
        public Dictionary<DateTime, int> DailyShiftIds { get; set; } = new();
        public Dictionary<DateTime, AnomalyType> DailyAnomalies { get; set; } = new();
    }
}
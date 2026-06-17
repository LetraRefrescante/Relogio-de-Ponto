using Microsoft.AspNetCore.Identity;
using System.ComponentModel.DataAnnotations;
using System;

namespace WEB_RelogioDePonto.Models
{

    public enum EntryType
    {
        [Display(Name = "Entrada")]
        ClockIn,

        [Display(Name = "Saída")]
        ClockOut,

        [Display(Name = "Início de Pausa")]
        StartBreak,

        [Display(Name = "Fim de Pausa")]
        EndBreak
    }
    public enum Source
    {
        [Display(Name = "Portal Web")]
        Web,

        [Display(Name = "App Móvel")]
        Mobile,

        [Display(Name = "Backoffice")]
        Backoffice,

        [Display(Name = "Registo Manual")]
        Manual
    }

    public class TimeClockEntry
    {
        public int Id { get; set; }
        public int OrganizationId { get; set; }
        public Organization? Organization { get; set; }
        public int EmployeeId { get; set; }
        public Employee? Employee { get; set; }
        public int? WorkLocationId { get; set; }
        public WorkLocation? WorkLocation { get; set; }
        public EntryType EntryType { get; set; }
        public DateTimeOffset EntryDateTime { get; set; } = DateTimeOffset.UtcNow;
        public double? Latitude { get; set; }
        public double? Longitude { get; set; }
        public double DistanceMeters { get; set; }
        public bool IsLocationValid { get; set; }
        public string IpAddress { get; set; } = string.Empty;
        public string UserAgent { get; set; } = string.Empty;
        public string Notes { get; set; } = string.Empty;
        public string? Remarks { get; set; }
        public Source Source { get; set; }
        public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
        public string? CreatedByUserId { get; set; }
        public IdentityUser? CreatedByUser { get; set; }
        public virtual AttendanceReview? Review { get; set; }
        public int? BaseShiftId { get; set; }
        public BaseShift? BaseShift { get; set; }
        public int DeviationMinutes { get; set; } // Negativo = cedo, Positivo = atrasado
        public bool IsCompliant { get; set; } = true;
    }
}
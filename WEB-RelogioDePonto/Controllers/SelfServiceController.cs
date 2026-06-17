using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using WEB_RelogioDePonto.Data;
using WEB_RelogioDePonto.Models;
using WEB_RelogioDePonto.Services;

namespace WEB_RelogioDePonto.Controllers
{
    [Authorize]
    public class SelfServiceController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly UserManager<IdentityUser> _userManager;
        private readonly TimeZoneInfo _ptZone;
        private readonly AttendanceComplianceService _complianceService;

        private enum PolicyLevel { Permitted, Restricted, Blocked }

        private PolicyLevel GetPolicy(PeriodType period)
        {
            return period switch
            {
                PeriodType.Normal => PolicyLevel.Permitted,
                PeriodType.Pontes => PolicyLevel.Permitted,
                PeriodType.Folga => PolicyLevel.Restricted,
                PeriodType.Feriado => PolicyLevel.Restricted,
                PeriodType.MeioDiaFerias => PolicyLevel.Restricted,
                PeriodType.Ferias => PolicyLevel.Blocked,
                _ => PolicyLevel.Blocked
            };
        }

        public SelfServiceController(ApplicationDbContext context, UserManager<IdentityUser> userManager, AttendanceComplianceService complianceService)
        {
            _context = context;
            _userManager = userManager;
            _complianceService = complianceService;

            try { _ptZone = TimeZoneInfo.FindSystemTimeZoneById("Europe/Lisbon"); }
            catch { _ptZone = TimeZoneInfo.FindSystemTimeZoneById("GMT Standard Time"); }
        }

        // --- MÉTODOS AUXILIARES ---
        private void CalculateMetrics(List<TimeClockEntry> entries)
        {
            TimeSpan totalWorked = TimeSpan.Zero, totalBreak = TimeSpan.Zero;
            DateTimeOffset? lastIn = null, lastBreak = null;
            var nowUtc = DateTimeOffset.UtcNow;

            foreach (var e in entries)
            {
                if (e.EntryType == EntryType.ClockIn)
                {
                    lastIn = e.EntryDateTime;
                }
                else if (e.EntryType == EntryType.StartBreak && lastIn.HasValue)
                {
                    totalWorked += e.EntryDateTime - lastIn.Value;
                    lastIn = null;
                    lastBreak = e.EntryDateTime;
                }
                else if (e.EntryType == EntryType.EndBreak && lastBreak.HasValue)
                {
                    totalBreak += e.EntryDateTime - lastBreak.Value;
                    lastBreak = null;
                    lastIn = e.EntryDateTime;
                }
                else if (e.EntryType == EntryType.ClockOut && lastIn.HasValue)
                {
                    totalWorked += e.EntryDateTime - lastIn.Value;
                    lastIn = null;
                }
            }

            if (lastIn.HasValue) totalWorked += nowUtc - lastIn.Value;
            if (lastBreak.HasValue) totalBreak += nowUtc - lastBreak.Value;

            ViewBag.TotalWorkedTime = $"{(int)totalWorked.TotalHours:D2}:{totalWorked.Minutes:D2}";
            ViewBag.TotalBreakTime = $"{(int)totalBreak.TotalHours:D2}:{totalBreak.Minutes:D2}";
        }

        private double CalculateDistance(double lat1, double lon1, double lat2, double lon2)
        {
            var R = 6371e3;
            var phi1 = lat1 * Math.PI / 180;
            var phi2 = lat2 * Math.PI / 180;
            var deltaPhi = (lat2 - lat1) * Math.PI / 180;
            var deltaLambda = (lon2 - lon1) * Math.PI / 180;

            var a = Math.Sin(deltaPhi / 2) * Math.Sin(deltaPhi / 2) +
                    Math.Cos(phi1) * Math.Cos(phi2) * Math.Sin(deltaLambda / 2) * Math.Sin(deltaLambda / 2);

            return R * 2 * Math.Atan2(Math.Sqrt(a), Math.Sqrt(1 - a));
        }

        [Authorize(Roles = "Employee")]
        public async Task<IActionResult> Index()
        {
            var userId = _userManager.GetUserId(User);
            if (string.IsNullOrEmpty(userId)) return Challenge();

            var employee = await _context.Employees
                .IgnoreQueryFilters()
                .Include(e => e.Organization)
                .FirstOrDefaultAsync(e => e.UserId == userId && e.IsActive);

            if (employee == null) return NotFound("Colaborador não encontrado ou inativo.");

            var nowInPt = TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, _ptZone);
            var startOfDayInPt = nowInPt.Date;
            var startOfDayUtc = TimeZoneInfo.ConvertTimeToUtc(startOfDayInPt, _ptZone);

            var todayEntries = await _context.TimeClockEntries
                .IgnoreQueryFilters()
                .Include(t => t.WorkLocation)
                .Where(t => t.EmployeeId == employee.Id && t.EntryDateTime >= startOfDayUtc)
                .OrderBy(t => t.EntryDateTime)
                .ToListAsync();

            var lastGlobalEntry = await _context.TimeClockEntries
                .IgnoreQueryFilters()
                .Where(t => t.EmployeeId == employee.Id)
                .OrderByDescending(t => t.EntryDateTime)
                .FirstOrDefaultAsync();

            var assignedLocationIds = await _context.EmployeeWorkLocations
                .IgnoreQueryFilters()
                .Where(ew => ew.EmployeeId == employee.Id && ew.IsActive)
                .Select(ew => ew.WorkLocationId)
                .ToListAsync();

            List<WorkLocation> locations = new List<WorkLocation>();
            if (assignedLocationIds.Any())
            {
                locations = await _context.WorkLocations
                    .IgnoreQueryFilters()
                    .Where(w => assignedLocationIds.Contains(w.Id) && w.IsActive)
                    .ToListAsync();
            }

            ViewBag.CurrentState = lastGlobalEntry?.EntryType;
            ViewBag.AvailableLocations = locations;
            ViewBag.TodayEntries = todayEntries;

            CalculateMetrics(todayEntries);

            return View(employee);
        }

        [Authorize(Roles = "Employee")]
        public async Task<IActionResult> MyTimeClock()
        {
            var userId = _userManager.GetUserId(User);
            if (string.IsNullOrEmpty(userId)) return Challenge();

            var employee = await _context.Employees
                .IgnoreQueryFilters()
                .FirstOrDefaultAsync(e => e.UserId == userId && e.IsActive);

            if (employee == null) return NotFound("Colaborador não encontrado.");

            var totalHistory = await _context.TimeClockEntries
                .IgnoreQueryFilters()
                .Include(t => t.WorkLocation)
                .Where(t => t.EmployeeId == employee.Id)
                .OrderByDescending(t => t.EntryDateTime)
                .Take(100)
                .ToListAsync();

            return View(totalHistory);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "Employee")]
        public async Task<IActionResult> RegisterTimeEntry(int workLocationId, string latitude, string longitude, string entryTypeSubmit)
        {
            var userId = _userManager.GetUserId(User);
            if (string.IsNullOrEmpty(userId)) return Challenge();

            if (!Enum.TryParse(entryTypeSubmit, out EntryType requestedType))
            {
                TempData["Error"] = "Ação de ponto inválida.";
                return RedirectToAction(nameof(Index));
            }

            if (string.IsNullOrWhiteSpace(latitude) || string.IsNullOrWhiteSpace(longitude))
            {
                TempData["Error"] = "Localização não detetada. Ative o GPS.";
                return RedirectToAction(nameof(Index));
            }

            latitude = latitude.Replace(',', '.');
            longitude = longitude.Replace(',', '.');

            if (!double.TryParse(latitude, NumberStyles.Any, CultureInfo.InvariantCulture, out double lat) ||
                !double.TryParse(longitude, NumberStyles.Any, CultureInfo.InvariantCulture, out double lon))
            {
                TempData["Error"] = "Formato de coordenadas inválido.";
                return RedirectToAction(nameof(Index));
            }

            using (var transaction = await _context.Database.BeginTransactionAsync())
            {
                try
                {
                    var employee = await _context.Employees
                        .FromSqlRaw("SELECT * FROM Employees WITH (UPDLOCK, ROWLOCK) WHERE UserId = {0}", userId)
                        .IgnoreQueryFilters()
                        .FirstOrDefaultAsync();

                    if (employee == null || !employee.IsActive) return RedirectToAction(nameof(Index));

                    var nowInPt = TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, _ptZone);
                    var currentDatePt = nowInPt.Date;

                    // Busca do calendário corrigida (garantindo que compara apenas a data)
                    var calendar = await _context.EmployeeCalendars
                        .Include(c => c.BaseShift)
                        .FirstOrDefaultAsync(c => c.EmployeeId == employee.Id && c.Date.Year == currentDatePt.Year && c.Date.Month == currentDatePt.Month && c.Date.Day == currentDatePt.Day);

                    string? remarks = null;

                    // --- NOVA LÓGICA DE BLOQUEIO ---
                    if (calendar == null)
                    {
                        // Se não encontrar calendário, bloqueamos por segurança ou permitimos?
                        // Aqui assumimos que é obrigatório ter calendário para bater ponto.
                        TempData["Error"] = "Não existe calendário definido para hoje. Contacte o RH.";
                        return RedirectToAction(nameof(Index));
                    }
                    else
                    {
                        var policy = GetPolicy(calendar.Period);

                        if (policy == PolicyLevel.Blocked)
                        {
                            TempData["Error"] = $"Registo bloqueado: Hoje é um dia de {calendar.Period}.";
                            return RedirectToAction(nameof(Index));
                        }

                        if (policy == PolicyLevel.Restricted)
                        {
                            remarks = $"Aviso: Registo efetuado em dia de {calendar.Period}.";
                            TempData["Warning"] = remarks;
                        }
                    }

                    var location = await _context.WorkLocations
                        .IgnoreQueryFilters()
                        .FirstOrDefaultAsync(l => l.Id == workLocationId && l.IsActive);

                    if (location == null) { TempData["Error"] = "Local inválido."; return RedirectToAction(nameof(Index)); }

                    double distance = CalculateDistance(lat, lon, location.Latitude, location.Longitude);
                    if ((requestedType == EntryType.ClockIn || requestedType == EntryType.StartBreak) && location.AllowedRadiusMeters > 0)
                    {
                        if (distance > location.AllowedRadiusMeters)
                        {
                            TempData["Error"] = $"Fora do raio! Limite: {location.AllowedRadiusMeters}m. Distância: {Math.Round(distance)}m.";
                            return RedirectToAction(nameof(Index));
                        }
                    }

                    var compliance = _complianceService.CheckCompliance(DateTimeOffset.UtcNow, calendar?.BaseShift, requestedType);

                    var entry = new TimeClockEntry
                    {
                        OrganizationId = employee.OrganizationId,
                        EmployeeId = employee.Id,
                        WorkLocationId = location.Id,
                        EntryType = requestedType,
                        EntryDateTime = DateTime.UtcNow,
                        Latitude = lat,
                        Longitude = lon,
                        DistanceMeters = distance,
                        IsLocationValid = true,
                        IpAddress = HttpContext.Connection?.RemoteIpAddress?.ToString() ?? "0.0.0.0",
                        UserAgent = Request.Headers["User-Agent"].ToString(),
                        Source = Source.Web,
                        CreatedAt = DateTimeOffset.UtcNow,
                        CreatedByUserId = userId,
                        BaseShiftId = calendar?.BaseShiftId,
                        DeviationMinutes = compliance.deviationMinutes,
                        IsCompliant = compliance.isCompliant,
                        Remarks = remarks
                    };

                    _context.TimeClockEntries.Add(entry);
                    await _context.SaveChangesAsync();
                    await transaction.CommitAsync();

                    TempData["Success"] = "Registo de ponto efetuado com sucesso!";
                    return RedirectToAction(nameof(Index));
                }
                catch
                {
                    await transaction.RollbackAsync();
                    TempData["Error"] = "Erro técnico ao gravar.";
                    return RedirectToAction(nameof(Index));
                }
            }
        }

        [Authorize(Roles = "Employee")]
        public async Task<IActionResult> TimeOffRequests()
        {
            var userId = _userManager.GetUserId(User);
            if (string.IsNullOrEmpty(userId)) return Challenge();

            var employee = await _context.Employees
                .IgnoreQueryFilters()
                .FirstOrDefaultAsync(e => e.UserId == userId && e.IsActive);

            if (employee == null) return NotFound("Colaborador não encontrado.");

            var myRequests = await _context.TimeOffs
                .IgnoreQueryFilters()
                .Where(t => t.EmployeeId == employee.Id)
                .OrderByDescending(t => t.StartDate)
                .ToListAsync();

            return View(myRequests);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "Employee")]
        public async Task<IActionResult> CreateTimeOff(TimeOff model)
        {
            var userId = _userManager.GetUserId(User);
            if (string.IsNullOrEmpty(userId)) return Challenge();

            var employee = await _context.Employees
                .IgnoreQueryFilters()
                .FirstOrDefaultAsync(e => e.UserId == userId && e.IsActive);

            if (employee == null) return NotFound("Colaborador não encontrado.");

            if (model.StartDate > model.EndDate)
            {
                TempData["Error"] = "A data de início não pode ser superior à data de fim.";
                return RedirectToAction(nameof(TimeOffRequests));
            }

            model.EmployeeId = employee.Id;
            model.OrganizationId = employee.OrganizationId;
            model.Status = ApprovalStatus.Pending;
            model.ManagerNotes = string.Empty;

            ModelState.Remove(nameof(model.EmployeeId));
            ModelState.Remove(nameof(model.OrganizationId));

            if (ModelState.IsValid)
            {
                try
                {
                    _context.TimeOffs.Add(model);
                    await _context.SaveChangesAsync();
                    TempData["Success"] = "Pedido de férias submetido com sucesso!";
                }
                catch
                {
                    TempData["Error"] = "Ocorreu um erro técnico ao submeter o seu pedido.";
                }
            }
            else
            {
                TempData["Error"] = "Dados inválidos introduzidos no formulário.";
            }

            return RedirectToAction(nameof(TimeOffRequests));
        }
    }
}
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

namespace WEB_RelogioDePonto.Controllers
{
    [Authorize]
    public class SelfServiceController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly UserManager<IdentityUser> _userManager;

        public SelfServiceController(ApplicationDbContext context, UserManager<IdentityUser> userManager)
        {
            _context = context;
            _userManager = userManager;
        }

        // ==============================================================================
        // 1. PÁGINA PRINCIPAL: REGISTAR PONTO
        // Retorna: Views/SelfService/Index.cshtml
        // Espera na View: @model WEB_RelogioDePonto.Models.Employee
        // ==============================================================================
        [Authorize(Roles = "Employee")]
        public async Task<IActionResult> Index()
        {
            var userId = _userManager.GetUserId(User);
            if (string.IsNullOrEmpty(userId)) return Challenge();

            // Busca o colaborador (com IgnoreQueryFilters para evitar erros de tenant nulo)
            var employee = await _context.Employees
                .IgnoreQueryFilters()
                .Include(e => e.Organization)
                .FirstOrDefaultAsync(e => e.UserId == userId && e.IsActive);

            if (employee == null) return NotFound("Colaborador não encontrado ou inativo.");

            // Listagem de pontos de hoje
            var localToday = DateTime.Today;
            var startOfDayUtc = new DateTimeOffset(localToday, TimeZoneInfo.Local.GetUtcOffset(localToday));

            var todayEntries = await _context.TimeClockEntries
                .IgnoreQueryFilters()
                .Include(t => t.WorkLocation)
                .Where(t => t.EmployeeId == employee.Id && t.EntryDateTime >= startOfDayUtc)
                .OrderBy(t => t.EntryDateTime)
                .ToListAsync();

            // Carregamento de obras com IgnoreQueryFilters para segurança total
            var assignedLocationIds = await _context.EmployeeWorkLocations
                .IgnoreQueryFilters()
                .Where(ew => ew.EmployeeId == employee.Id && ew.IsActive)
                .Select(ew => ew.WorkLocationId)
                .ToListAsync();

            List<WorkLocation> locations;
            if (assignedLocationIds.Any())
            {
                locations = await _context.WorkLocations
                    .IgnoreQueryFilters()
                    .Where(w => assignedLocationIds.Contains(w.Id) && w.IsActive)
                    .ToListAsync();
            }
            else
            {
                locations = await _context.WorkLocations
                    .IgnoreQueryFilters()
                    .Where(w => w.OrganizationId == employee.OrganizationId && w.IsActive)
                    .ToListAsync();
            }

            ViewBag.CurrentState = todayEntries.LastOrDefault()?.EntryType;
            ViewBag.AvailableLocations = locations ?? new List<WorkLocation>();
            ViewBag.TodayEntries = todayEntries;

            CalculateMetrics(todayEntries);

            // RETORNA O MODELO EMPLOYEE CORRETO
            return View(employee);
        }

        // ==============================================================================
        // 2. HISTÓRICO COMPLETO: "O MEU PONTO"
        // Retorna: Views/SelfService/MyTimeClock.cshtml
        // Espera na View: @model IEnumerable<WEB_RelogioDePonto.Models.TimeClockEntry>
        // ==============================================================================
        [Authorize(Roles = "Employee")]
        public async Task<IActionResult> MyTimeClock()
        {
            var userId = _userManager.GetUserId(User);
            if (string.IsNullOrEmpty(userId)) return Challenge();

            // Busca o colaborador de forma segura
            var employee = await _context.Employees
                .IgnoreQueryFilters()
                .FirstOrDefaultAsync(e => e.UserId == userId && e.IsActive);

            if (employee == null) return NotFound("Colaborador não encontrado ou inativo.");

            // Carrega todo o histórico
            var totalHistory = await _context.TimeClockEntries
                .IgnoreQueryFilters()
                .Include(t => t.WorkLocation)
                .Where(t => t.EmployeeId == employee.Id)
                .OrderByDescending(t => t.EntryDateTime)
                .ToListAsync();

            // RETORNA A LISTA DE ENTRADAS QUE A VIEW ESPERA
            return View(totalHistory);
        }

        // ==============================================================================
        // 3. PROCESSO: REGISTAR ENTRADA/SAÍDA (POST)
        // ==============================================================================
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

            if (!double.TryParse(latitude, NumberStyles.Any, CultureInfo.InvariantCulture, out double lat) ||
                !double.TryParse(longitude, NumberStyles.Any, CultureInfo.InvariantCulture, out double lon))
            {
                TempData["Error"] = "Erro de geolocalização.";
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

                    var location = await _context.WorkLocations
                        .IgnoreQueryFilters()
                        .FirstOrDefaultAsync(l => l.Id == workLocationId && l.IsActive);

                    if (location == null)
                    {
                        TempData["Error"] = "Local inválido ou não autorizado.";
                        return RedirectToAction(nameof(Index));
                    }

                    double distance = CalculateDistance(lat, lon, location.Latitude, location.Longitude);
                    if (location.AllowedRadiusMeters > 0 && distance > location.AllowedRadiusMeters)
                    {
                        TempData["Error"] = $"Fora do raio. Distância: {Math.Round(distance)}m.";
                        return RedirectToAction(nameof(Index));
                    }

                    var entry = new TimeClockEntry
                    {
                        OrganizationId = employee.OrganizationId,
                        EmployeeId = employee.Id,
                        WorkLocationId = location.Id,
                        EntryType = requestedType,
                        EntryDateTime = DateTimeOffset.UtcNow,
                        Latitude = lat,
                        Longitude = lon,
                        DistanceMeters = distance,
                        IsLocationValid = true,
                        IpAddress = HttpContext.Connection?.RemoteIpAddress?.ToString() ?? "0.0.0.0",
                        UserAgent = Request.Headers["User-Agent"].ToString(),
                        Source = Source.Web,
                        CreatedAt = DateTimeOffset.UtcNow,
                        CreatedByUserId = userId
                    };

                    _context.TimeClockEntries.Add(entry);
                    await _context.SaveChangesAsync();
                    await transaction.CommitAsync();

                    // MENSAGEM AMIGÁVEL DEFINIDA AQUI:
                    TempData["Success"] = requestedType switch
                    {
                        EntryType.ClockIn => "Entrada registada com sucesso!",
                        EntryType.ClockOut => "Saída registada com sucesso!",
                        EntryType.StartBreak => "Pausa iniciada com sucesso!",
                        EntryType.EndBreak => "Trabalho retomado com sucesso!",
                        _ => "Registo efetuado com sucesso!"
                    };

                    return RedirectToAction(nameof(Index));
                }
                catch
                {
                    TempData["Error"] = "Erro ao gravar. Tente novamente.";
                    return RedirectToAction(nameof(Index));
                }
            }
        }

        // ==============================================================================
        // MÉTODOS AUXILIARES: MÉTRICAS E GEOLOCALIZAÇÃO
        // ==============================================================================
        private void CalculateMetrics(List<TimeClockEntry> entries)
        {
            TimeSpan totalWorked = TimeSpan.Zero, totalBreak = TimeSpan.Zero;
            DateTimeOffset? lastIn = null, lastBreak = null;

            foreach (var e in entries)
            {
                if (e.EntryType == EntryType.ClockIn) lastIn = e.EntryDateTime;
                else if (e.EntryType == EntryType.StartBreak && lastIn.HasValue) { totalWorked += e.EntryDateTime - lastIn.Value; lastIn = null; lastBreak = e.EntryDateTime; }
                else if (e.EntryType == EntryType.EndBreak && lastBreak.HasValue) { totalBreak += e.EntryDateTime - lastBreak.Value; lastBreak = null; lastIn = e.EntryDateTime; }
                else if (e.EntryType == EntryType.ClockOut && lastIn.HasValue) { totalWorked += e.EntryDateTime - lastIn.Value; lastIn = null; }
            }

            ViewBag.TotalWorkedTime = $"{(int)totalWorked.TotalHours:D2}:{totalWorked.Minutes:D2}";
            ViewBag.TotalBreakTime = $"{(int)totalBreak.TotalHours:D2}:{totalBreak.Minutes:D2}";
            ViewBag.FirstClockIn = entries.FirstOrDefault(t => t.EntryType == EntryType.ClockIn)?.EntryDateTime.ToLocalTime().ToString("HH:mm") ?? "--:--";
            ViewBag.LastClockOut = entries.LastOrDefault(t => t.EntryType == EntryType.ClockOut)?.EntryDateTime.ToLocalTime().ToString("HH:mm") ?? "--:--";
        }

        private double CalculateDistance(double lat1, double lon1, double lat2, double lon2)
        {
            var R = 6371e3; // Raio da Terra em metros
            var phi1 = lat1 * Math.PI / 180; var phi2 = lat2 * Math.PI / 180;
            var deltaPhi = (lat2 - lat1) * Math.PI / 180;
            var deltaLambda = (lon2 - lon1) * Math.PI / 180;
            var a = Math.Sin(deltaPhi / 2) * Math.Sin(deltaPhi / 2) + Math.Cos(phi1) * Math.Cos(phi2) * Math.Sin(deltaLambda / 2) * Math.Sin(deltaLambda / 2);
            return R * 2 * Math.Atan2(Math.Sqrt(a), Math.Sqrt(1 - a));
        }
    }
}
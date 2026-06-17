using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using PublicHoliday;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using WEB_RelogioDePonto.Data;
using WEB_RelogioDePonto.Models;
using WEB_RelogioDePonto.ViewModels;

namespace WEB_RelogioDePonto.Controllers
{
    [Authorize]
    [Route("Schedule")]
    public class ScheduleController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly UserManager<IdentityUser> _userManager;

        public ScheduleController(ApplicationDbContext context, UserManager<IdentityUser> userManager)
        {
            _context = context;
            _userManager = userManager;
        }
        // --- MÉTODOS AUXILIARES ---
        private async Task<int?> GetLoggedUserOrganizationId()
        {
            var userId = _userManager.GetUserId(User);
            if (userId == null) return null;
            var emp = await _context.Employees
                .IgnoreQueryFilters()
                .AsNoTracking()
                .FirstOrDefaultAsync(e => e.UserId == userId);
            return emp?.OrganizationId;
        }

        // --- GRADE MENSAL ---
        [Authorize(Roles = "Admin,Manager")]
        [HttpGet("MonthlyGrid")]
        public async Task<IActionResult> MonthlyGrid(int? locationId, bool? active, int? year, int? month, int? organizationId, int? departmentId)
        {
            int selectedYear = year ?? DateTime.Today.Year;
            int selectedMonth = month ?? DateTime.Today.Month;
            bool onlyActive = active ?? true;

            ViewBag.Organizations = await _context.Organizations
                .Select(o => new SelectListItem { Value = o.Id.ToString(), Text = o.Name })
                .ToListAsync();

            int? managerOrgId = null;
            if (User.IsInRole("Manager") && !User.IsInRole("Admin"))
            {
                managerOrgId = await GetLoggedUserOrganizationId();
                if (managerOrgId == null)
                {
                    ViewBag.Warning = "A sua conta de gestor não está vinculada a nenhuma organização.";
                    return View(new ScheduleMatrixViewModel { Year = selectedYear, Month = selectedMonth });
                }
                organizationId = managerOrgId;
            }

            int? activeOrgId = User.IsInRole("Admin") ? organizationId : managerOrgId;

            var locationsQuery = _context.WorkLocations.IgnoreQueryFilters();
            if (activeOrgId.HasValue)
            {
                locationsQuery = locationsQuery.Where(l => l.OrganizationId == activeOrgId.Value);
            }
            ViewBag.Locations = await locationsQuery
                .Select(l => new SelectListItem { Value = l.Id.ToString(), Text = l.Name })
                .ToListAsync();

            var model = new ScheduleMatrixViewModel
            {
                SelectedLocationId = locationId,
                OnlyActive = onlyActive,
                Year = selectedYear,
                Month = selectedMonth,
                SelectedOrganizationId = activeOrgId,
                SelectedDepartmentId = departmentId
            };

            if (activeOrgId.HasValue)
            {
                model.Departments = await _context.Departments
                    .IgnoreQueryFilters()
                    .Where(d => d.OrganizationId == activeOrgId.Value)
                    .Select(d => new SelectListItem
                    {
                        Value = d.Id.ToString(),
                        Text = d.Name,
                        Selected = departmentId.HasValue && d.Id == departmentId.Value
                    })
                    .ToListAsync();
            }
            else
            {
                model.Departments = new List<SelectListItem>();
            }

            var startOfMonth = new DateTime(selectedYear, selectedMonth, 1);
            var endOfMonth = startOfMonth.AddMonths(1).AddDays(-1);

            for (int i = 1; i <= DateTime.DaysInMonth(selectedYear, selectedMonth); i++)
                model.DaysInMonth.Add(new DateTime(selectedYear, selectedMonth, i));

            var allAnomalies = await _context.Anomalies
                .IgnoreQueryFilters()
                .Where(a => (!activeOrgId.HasValue || a.OrganizationId == activeOrgId.Value)
                         && a.StartDate <= endOfMonth && a.EndDate >= startOfMonth)
                .ToListAsync();

            var rolesToExclude = await _context.Roles
                .Where(r => r.Name == "Admin" || r.Name == "Manager")
                .Select(r => r.Id)
                .ToListAsync();

            var employeesQuery = _context.Employees
                .IgnoreQueryFilters()
                .Include(e => e.Department)
                .Where(e => e.UserId != null)
                .Where(e => !_context.UserRoles
                    .Any(ur => ur.UserId == e.UserId && rolesToExclude.Contains(ur.RoleId)));

            if (onlyActive) employeesQuery = employeesQuery.Where(e => e.IsActive);
            if (activeOrgId.HasValue) employeesQuery = employeesQuery.Where(e => e.OrganizationId == activeOrgId.Value);
            if (departmentId.HasValue && departmentId.Value > 0) employeesQuery = employeesQuery.Where(e => e.DepartmentId == departmentId.Value);

            if (locationId.HasValue && locationId.Value > 0)
            {
                var employeeIdsInLocation = await _context.EmployeeWorkLocations
                    .IgnoreQueryFilters()
                    .Where(wl => wl.WorkLocationId == locationId.Value)
                    .Select(wl => wl.EmployeeId)
                    .ToListAsync();
                employeesQuery = employeesQuery.Where(e => employeeIdsInLocation.Contains(e.Id));
            }

            var employees = await employeesQuery.ToListAsync();
            var empIds = employees.Select(e => e.Id).ToList();

            var savedCalendars = await _context.EmployeeCalendars
                .Include(c => c.BaseShift)
                .IgnoreQueryFilters()
                .Where(c => empIds.Contains(c.EmployeeId) && c.Date >= startOfMonth && c.Date <= endOfMonth)
                .ToListAsync();

            var anomaliesLookup = allAnomalies.ToLookup(a => a.EmployeeId);
            var calendarsLookup = savedCalendars.ToLookup(c => c.EmployeeId);
            var portugalCalendar = new PortugalPublicHoliday();

            foreach (var emp in employees)
            {
                var row = new EmployeeRowViewModel
                {
                    EmployeeId = emp.Id,
                    EmployeeName = emp.FullName,
                    EmployeeNumber = emp.EmployeeNumber,
                    DepartmentName = emp.Department?.Name ?? "Geral",
                    DailyShiftIds = new Dictionary<DateTime, int>(),
                    DailyAnomalies = new Dictionary<DateTime, AnomalyType>()
                };

                var empAnomalies = anomaliesLookup[emp.Id];
                var empCalendars = calendarsLookup[emp.Id];

                foreach (var day in model.DaysInMonth)
                {
                    var anomaly = empAnomalies.FirstOrDefault(a => day.Date >= a.StartDate.Date && day.Date <= a.EndDate.Date);
                    if (anomaly != null) row.DailyAnomalies[day] = anomaly.Type;

                    var appointment = empCalendars.FirstOrDefault(c => c.Date.Date == day.Date);

                    if (appointment != null)
                    {
                        row.DailyShiftIds[day] = appointment.Period == PeriodType.Normal
                            ? (appointment.BaseShiftId ?? 0)
                            : -10 - (int)appointment.Period;
                    }
                    else
                    {
                        if (portugalCalendar.IsPublicHoliday(day))
                        {
                            row.DailyShiftIds[day] = -10 - (int)PeriodType.Feriado;
                        }
                        else if (day.DayOfWeek == DayOfWeek.Saturday || day.DayOfWeek == DayOfWeek.Sunday)
                        {
                            row.DailyShiftIds[day] = -1;
                        }
                        else
                        {
                            row.DailyShiftIds[day] = 0;
                        }
                    }
                }
                model.Rows.Add(row);
            }

            return View(model);
        }

        // --- PREENCHIMENTO DE DROPDOWNS ---
        [HttpGet("GetByOrganization")]
        public async Task<IActionResult> GetByOrganization(int organizationId)
        {
            var depts = await _context.Departments
                .IgnoreQueryFilters()
                .Where(d => d.OrganizationId == organizationId)
                .Select(d => new { id = d.Id, name = d.Name })
                .ToListAsync();

            return Json(depts);
        }

        [HttpGet("GetLocationsByOrganization")]
        public async Task<IActionResult> GetLocationsByOrganization(int organizationId)
        {
            var locations = await _context.WorkLocations
                .IgnoreQueryFilters()
                .Where(l => l.OrganizationId == organizationId && l.IsActive)
                .Select(l => new { id = l.Id, name = l.Name })
                .ToListAsync();

            return Json(locations);
        }

        [Authorize(Roles = "Admin,Manager")]
        [HttpPost("SaveEvent")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SaveEvent(int employeeId, string dateIso, PeriodType period, int? shiftId, string? description, int? locationId)
        {
            if (!DateTime.TryParse(dateIso, out DateTime actualDate)) return BadRequest("Data inválida.");

            var emp = await _context.Employees.IgnoreQueryFilters().FirstOrDefaultAsync(e => e.Id == employeeId);
            if (emp == null) return NotFound("Colaborador não encontrado.");

            if (User.IsInRole("Manager") && !User.IsInRole("Admin"))
            {
                var managerOrgId = await GetLoggedUserOrganizationId();
                if (managerOrgId == null || emp.OrganizationId != managerOrgId) return Forbid();
            }

            var existing = await _context.EmployeeCalendars
                .IgnoreQueryFilters()
                .FirstOrDefaultAsync(c => c.EmployeeId == employeeId && c.Date.Date == actualDate.Date);

            if (existing != null)
            {
                existing.Period = period;
                existing.Description = description;
                existing.WorkLocationId = (locationId.HasValue && locationId.Value > 0) ? locationId.Value : existing.WorkLocationId;
                _context.Update(existing);
            }
            else
            {
                _context.EmployeeCalendars.Add(new EmployeeCalendar
                {
                    OrganizationId = emp.OrganizationId,
                    EmployeeId = employeeId,
                    Date = actualDate.Date,
                    Period = period,
                    Description = description,
                    WorkLocationId = locationId
                });
            }

            await _context.SaveChangesAsync();
            return Json(new { success = true });
        }

        // --- HORÁRIO DO COLABORADOR ---
        [HttpGet("MySchedule")]
        public async Task<IActionResult> MySchedule(int? year, int? month)
        {
            var userId = _userManager.GetUserId(User);
            var emp = await _context.Employees.IgnoreQueryFilters().FirstOrDefaultAsync(e => e.UserId == userId);
            if (emp == null) return NotFound("Perfil de colaborador não encontrado.");

            int selectedYear = year ?? DateTime.Today.Year;
            int selectedMonth = month ?? DateTime.Today.Month;
            var startOfMonth = new DateTime(selectedYear, selectedMonth, 1);
            var endOfMonth = startOfMonth.AddMonths(1).AddDays(-1);

            var savedEntries = await _context.EmployeeCalendars
                .IgnoreQueryFilters()
                .Include(c => c.BaseShift)
                .Include(c => c.WorkLocation)
                .Where(c => c.EmployeeId == emp.Id && c.Date >= startOfMonth && c.Date <= endOfMonth)
                .ToListAsync();

            var anomalies = await _context.Anomalies
                .IgnoreQueryFilters()
                .Where(a => a.EmployeeId == emp.Id && a.StartDate <= endOfMonth && a.EndDate >= startOfMonth)
                .ToListAsync();

            var portugalCalendar = new PublicHoliday.PortugalPublicHoliday();
            var fullMonth = new List<EmployeeCalendar>();

            for (var day = startOfMonth; day <= endOfMonth; day = day.AddDays(1))
            {
                var saved = savedEntries.FirstOrDefault(c => c.Date.Date == day.Date);

                if (saved != null)
                {
                    fullMonth.Add(saved);
                }
                else
                {
                    PeriodType defaultPeriod;
                    if (portugalCalendar.IsPublicHoliday(day)) defaultPeriod = PeriodType.Feriado;
                    else if (day.DayOfWeek == DayOfWeek.Saturday || day.DayOfWeek == DayOfWeek.Sunday) defaultPeriod = PeriodType.Folga;
                    else defaultPeriod = PeriodType.Normal;

                    fullMonth.Add(new EmployeeCalendar
                    {
                        EmployeeId = emp.Id,
                        Date = day,
                        Period = defaultPeriod,
                        Description = null,
                        WorkLocation = null
                    });
                }
            }

            ViewBag.Year = selectedYear;
            ViewBag.CurrentMonth = selectedMonth;
            ViewBag.MonthName = new System.Globalization.CultureInfo("pt-PT").DateTimeFormat.GetMonthName(selectedMonth);
            ViewBag.EmployeeName = emp.FullName;
            ViewBag.Anomalias = anomalies;

            var feriadosDates = new List<string>();
            for (var day = startOfMonth; day <= endOfMonth; day = day.AddDays(1))
                if (portugalCalendar.IsPublicHoliday(day))
                    feriadosDates.Add(day.ToString("yyyy-MM-dd"));

            ViewBag.FeriadosJson = feriadosDates;

            return View(fullMonth);
        }
    }
}
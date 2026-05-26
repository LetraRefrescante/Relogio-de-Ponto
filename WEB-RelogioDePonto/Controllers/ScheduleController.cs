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

        // Método auxiliar reutilizável, igual ao padrão dos outros controllers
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

        // ====================================================================
        // GESTÃO DO QUADRO DE HORÁRIOS
        // ====================================================================

        [Authorize(Roles = "Admin,Manager")]
        [HttpGet("MonthlyGrid")]
        public async Task<IActionResult> MonthlyGrid(int? locationId, bool? active, int? year, int? month)
        {
            int selectedYear = year ?? DateTime.Today.Year;
            int selectedMonth = month ?? DateTime.Today.Month;
            bool onlyActive = active ?? true;

            var model = new ScheduleMatrixViewModel
            {
                SelectedLocationId = locationId,
                OnlyActive = onlyActive,
                Year = selectedYear,
                Month = selectedMonth
            };

            int daysCount = DateTime.DaysInMonth(selectedYear, selectedMonth);
            for (int i = 1; i <= daysCount; i++) model.DaysInMonth.Add(new DateTime(selectedYear, selectedMonth, i));

            // --- CORREÇÃO: Determinar a org do Manager explicitamente, sem depender do claim ---
            int? managerOrgId = null;
            if (User.IsInRole("Manager") && !User.IsInRole("Admin"))
            {
                managerOrgId = await GetLoggedUserOrganizationId();
                if (managerOrgId == null)
                {
                    ViewBag.Warning = "A sua conta de gestor não está vinculada a nenhuma organização.";
                    return View(model);
                }
            }

            // --- CORREÇÃO: .IgnoreQueryFilters() em todos os lookups + filtro manual de org ---
            var locationsQuery = _context.WorkLocations
                .IgnoreQueryFilters()
                .AsNoTracking();

            if (managerOrgId.HasValue)
                locationsQuery = locationsQuery.Where(w => w.OrganizationId == managerOrgId.Value);

            ViewBag.Locations = new SelectList(await locationsQuery.ToListAsync(), "Id", "Name", locationId);

            var shiftsQuery = _context.BaseShifts
                .IgnoreQueryFilters()
                .AsNoTracking();

            if (managerOrgId.HasValue)
                shiftsQuery = shiftsQuery.Where(b => b.OrganizationId == managerOrgId.Value);

            model.AvailableShifts = await shiftsQuery.ToListAsync();

            // Excluir Admins e Managers da grelha (igual à lógica do AdminController)
            var adminUsers = await _userManager.GetUsersInRoleAsync("Admin");
            var managerUsers = await _userManager.GetUsersInRoleAsync("Manager");
            var excludedUserIds = adminUsers.Select(u => u.Id)
                .Union(managerUsers.Select(u => u.Id))
                .Distinct()
                .ToList();

            // --- CORREÇÃO: .IgnoreQueryFilters() + filtro manual de org para o Manager ---
            var employeesQuery = _context.Employees
                .IgnoreQueryFilters()
                .Include(e => e.Department)
                .Where(e => e.UserId != null && !excludedUserIds.Contains(e.UserId));

            if (onlyActive)
                employeesQuery = employeesQuery.Where(e => e.IsActive);

            if (managerOrgId.HasValue)
                employeesQuery = employeesQuery.Where(e => e.OrganizationId == managerOrgId.Value);

            if (locationId.HasValue && locationId.Value > 0)
            {
                // --- CORREÇÃO: .IgnoreQueryFilters() aqui também ---
                var employeeIdsInLocation = await _context.EmployeeWorkLocations
                    .IgnoreQueryFilters()
                    .Where(wl => wl.WorkLocationId == locationId.Value)
                    .Select(wl => wl.EmployeeId)
                    .ToListAsync();

                employeesQuery = employeesQuery.Where(e => employeeIdsInLocation.Contains(e.Id));
            }

            var employees = await employeesQuery.ToListAsync();

            if (!employees.Any())
            {
                ViewBag.Warning = "Nenhum colaborador encontrado (Verifique se estão associados à sua Organização).";
            }

            var empIds = employees.Select(e => e.Id).ToList();

            var startOfMonth = new DateTime(selectedYear, selectedMonth, 1);
            var endOfMonth = startOfMonth.AddMonths(1).AddDays(-1);

            // --- CORREÇÃO PRINCIPAL: .IgnoreQueryFilters() aqui é o que fazia tudo ficar vazio ---
            var savedCalendars = await _context.EmployeeCalendars
                .IgnoreQueryFilters()
                .Where(c => empIds.Contains(c.EmployeeId) && c.Date >= startOfMonth && c.Date <= endOfMonth)
                .ToListAsync();

            // Construção das linhas (lógica original mantida intacta)
            var portugalCalendar = new PortugalPublicHoliday();
            var feriadosNacionaisJson = new List<string>();

            foreach (var emp in employees)
            {
                var row = new EmployeeRowViewModel
                {
                    EmployeeId = emp.Id,
                    EmployeeName = emp.FullName,
                    EmployeeNumber = emp.EmployeeNumber,
                    DepartmentName = emp.Department?.Name ?? "Sem Dep."
                };

                foreach (var day in model.DaysInMonth)
                {
                    if (portugalCalendar.IsPublicHoliday(day) && !feriadosNacionaisJson.Contains(day.ToString("yyyy-MM-dd")))
                        feriadosNacionaisJson.Add(day.ToString("yyyy-MM-dd"));

                    var appointment = savedCalendars.FirstOrDefault(c => c.EmployeeId == emp.Id && c.Date.Date == day.Date);
                    row.DailyShiftIds[day] = appointment != null
                        ? (appointment.Period == PeriodType.Normal ? (appointment.BaseShiftId ?? 0) : -10 - (int)appointment.Period)
                        : (portugalCalendar.IsPublicHoliday(day) || day.DayOfWeek == DayOfWeek.Saturday || day.DayOfWeek == DayOfWeek.Sunday ? -1 : 0);
                }

                model.Rows.Add(row);
            }

            ViewBag.FeriadosJson = feriadosNacionaisJson;
            return View(model);
        }

        [Authorize(Roles = "Admin,Manager")]
        [HttpPost("SaveEvent")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SaveEvent(int employeeId, string dateIso, PeriodType period, int? shiftId, string? description, int? locationId)
        {
            if (!DateTime.TryParse(dateIso, out DateTime actualDate)) return BadRequest("Data inválida.");

            // --- CORREÇÃO: .IgnoreQueryFilters() para que o Save não falhe silenciosamente ---
            var emp = await _context.Employees
                .IgnoreQueryFilters()
                .FirstOrDefaultAsync(e => e.Id == employeeId);

            if (emp == null) return NotFound("Colaborador não encontrado.");

            // --- CORREÇÃO: Verificação de permissão explícita para o Manager ---
            if (User.IsInRole("Manager") && !User.IsInRole("Admin"))
            {
                var managerOrgId = await GetLoggedUserOrganizationId();
                if (managerOrgId == null || emp.OrganizationId != managerOrgId)
                    return Forbid();
            }

            // --- CORREÇÃO: .IgnoreQueryFilters() para encontrar registo existente ---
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

        [HttpGet("MySchedule")]
        public async Task<IActionResult> MySchedule(int? year, int? month)
        {
            var userId = _userManager.GetUserId(User);

            var emp = await _context.Employees
                .IgnoreQueryFilters()
                .FirstOrDefaultAsync(e => e.UserId == userId);

            if (emp == null) return NotFound("Perfil de colaborador não encontrado.");

            int selectedYear = year ?? DateTime.Today.Year;
            int selectedMonth = month ?? DateTime.Today.Month;
            var startOfMonth = new DateTime(selectedYear, selectedMonth, 1);
            var endOfMonth = startOfMonth.AddMonths(1).AddDays(-1);

            // Registos gravados na BD para este colaborador/mês
            var savedEntries = await _context.EmployeeCalendars
                .IgnoreQueryFilters()
                .Include(c => c.BaseShift)
                .Include(c => c.WorkLocation)
                .Where(c => c.EmployeeId == emp.Id && c.Date >= startOfMonth && c.Date <= endOfMonth)
                .ToListAsync();

            // Gerar todos os dias do mês, preenchendo com os dados gravados onde existirem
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
                    // Dia sem registo explícito: deduz o tipo por omissão
                    PeriodType defaultPeriod;
                    if (portugalCalendar.IsPublicHoliday(day))
                        defaultPeriod = PeriodType.Feriado;
                    else if (day.DayOfWeek == DayOfWeek.Saturday || day.DayOfWeek == DayOfWeek.Sunday)
                        defaultPeriod = PeriodType.Folga;
                    else
                        defaultPeriod = PeriodType.Normal;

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

            return View(fullMonth);
        }
    }
}
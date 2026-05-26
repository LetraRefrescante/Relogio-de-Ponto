using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using WEB_RelogioDePonto.Data;
using WEB_RelogioDePonto.Models;
using WEB_RelogioDePonto.Services;
using WEB_RelogioDePonto.Views.ViewModels;

namespace WEB_RelogioDePonto.Controllers
{
    [Authorize(Roles = "Admin,Manager")]
    public class TimeBankController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly TimeBankCalculator _calculator;
        private readonly UserManager<IdentityUser> _userManager;
        private readonly ILogger<TimeBankController> _logger;

        public TimeBankController(
            ApplicationDbContext context,
            TimeBankCalculator calculator,
            UserManager<IdentityUser> userManager,
            ILogger<TimeBankController> logger)
        {
            _context = context;
            _calculator = calculator;
            _userManager = userManager;
            _logger = logger;
        }

        public async Task<IActionResult> Index(int? organizationId, int? departmentId = null)
        {
            var user = await _userManager.GetUserAsync(User);
            bool isAdmin = User.IsInRole("Admin");

            // 1. Determinar organização efectiva
            int? effectiveOrgId = isAdmin
                ? organizationId
                : (await _context.Employees
                    .IgnoreQueryFilters()
                    .AsNoTracking()
                    .FirstOrDefaultAsync(e => e.UserId == user!.Id))?.OrganizationId;

            // 2. IDs a excluir (Admins e Managers não aparecem na grelha)
            var roleNames = new[] { "Admin", "Manager" };
            var usersToExclude = await _context.UserRoles
                .Join(_context.Roles,
                    ur => ur.RoleId,
                    r => r.Id,
                    (ur, r) => new { ur.UserId, r.Name })
                .Where(x => roleNames.Contains(x.Name))
                .Select(x => x.UserId)
                .Distinct()
                .ToListAsync();

            // 3. Dropdowns
            var orgs = await _context.Organizations.ToListAsync();
            ViewBag.OrganizationsList = orgs
                .Select(o => new SelectListItem
                {
                    Value = o.Id.ToString(),
                    Text = o.Name,
                    Selected = (o.Id == organizationId)
                }).ToList();

            var deptQuery = _context.Employees
                .IgnoreQueryFilters()
                .Where(e => e.DepartmentId.HasValue);

            if (effectiveOrgId.HasValue)
                deptQuery = deptQuery.Where(e => e.OrganizationId == effectiveOrgId.Value);

            var deps = await deptQuery
                .Select(e => new { e.DepartmentId, e.Department!.Name })
                .Distinct()
                .OrderBy(d => d.Name)
                .ToListAsync();

            var deptList = new List<SelectListItem>
            {
                new SelectListItem
                {
                    Value    = "",
                    Text     = "-- Todos os Departamentos --",
                    Selected = !departmentId.HasValue
                }
            };
            deptList.AddRange(deps.Select(d => new SelectListItem
            {
                Value = d.DepartmentId.ToString(),
                Text = d.Name ?? "Sem Nome",
                Selected = (d.DepartmentId == departmentId)
            }));

            ViewBag.DepartmentsList = deptList;
            ViewBag.OrgSelecionada = effectiveOrgId;
            ViewBag.DeptSelecionado = departmentId;

            // 4. Colaboradores
            var query = _context.Employees
                .Include(e => e.Department)
                .IgnoreQueryFilters()
                .AsNoTracking()
                .Where(e => e.UserId != null && !usersToExclude.Contains(e.UserId));

            if (effectiveOrgId.HasValue)
                query = query.Where(e => e.OrganizationId == effectiveOrgId.Value);

            if (departmentId.HasValue)
                query = query.Where(e => e.DepartmentId == departmentId.Value);

            var colaboradores = await query.ToListAsync();
            var empIds = colaboradores.Select(e => e.Id).ToList();

            // 5. Intervalo de datas — margem de +1 dia para apanhar picagens em UTC no último dia
            DateTime fim = DateTime.Today.AddDays(1);
            DateTime inicio = DateTime.Today.AddDays(-30);

            // 6. Picagens do período
            var todasPicagens = await _context.TimeClockEntries
                .IgnoreQueryFilters()
                .AsNoTracking()
                .Where(t => empIds.Contains(t.EmployeeId)
                         && t.EntryDateTime >= inicio
                         && t.EntryDateTime <= fim)
                .ToListAsync();

            // 7. Anomalias do período
            var todasAnomalias = await _context.Anomalies
                .IgnoreQueryFilters()
                .AsNoTracking()
                .Where(a => a.StartDate.Date <= fim.Date
                         && a.EndDate.Date >= inicio.Date
                         && empIds.Contains(a.EmployeeId ?? 0))
                .ToListAsync();

            // 8. Calcular e mapear para ViewModel
            var modelList = colaboradores.Select(emp =>
            {
                var picagens = todasPicagens.Where(p => p.EmployeeId == emp.Id).ToList();
                var anomaliasDoEmp = todasAnomalias.Where(a => a.EmployeeId == emp.Id).ToList();

                // Log de diagnóstico — aparece no Output do Visual Studio
                _logger.LogWarning(
                    "[TimeBank] {Nome} (ID {Id}) → {Count} picagens carregadas no período.",
                    emp.FullName, emp.Id, picagens.Count);

                var (saldo, totalTrabalhado) = _calculator.CalcularEmMemoria(
                    picagens, anomaliasDoEmp, inicio, fim);

                return new TimeBankRowViewModel
                {
                    Codigo = emp.EmployeeNumber,
                    Nome = emp.FullName,
                    Local = emp.Department?.Name ?? "N/A",
                    SaldoHoras = $"{(saldo < TimeSpan.Zero ? "-" : "+")}" +
                                 $"{(int)Math.Abs(saldo.TotalHours):00}:{Math.Abs(saldo.Minutes):D2}",
                    TotalHorasTrabalhadas =
                                 $"{(int)totalTrabalhado.TotalHours:00}:{totalTrabalhado.Minutes:D2}",
                    IsNegative = saldo < TimeSpan.Zero
                };
            }).ToList();

            return View("~/Views/Admin/TimeBank/Index.cshtml", modelList);
        }
    }
}
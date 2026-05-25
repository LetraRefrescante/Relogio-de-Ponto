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

        public TimeBankController(ApplicationDbContext context, TimeBankCalculator calculator, UserManager<IdentityUser> userManager, ILogger<TimeBankController> logger)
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

            // 1. Determinar Organização
            int? effectiveOrgId = isAdmin ? organizationId : (await _context.Employees.FirstOrDefaultAsync(e => e.UserId == user!.Id))?.OrganizationId;

            // Lógica de Exclusão: Buscar IDs de quem é Admin ou Manager
            var roleNames = new[] { "Admin", "Manager" };
            var usersToExclude = await _context.UserRoles
                .Join(_context.Roles, ur => ur.RoleId, r => r.Id, (ur, r) => new { ur.UserId, r.Name })
                .Where(x => roleNames.Contains(x.Name))
                .Select(x => x.UserId)
                .ToListAsync();

            // 2. Preparar Filtros
            var orgs = await _context.Organizations.ToListAsync();
            ViewBag.OrganizationsList = orgs.Select(o => new SelectListItem
            {
                Value = o.Id.ToString(),
                Text = o.Name,
                Selected = (o.Id == organizationId)
            }).ToList();

            // Buscar Departamentos únicos vinculados aos colaboradores
            var deps = await _context.Employees
                .IgnoreQueryFilters()
                .Where(e => e.DepartmentId.HasValue)
                .Select(e => new { e.DepartmentId, e.Department!.Name })
                .Distinct()
                .OrderBy(d => d.Name)
                .ToListAsync();

            var deptList = new List<SelectListItem> {
        new SelectListItem { Value = "", Text = "-- Todos os Departamentos --", Selected = !departmentId.HasValue }
    };
            deptList.AddRange(deps.Select(d => new SelectListItem
            {
                Value = d.DepartmentId.ToString(),
                Text = d.Name ?? "Sem Nome",
                Selected = (d.DepartmentId == departmentId)
            }));
            ViewBag.DepartmentsList = deptList;

            ViewBag.OrgSelecionada = effectiveOrgId;
            ViewBag.DeptSelecionado = departmentId; // Agora é int?

            // 3. Buscar Colaboradores (Excluindo Admins/Managers)
            var query = _context.Employees
                    .Include(e => e.Department) // Garante que o objeto Department está carregado
                    .AsNoTracking()
                    .IgnoreQueryFilters()
                    .Where(e => e.UserId != null && !usersToExclude.Contains(e.UserId));

            if (effectiveOrgId.HasValue) query = query.Where(e => e.OrganizationId == effectiveOrgId);
            if (departmentId.HasValue) query = query.Where(e => e.DepartmentId == departmentId);

            var colaboradores = await query.ToListAsync();
            var empIds = colaboradores.Select(e => e.Id).ToList();

            // 4. Buscar Dados em Massa
            DateTime inicio = DateTime.Today.AddDays(-30);
            DateTime fim = DateTime.Today;

            var todasPicagens = await _context.TimeClockEntries
                .AsNoTracking()
                .Where(t => empIds.Contains(t.EmployeeId) && t.EntryDateTime >= inicio)
                .ToListAsync();

            var todasAusencias = await _context.TimeOffs
                .AsNoTracking()
                .Where(t => t.StartDate.Date <= fim && t.EndDate.Date >= inicio)
                .ToListAsync();

            // 5. Mapear para ViewModel
            var modelList = colaboradores.Select(emp => {
                var picagens = todasPicagens.Where(p => p.EmployeeId == emp.Id).ToList();
                var ausencias = todasAusencias.Where(a => a.EmployeeId == emp.Id).ToList();

                var (saldo, totalTrabalhado) = _calculator.CalcularEmMemoria(picagens, ausencias, inicio, fim);

                return new TimeBankRowViewModel
                {
                    Codigo = emp.EmployeeNumber,
                    Nome = emp.FullName,
                    // Acesso seguro ao nome do departamento
                    Local = emp.Department?.Name ?? "N/A",
                    SaldoHoras = $"{(saldo < TimeSpan.Zero ? "-" : "+")}{Math.Abs(saldo.TotalHours):00}:{saldo.Minutes:D2}",
                    TotalHorasTrabalhadas = $"{(int)totalTrabalhado.TotalHours:00}:{totalTrabalhado.Minutes:D2}",
                    IsNegative = saldo < TimeSpan.Zero
                };
            }).ToList();

            return View("~/Views/Admin/TimeBank/Index.cshtml", modelList);
        }
    }
}
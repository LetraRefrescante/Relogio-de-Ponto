using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System;
using System.Linq;
using System.Threading.Tasks;
using WEB_RelogioDePonto.Data;
using WEB_RelogioDePonto.Models;

namespace WEB_RelogioDePonto.Controllers
{
    [Authorize(Roles = "Admin,Manager")]
    public class AdminController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly UserManager<IdentityUser> _userManager;

        public AdminController(ApplicationDbContext context, UserManager<IdentityUser> userManager)
        {
            _context = context;
            _userManager = userManager;
        }

        public async Task<IActionResult> Index()
        {
            var hoje = DateTimeOffset.UtcNow.Date;
            var ontem = DateTimeOffset.UtcNow.AddDays(-1).Date;

            // 1. Descobrir o ID do Utilizador Identity logado
            var userId = _userManager.GetUserId(User);
            if (string.IsNullOrEmpty(userId)) return Challenge();

            // 2. Descobrir a que organização pertence este utilizador
            var currentEmployee = await _context.Employees
                .IgnoreQueryFilters()
                .AsNoTracking()
                .FirstOrDefaultAsync(e => e.UserId == userId);

            // SEGURANÇA: Se for Manager mas não tiver Employee, bloqueamos o acesso
            if (User.IsInRole("Manager") && !User.IsInRole("Admin") && currentEmployee == null)
            {
                return Forbid();
            }

            var employeeQuery = _context.Employees.IgnoreQueryFilters().AsQueryable();
            var timeClockQuery = _context.TimeClockEntries.IgnoreQueryFilters().AsQueryable();

            // Filtro manual seguro
            if (User.IsInRole("Manager") && !User.IsInRole("Admin") && currentEmployee != null)
            {
                var orgId = currentEmployee.OrganizationId;
                employeeQuery = employeeQuery.Where(e => e.OrganizationId == orgId);
                timeClockQuery = timeClockQuery.Where(t => t.OrganizationId == orgId);
            }

            // 1. Total Colaboradores Ativos
            ViewBag.TotalEmployees = await employeeQuery.CountAsync(e => e.IsActive);

            // 2. Em Trabalho Agora (CORRIGIDO: Processamento em memória para evitar erro SQL)
            var entriesHoje = await timeClockQuery
                .Where(t => t.EntryDateTime.Date == hoje)
                .ToListAsync();

            ViewBag.WorkingNow = entriesHoje
                .GroupBy(t => t.EmployeeId)
                .Count(g => g.OrderByDescending(t => t.EntryDateTime).FirstOrDefault()?.EntryType == EntryType.ClockIn);

            // 3. Alertas: Saídas pendentes de ontem
            var queryOntem = timeClockQuery.Where(t => t.EntryDateTime.Date == ontem);

            var inOntem = await queryOntem
                .Where(t => t.EntryType == EntryType.ClockIn)
                .Select(t => t.EmployeeId)
                .Distinct()
                .ToListAsync();

            var outOntem = await queryOntem
                .Where(t => t.EntryType == EntryType.ClockOut)
                .Select(t => t.EmployeeId)
                .Distinct()
                .ToListAsync();

            ViewBag.AlertasSaida = inOntem.Except(outOntem).Count();

            // 4. Últimas 10 picagens para a tabela
            var ultimasPicagens = await timeClockQuery
                .Include(t => t.Employee)
                .Include(t => t.WorkLocation)
                .OrderByDescending(t => t.EntryDateTime)
                .Take(10)
                .ToListAsync();

            return View(ultimasPicagens);
        }
    }
}
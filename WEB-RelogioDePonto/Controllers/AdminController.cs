using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using WEB_RelogioDePonto.Data;
using WEB_RelogioDePonto.Models;

namespace WEB_RelogioDePonto.Controllers
{
    [Authorize(Roles = "Admin,Manager")]
    public class AdminController : Controller
    {
        private readonly ApplicationDbContext _context;

        public AdminController(ApplicationDbContext context) => _context = context;

        public async Task<IActionResult> Index()
        {
            var hoje = DateTimeOffset.UtcNow.Date;
            var ontem = DateTimeOffset.UtcNow.AddDays(-1).Date;

            // ==============================================================================
            // GRAÇAS AOS TEUS FILTROS GLOBAIS:
            // - Se for Admin: O EF Core desativa o filtro e traz os dados de TODAS as empresas.
            // - Se for Manager: O EF Core injeta automaticamente o OrganizationId correto aqui!
            // ==============================================================================

            // 1. Total Colaboradores Ativos (Filtrado automaticamente por Empresa se for Manager)
            ViewBag.TotalEmployees = await _context.Employees.CountAsync(e => e.IsActive);

            // 2. Em Trabalho Agora (Filtrado automaticamente por Empresa se for Manager)
            var entriesHoje = await _context.TimeClockEntries
                .Where(t => t.EntryDateTime.Date == hoje)
                .ToListAsync();

            ViewBag.WorkingNow = entriesHoje
                .GroupBy(t => t.EmployeeId)
                .Count(g => g.OrderByDescending(t => t.EntryDateTime).FirstOrDefault()?.EntryType == EntryType.ClockIn);

            // 3. Alertas: Saídas pendentes de ontem (Filtrado automaticamente por Empresa se for Manager)
            var queryOntem = _context.TimeClockEntries
                .Where(t => t.EntryDateTime.Date == ontem);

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

            // 4. Últimas 10 picagens para a tabela (Filtrado automaticamente por Empresa se for Manager)
            var ultimasPicagens = await _context.TimeClockEntries
                .Include(t => t.Employee)
                .Include(t => t.WorkLocation)
                .OrderByDescending(t => t.EntryDateTime)
                .Take(10)
                .ToListAsync();

            return View(ultimasPicagens);
        }
    }
}
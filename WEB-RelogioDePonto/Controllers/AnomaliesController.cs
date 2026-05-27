using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using WEB_RelogioDePonto.Data;
using WEB_RelogioDePonto.Models;

namespace WEB_RelogioDePonto.Controllers
{
    [Route("Admin/[controller]")]
    public class AnomaliesController : Controller
    {
        private readonly ApplicationDbContext _context;

        public AnomaliesController(ApplicationDbContext context)
        {
            _context = context;
        }

        // --- INDEX ---
        [HttpGet]
        [Route("")]
        [Route("Index")]
        public async Task<IActionResult> Index(ApprovalStatus? status, int? employeeId)
        {
            var query = _context.Anomalies
                .IgnoreQueryFilters()
                .Include(a => a.Employee)
                .AsQueryable();

            if (status.HasValue)
            {
                query = query.Where(a => a.Status == status);
            }

            if (employeeId.HasValue)
            {
                query = query.Where(a => a.EmployeeId == employeeId);
            }

            var anomalies = await query.OrderByDescending(a => a.StartDate).ToListAsync();

            var allEmployees = await _context.Employees
                .IgnoreQueryFilters()
                .ToListAsync();

            ViewBag.Employees = new SelectList(allEmployees, "Id", "FullName", employeeId);
            ViewBag.CurrentStatus = status;

            return View("~/Views/Admin/Anomalies/Index.cshtml", anomalies);
        }

        // --- JUSTIFY (GET) ---
        [HttpGet("Justify/{id?}")]
        public async Task<IActionResult> Justify(int? id)
        {
            if (id == null) return NotFound();

            // Ignora os filtros para garantir que encontra a anomalia a ser editada
            var anomaly = await _context.Anomalies
                .IgnoreQueryFilters()
                .Include(a => a.Employee)
                .FirstOrDefaultAsync(m => m.Id == id);

            if (anomaly == null) return NotFound();

            if (anomaly.Status == ApprovalStatus.Approved)
            {
                TempData["Error"] = "Esta anomalia já foi aprovada e não pode ser alterada.";
                return RedirectToAction(nameof(Index));
            }

            return View("~/Views/Admin/Anomalies/Justify.cshtml", anomaly);
        }

        // --- JUSTIFY (POST) ---
        [HttpPost("Justify/{id}")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Justify(int id, AnomalyType type, string description)
        {
            // Substituído FindAsync por FirstOrDefaultAsync com IgnoreQueryFilters para contornar o filtro global no POST
            var anomaly = await _context.Anomalies
                .IgnoreQueryFilters()
                .FirstOrDefaultAsync(a => a.Id == id);

            if (anomaly == null) return NotFound();

            if (string.IsNullOrWhiteSpace(description))
            {
                ModelState.AddModelError("Description", "A descrição/justificação é obrigatória.");
                return View("~/Views/Admin/Anomalies/Justify.cshtml", anomaly);
            }

            try
            {
                anomaly.Type = type;
                anomaly.Description = description;
                anomaly.Status = ApprovalStatus.Pending;

                _context.Update(anomaly);
                await _context.SaveChangesAsync();

                TempData["Success"] = "Justificação submetida com sucesso. Aguarda aprovação.";
                return RedirectToAction(nameof(Index));
            }
            catch (DbUpdateConcurrencyException)
            {
                if (!await _context.Anomalies.IgnoreQueryFilters().AnyAsync(e => e.Id == id)) return NotFound();
                else throw;
            }
        }

        // --- APROVAR ---
        [HttpPost("Approve/{id}")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Approve(int id)
        {
            var anomaly = await _context.Anomalies
                .IgnoreQueryFilters()
                .FirstOrDefaultAsync(a => a.Id == id);

            if (anomaly == null) return NotFound();

            anomaly.Status = ApprovalStatus.Approved;

            // <--------------------------------------------- Chamar o motor de cálculo do Banco de Horas aqui no futuro

            _context.Update(anomaly);
            await _context.SaveChangesAsync();

            TempData["Success"] = "Anomalia aprovada com sucesso!";
            return RedirectToAction(nameof(Index));
        }

        // --- REJEITAR ---
        [HttpPost("Reject/{id}")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Reject(int id)
        {
            var anomaly = await _context.Anomalies
                .IgnoreQueryFilters()
                .FirstOrDefaultAsync(a => a.Id == id);

            if (anomaly == null) return NotFound();

            anomaly.Status = ApprovalStatus.Rejected;

            _context.Update(anomaly);
            await _context.SaveChangesAsync();

            TempData["Error"] = "Justificação rejeitada.";
            return RedirectToAction(nameof(Index));
        }
    }
}
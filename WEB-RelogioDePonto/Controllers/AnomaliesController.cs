using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using WEB_RelogioDePonto.Data;
using WEB_RelogioDePonto.Models;
using WEB_RelogioDePonto.Services;

namespace WEB_RelogioDePonto.Controllers
{
    [Route("Admin/[controller]")]
    public class AnomaliesController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly AnomalyScannerService _scanner;

        public AnomaliesController(ApplicationDbContext context, AnomalyScannerService scanner)
        {
            _context = context;
            _scanner = scanner;
        }

        [HttpGet]
        public async Task<IActionResult> Index(ApprovalStatus? status, int? employeeId)
        {
            // Se foi selecionado um funcionário, força a verificação de anomalias do dia atual
            if (employeeId.HasValue)
            {
                await _scanner.ScanEmployeeDay(employeeId.Value, DateTime.Today);
            }

            var query = _context.Anomalies
                .IgnoreQueryFilters()
                .Include(a => a.Employee)
                .AsQueryable();

            if (status.HasValue) query = query.Where(a => a.Status == status);
            if (employeeId.HasValue) query = query.Where(a => a.EmployeeId == employeeId);

            var anomalies = await query.OrderByDescending(a => a.StartDate).ToListAsync();

            // Popula o dropdown
            var allEmployees = await _context.Employees.IgnoreQueryFilters().ToListAsync();
            ViewBag.Employees = new SelectList(allEmployees, "Id", "FullName", employeeId);

            return View("~/Views/Admin/Anomalies/Index.cshtml", anomalies);
        }

        [HttpGet("Justify/{id}")]
        public async Task<IActionResult> Justify(int id)
        {
            var anomaly = await _context.Anomalies.IgnoreQueryFilters().Include(a => a.Employee).FirstOrDefaultAsync(m => m.Id == id);
            if (anomaly == null) return NotFound();
            return View("~/Views/Admin/Anomalies/Justify.cshtml", anomaly);
        }

        [HttpPost("Justify/{id}")]
        public async Task<IActionResult> Justify(int id, AnomalyType type, string description)
        {
            var anomaly = await _context.Anomalies.IgnoreQueryFilters().FirstOrDefaultAsync(a => a.Id == id);
            if (anomaly == null) return NotFound();

            anomaly.Type = type;
            anomaly.Description = description;
            anomaly.Status = ApprovalStatus.Pending;

            _context.Update(anomaly);
            await _context.SaveChangesAsync();
            return RedirectToAction(nameof(Index));
        }

        [HttpPost("Approve/{id}")]
        public async Task<IActionResult> Approve(int id)
        {
            await UpdateStatus(id, ApprovalStatus.Approved);
            return RedirectToAction(nameof(Index));
        }

        [HttpPost("Reject/{id}")]
        public async Task<IActionResult> Reject(int id)
        {
            await UpdateStatus(id, ApprovalStatus.Rejected);
            return RedirectToAction(nameof(Index));
        }

        private async Task UpdateStatus(int id, ApprovalStatus status)
        {
            var anomaly = await _context.Anomalies.IgnoreQueryFilters().FirstOrDefaultAsync(a => a.Id == id);
            if (anomaly != null)
            {
                anomaly.Status = status;
                await _context.SaveChangesAsync();
            }
        }
    }
}
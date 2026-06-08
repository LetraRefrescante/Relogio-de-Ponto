using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using WEB_RelogioDePonto.Data;
using WEB_RelogioDePonto.Models;
using WEB_RelogioDePonto.Services;

namespace WEB_RelogioDePonto.Controllers
{
    [Authorize(Roles = "Admin,Manager")]
    [Route("Admin/[controller]")]
    public class AnomaliesController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly AnomalyScannerService _scanner;
        private readonly UserManager<IdentityUser> _userManager;

        public AnomaliesController(ApplicationDbContext context, AnomalyScannerService scanner, UserManager<IdentityUser> userManager)
        {
            _context = context;
            _scanner = scanner;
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

        private async Task<bool> CheckManagerPermission(int anomalyId)
        {
            if (User.IsInRole("Admin")) return true;

            if (User.IsInRole("Manager"))
            {
                var orgId = await GetLoggedUserOrganizationId();
                if (orgId == null) return false;

                var anomaly = await _context.Anomalies
                    .IgnoreQueryFilters()
                    .Include(a => a.Employee)
                    .AsNoTracking()
                    .FirstOrDefaultAsync(a => a.Id == anomalyId);

                return anomaly?.Employee?.OrganizationId == orgId;
            }

            return false;
        }

        // --- INDEX ---

        [HttpGet]
        public async Task<IActionResult> Index(ApprovalStatus? status, int? employeeId)
        {
            var managerOrgId = await GetLoggedUserOrganizationId();

            // Obter IDs de gestores/admins para excluir do scan e da listagem
            var admins = await _userManager.GetUsersInRoleAsync("Admin");
            var managers = await _userManager.GetUsersInRoleAsync("Manager");
            var managementUserIds = admins.Select(u => u.Id)
                                          .Concat(managers.Select(u => u.Id))
                                          .ToList();

            // --- Scan do dia atual ---
            if (employeeId.HasValue)
            {
                await _scanner.ScanEmployeeDay(employeeId.Value, DateTime.Today);
            }
            else
            {
                // Scan para todos os colaboradores visíveis (exclui gestores/admins)
                var employeesToScan = await _context.Employees
                    .IgnoreQueryFilters()
                    .AsNoTracking()
                    .Where(e => string.IsNullOrEmpty(e.UserId) || !managementUserIds.Contains(e.UserId))
                    .Where(e => !User.IsInRole("Manager") || User.IsInRole("Admin") || e.OrganizationId == managerOrgId)
                    .Select(e => e.Id)
                    .ToListAsync();

                foreach (var id in employeesToScan)
                    await _scanner.ScanAllDaysForEmployee(id);
            }

            // --- Query de anomalias ---
            var query = _context.Anomalies
                .IgnoreQueryFilters()
                .Include(a => a.Employee)
                .AsQueryable();

            if (User.IsInRole("Manager") && !User.IsInRole("Admin"))
            {
                if (managerOrgId == null)
                {
                    TempData["Error"] = "A sua conta de gestor não está vinculada a nenhuma organização.";
                    return View("~/Views/Admin/Anomalies/Index.cshtml", new List<Anomalies>());
                }
                query = query.Where(a => a.Employee!.OrganizationId == managerOrgId);
            }

            if (status.HasValue) query = query.Where(a => a.Status == status);
            if (employeeId.HasValue) query = query.Where(a => a.EmployeeId == employeeId);

            var anomalies = await query.OrderByDescending(a => a.StartDate).ToListAsync();

            // --- Dropdown de colaboradores (exclui gestores/admins) ---
            var employeeQuery = _context.Employees
                .IgnoreQueryFilters()
                .Where(e => string.IsNullOrEmpty(e.UserId) || !managementUserIds.Contains(e.UserId))
                .AsQueryable();

            if (User.IsInRole("Manager") && !User.IsInRole("Admin") && managerOrgId != null)
                employeeQuery = employeeQuery.Where(e => e.OrganizationId == managerOrgId);

            var allEmployees = await employeeQuery.OrderBy(e => e.FullName).ToListAsync();
            ViewBag.Employees = new SelectList(allEmployees, "Id", "FullName", employeeId);

            return View("~/Views/Admin/Anomalies/Index.cshtml", anomalies);
        }

        // --- SINCRONIZAÇÃO HISTÓRICA POR INTERVALO DE DATAS ---

        [HttpPost("ForceHistoricalScan")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ForceHistoricalScan(DateTime startDate, DateTime endDate)
        {
            if (startDate > endDate)
            {
                TempData["Error"] = "A data de início não pode ser superior à data de fim.";
                return RedirectToAction(nameof(Index));
            }

            var managerOrgId = await GetLoggedUserOrganizationId();

            if (User.IsInRole("Manager") && !User.IsInRole("Admin") && managerOrgId == null)
            {
                TempData["Error"] = "A sua conta de gestor não está vinculada a nenhuma organização.";
                return RedirectToAction(nameof(Index));
            }

            // Filtrar utilizadores de gestão para não gerar falsas anomalias para eles
            var admins = await _userManager.GetUsersInRoleAsync("Admin");
            var managers = await _userManager.GetUsersInRoleAsync("Manager");
            var managementUserIds = admins.Select(u => u.Id).Concat(managers.Select(u => u.Id)).ToList();

            // Seleciona os colaboradores baseando-se no papel (Admin vê todos, Manager apenas os da sua Organização)
            var employeesToScan = await _context.Employees
                .IgnoreQueryFilters()
                .AsNoTracking()
                .Where(e => string.IsNullOrEmpty(e.UserId) || !managementUserIds.Contains(e.UserId))
                .Where(e => !User.IsInRole("Manager") || User.IsInRole("Admin") || e.OrganizationId == managerOrgId)
                .Select(e => e.Id)
                .ToListAsync();

            if (!employeesToScan.Any())
            {
                TempData["Error"] = "Nenhum colaborador elegível encontrado para processamento.";
                return RedirectToAction(nameof(Index));
            }

            // Executa a varredura no intervalo de datas no teu serviço
            foreach (var id in employeesToScan)
            {
                await _scanner.ScanDateRangeForEmployee(id, startDate, endDate);
            }

            TempData["Success"] = $"Sincronização histórica concluída com sucesso de {startDate:dd/MM/yyyy} a {endDate:dd/MM/yyyy}!";
            return RedirectToAction(nameof(Index));
        }

        // --- JUSTIFICAR ---
        [HttpGet("Justify/{id}")]
        public async Task<IActionResult> Justify(int id)
        {
            var isAuthorized = await CheckManagerPermission(id);
            if (!isAuthorized)
            {
                TempData["Error"] = "Acesso negado. Esta anomalia pertence a outra organização.";
                return RedirectToAction(nameof(Index));
            }

            var anomaly = await _context.Anomalies
                .IgnoreQueryFilters()
                .Include(a => a.Employee)
                .FirstOrDefaultAsync(m => m.Id == id);

            if (anomaly == null) return NotFound();
            return View("~/Views/Admin/Anomalies/Justify.cshtml", anomaly);
        }

        [HttpPost("Justify/{id}")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Justify(int id, AnomalyType type, string description)
        {
            var isAuthorized = await CheckManagerPermission(id);
            if (!isAuthorized) return Forbid();

            var anomaly = await _context.Anomalies.IgnoreQueryFilters().FirstOrDefaultAsync(a => a.Id == id);
            if (anomaly == null) return NotFound();

            anomaly.Type = type;
            anomaly.Description = description;
            anomaly.Status = ApprovalStatus.Pending;

            _context.Update(anomaly);
            await _context.SaveChangesAsync();

            TempData["Success"] = "Justificação submetida com sucesso!";
            return RedirectToAction(nameof(Index));
        }

        // --- APROVAR / REJEITAR ---
        [HttpPost("Approve/{id}")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Approve(int id)
        {
            var isAuthorized = await CheckManagerPermission(id);
            if (!isAuthorized)
            {
                TempData["Error"] = "Acesso negado.";
                return RedirectToAction(nameof(Index));
            }

            await UpdateStatus(id, ApprovalStatus.Approved);
            TempData["Success"] = "Anomalia aprovada com sucesso.";
            return RedirectToAction(nameof(Index));
        }

        [HttpPost("Reject/{id}")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Reject(int id)
        {
            var isAuthorized = await CheckManagerPermission(id);
            if (!isAuthorized)
            {
                TempData["Error"] = "Acesso negado.";
                return RedirectToAction(nameof(Index));
            }

            await UpdateStatus(id, ApprovalStatus.Rejected);
            TempData["Success"] = "Justificação rejeitada.";
            return RedirectToAction(nameof(Index));
        }

        // --- ATUALIZAR STATUS ---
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
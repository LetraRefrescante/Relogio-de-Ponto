using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Threading.Tasks;
using WEB_RelogioDePonto.Data;
using WEB_RelogioDePonto.Models;
using WEB_RelogioDePonto.Services;

namespace WEB_RelogioDePonto.Controllers
{
    [Authorize(Roles = "Admin,Manager")]
    public class TimeOffController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly UserManager<IdentityUser> _userManager;
        private readonly TimeOffService _timeOffService;

        public TimeOffController(ApplicationDbContext context, UserManager<IdentityUser> userManager, TimeOffService timeOffService)
        {
            _context = context;
            _userManager = userManager;
            _timeOffService = timeOffService;
        }

        // --- INDEX ---
        public async Task<IActionResult> Index()
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null) return Challenge();

            bool isAdmin = User.IsInRole("Admin");
            int effectiveOrgId = 0;

            if (!isAdmin)
            {
                var currentEmployee = await _context.Employees
                    .IgnoreQueryFilters()
                    .AsNoTracking()
                    .FirstOrDefaultAsync(e => e.UserId == user.Id);

                if (currentEmployee == null)
                    return Forbid("Gestor não possui um perfil de colaborador associado.");

                effectiveOrgId = currentEmployee.OrganizationId;
            }
            else
            {
                var firstOrg = await _context.Organizations.AsNoTracking().FirstOrDefaultAsync();
                effectiveOrgId = firstOrg?.Id ?? 0;
            }

            var requests = await _timeOffService.GetRequestsByOrganizationAsync(effectiveOrgId, isAdmin);

            return View("~/Views/Admin/TimeOff/Index.cshtml", requests);
        }

        // --- ATUALIZAR ESTADO ---
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdateStatus(int id, ApprovalStatus status, string? managerNotes)
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null) return Challenge();

            bool isAdmin = User.IsInRole("Admin");
            int effectiveOrgId = 0;

            var targetRequest = await _context.TimeOffs
                .IgnoreQueryFilters()
                .FirstOrDefaultAsync(t => t.Id == id);

            if (targetRequest == null) return NotFound("Pedido não encontrado.");

            if (!isAdmin)
            {
                var currentEmployee = await _context.Employees
                    .IgnoreQueryFilters()
                    .AsNoTracking()
                    .FirstOrDefaultAsync(e => e.UserId == user.Id);

                if (currentEmployee == null || currentEmployee.OrganizationId != targetRequest.OrganizationId)
                    return Forbid("Não tem permissão para alterar pedidos de outra organização.");

                effectiveOrgId = currentEmployee.OrganizationId;
            }
            else
            {
                effectiveOrgId = targetRequest.OrganizationId;
            }

            var success = await _timeOffService.UpdateStatusAsync(id, effectiveOrgId, status, managerNotes ?? string.Empty);

            if (!success) return Forbid("Não foi possível processar a alteração do estado.");

            TempData["Success"] = $"Pedido atualizado para {status} com sucesso.";
            return RedirectToAction(nameof(Index));
        }
    }
}
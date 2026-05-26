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

        // 1. LISTAGEM DE PEDIDOS (Index)
        public async Task<IActionResult> Index()
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null) return Challenge();

            bool isAdmin = User.IsInRole("Admin");
            int effectiveOrgId = 0;

            // Se for Manager (Gestor), ele OBRIGATORIAMENTE precisa de filtrar pela sua Organização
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
                // SE FOR ADMIN: 
                // Se o teu sistema for Single-Tenant (apenas 1 empresa) ou se o Admin puder ver tudo,
                // passamos 0 ou tentamos procurar a primeira organização disponível para não falhar no Service.
                var firstOrg = await _context.Organizations.AsNoTracking().FirstOrDefaultAsync();
                effectiveOrgId = firstOrg?.Id ?? 0;
            }

            // ATENÇÃO: Garante que o teu TimeOffService está preparado para receber (effectiveOrgId, isAdmin).
            // Se 'isAdmin' for true, o teu Service deve ignorar o filtro do 'effectiveOrgId' e fazer um .ToListAsync() geral.
            var requests = await _timeOffService.GetRequestsByOrganizationAsync(effectiveOrgId, isAdmin);

            return View("~/Views/Admin/TimeOff/Index.cshtml", requests);
        }

        // 2. PROCESSAR APROVAÇÃO / REPROVAÇÃO (Post)
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdateStatus(int id, ApprovalStatus status, string? managerNotes)
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null) return Challenge();

            bool isAdmin = User.IsInRole("Admin");
            int effectiveOrgId = 0;

            // Procurar o pedido diretamente para saber a qual organização ele pertence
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
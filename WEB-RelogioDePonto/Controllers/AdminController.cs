using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System;
using System.Linq;
using System.Threading.Tasks;
using System.Collections.Generic;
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

            var userId = _userManager.GetUserId(User);
            if (string.IsNullOrEmpty(userId)) return Challenge();

            var currentEmployee = await _context.Employees
                .IgnoreQueryFilters()
                .AsNoTracking()
                .FirstOrDefaultAsync(e => e.UserId == userId);

            if (User.IsInRole("Manager") && !User.IsInRole("Admin") && currentEmployee == null)
            {
                return Forbid();
            }

            var orgId = currentEmployee?.OrganizationId;
            var isAdmin = User.IsInRole("Admin");

            // 1. CARREGAMENTO MANUAL DE DADOS
            var allEmployees = await _context.Employees.IgnoreQueryFilters().ToListAsync();
            var allLocations = await _context.WorkLocations.IgnoreQueryFilters().ToListAsync();
            var allReviews = await _context.AttendanceReviews
                .IgnoreQueryFilters()
                .Include(r => r.TimeClockEntry)
                .ToListAsync();

            // --- NOVA LÓGICA PARA EXCLUIR ADMINS E MANAGERS DA CONTAGEM ---
            // Identifica os IDs dos utilizadores que são Admin ou Manager
            var privilegedRoleIds = await _context.Roles
                .Where(r => r.Name == "Admin" || r.Name == "Manager")
                .Select(r => r.Id)
                .ToListAsync();

            var privilegedUserIds = await _context.UserRoles
                .Where(ur => privilegedRoleIds.Contains(ur.RoleId))
                .Select(ur => ur.UserId)
                .ToListAsync();
            // -------------------------------------------------------------

            var allEntries = await _context.TimeClockEntries
                .IgnoreQueryFilters()
                .OrderByDescending(t => t.EntryDateTime)
                .ToListAsync();

            var filteredEntries = isAdmin
                ? allEntries
                : allEntries.Where(e => e.OrganizationId == orgId).ToList();

            foreach (var entry in filteredEntries)
            {
                entry.Employee = allEmployees.FirstOrDefault(e => e.Id == entry.EmployeeId);
                entry.WorkLocation = allLocations.FirstOrDefault(l => l.Id == entry.WorkLocationId);
            }
            // --- CÁLCULOS OTIMIZADOS ---

            // Identificar colaboradores ativos (sem Admins/Managers)
            var colaboradoresAtivos = isAdmin
                ? allEmployees.Where(e => e.IsActive && !privilegedUserIds.Contains(e.UserId ?? string.Empty)).ToList()
                : allEmployees.Where(e => e.OrganizationId == orgId && e.IsActive && !privilegedUserIds.Contains(e.UserId ?? string.Empty)).ToList();

            // 1. Total Colaboradores Ativos
            ViewBag.TotalEmployees = colaboradoresAtivos.Count;

            // 2. Em Trabalho Agora
            var entriesHoje = filteredEntries.Where(t => t.EntryDateTime.Date == hoje).ToList();

            ViewBag.WorkingNow = entriesHoje
                .GroupBy(t => t.EmployeeId)
                .Count(g =>
                {
                    // Pega na última picagem deste colaborador
                    var ultimaPicagem = g.OrderByDescending(t => t.EntryDateTime).FirstOrDefault();

                    if (ultimaPicagem == null) return false;

                    // Verifica a situação desta picagem
                    var review = allReviews.FirstOrDefault(r => r.TimeClockEntryId == ultimaPicagem.Id);

                    // Está em trabalho se for uma Entrada (ClockIn) E não estiver Rejeitada
                    bool ehEntrada = ultimaPicagem.EntryType == EntryType.ClockIn;
                    bool naoFoiRejeitado = (review == null || review.Status != ApprovalStatus.Rejected);

                    return ehEntrada && naoFoiRejeitado;
                });

            // 3. Total Pendentes
            var totalComReviewPendente = isAdmin
                ? allReviews.Count(r => r.Status == ApprovalStatus.Pending)
                : allReviews.Count(r => r.Status == ApprovalStatus.Pending && r.TimeClockEntry?.OrganizationId == orgId);

            // Conta as picagens que NÃO têm nenhuma review na tabela (assumindo que são pendentes por omissão)
            var reviewIds = allReviews.Select(r => r.TimeClockEntryId).ToList();
            var totalSemReview = isAdmin
                ? filteredEntries.Count(e => !reviewIds.Contains(e.Id))
                : filteredEntries.Count(e => !reviewIds.Contains(e.Id) && e.OrganizationId == orgId);

            ViewBag.TotalPendentes = totalComReviewPendente + totalSemReview;

            // 4. Faltas Hoje 

            // 1. Quem não tem nenhuma entrada hoje
            var colaboradoresSemPonto = colaboradoresAtivos
                .Where(e => !entriesHoje.Any(t => t.EmployeeId == e.Id))
                .ToList();

            // 2. Quem tem entradas hoje, mas foram todas REJEITADAS
            var picagensHoje = filteredEntries.Where(t => t.EntryDateTime.Date == hoje).ToList();

            var colaboradoresComPicagemRejeitada = colaboradoresAtivos
                .Where(e => picagensHoje.Any(t => t.EmployeeId == e.Id)) // Tem picagens hoje
                .Where(e => {
                    // Verifica se todas as picagens deste colaborador hoje foram rejeitadas
                    var picagensDoColaborador = picagensHoje.Where(t => t.EmployeeId == e.Id);
                    return picagensDoColaborador.All(t =>
                        allReviews.Any(r => r.TimeClockEntryId == t.Id && r.Status == ApprovalStatus.Rejected));
                })
                .ToList();

            // 3. Unir ambos os grupos
            var colaboradoresFaltosos = colaboradoresSemPonto
                .Union(colaboradoresComPicagemRejeitada)
                .ToList();

            ViewBag.TotalFaltas = colaboradoresFaltosos.Count;
            ViewBag.ListaFaltosos = colaboradoresFaltosos;

            // 5. Últimas 10 picagens (Para a tabela)
            var ultimasPicagens = filteredEntries.Take(10).ToList();
            return View(ultimasPicagens);
        }
    }
}
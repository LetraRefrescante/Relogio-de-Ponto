using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using WEB_RelogioDePonto.Data;
using WEB_RelogioDePonto.Models;
using WEB_RelogioDePonto.ViewModels;

namespace WEB_RelogioDePonto.Controllers
{
    [Authorize(Roles = "Admin,Manager")]
    public class AttendanceController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly UserManager<IdentityUser> _userManager;

        public AttendanceController(ApplicationDbContext context, UserManager<IdentityUser> userManager)
        {
            _context = context;
            _userManager = userManager;
        }

        // --- MÉTODO AUXILIAR CENTRALIZADO ---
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

        // --- AÇÕES ---

        public async Task<IActionResult> Index(DateTime? start, DateTime? end)
        {
            var startDate = start ?? DateTime.Today.AddDays(-30);
            var endDate = end ?? DateTime.Today;

            // Query base de registos
            var query = _context.TimeClockEntries
                .IgnoreQueryFilters() 
                .AsNoTracking()
                .Include(t => t.Employee) 
                .Include(t => t.WorkLocation)
                .Where(t => t.EntryDateTime >= startDate && t.EntryDateTime <= endDate.AddDays(1));

            // Filtro por organização para Managers
            if (User.IsInRole("Manager") && !User.IsInRole("Admin"))
            {
                var orgId = await GetLoggedUserOrganizationId();

                // Se o gestor não tem organização, não pode ver nada
                if (orgId == null)
                {
                    ViewBag.DebugMsg = "Gestor sem organização associada (OrgID nulo).";
                    return View(new List<AttendanceEntryViewModel>());
                }

                query = query.Where(t => t.Employee != null && t.Employee.OrganizationId == orgId);
            }

            var entries = await query.OrderByDescending(t => t.EntryDateTime).ToListAsync();

            var entryIds = entries.Select(e => e.Id).ToList();
            var reviews = await _context.AttendanceReviews.AsNoTracking()
                .Where(r => entryIds.Contains(r.TimeClockEntryId)).ToListAsync();

            var result = entries.Select(e => new AttendanceEntryViewModel
            {
                Entry = e,
                Review = reviews.FirstOrDefault(r => r.TimeClockEntryId == e.Id) ??
                         new AttendanceReview { Status = ApprovalStatus.Pending, ManagerNotes = "" }
            }).ToList();

            return View(result);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Validate(int entryId, ApprovalStatus status, string notes)
        {
            var entry = await _context.TimeClockEntries
                .Include(t => t.Employee)
                .FirstOrDefaultAsync(t => t.Id == entryId);

            if (entry == null) return NotFound();

            // Proteção de segurança: Managers só validam a sua organização
            if (User.IsInRole("Manager") && !User.IsInRole("Admin"))
            {
                var orgId = await GetLoggedUserOrganizationId();
                if (orgId == null || entry.Employee?.OrganizationId != orgId)
                {
                    return Forbid(); // Acesso negado se tentar validar registo de outra organização
                }
            }

            var review = await _context.AttendanceReviews
                .FirstOrDefaultAsync(r => r.TimeClockEntryId == entryId);

            if (review == null)
            {
                review = new AttendanceReview { TimeClockEntryId = entryId };
                _context.AttendanceReviews.Add(review);
            }

            review.Status = status;
            review.ManagerNotes = notes;
            review.ValidatedByUserId = _userManager.GetUserId(User);
            review.ValidatedAt = DateTimeOffset.UtcNow;

            await _context.SaveChangesAsync();
            TempData["Success"] = "Validação registada com sucesso.";
            return RedirectToAction(nameof(Index));
        }

        public async Task<IActionResult> LiveStatus()
        {
            var query = _context.Employees.Where(e => e.IsActive).AsQueryable();

            if (User.IsInRole("Manager") && !User.IsInRole("Admin"))
            {
                var orgId = await GetLoggedUserOrganizationId();

                // Se gestor não tem organização, retorna vazio
                if (orgId == null) return View(new List<dynamic>());

                query = query.Where(e => e.OrganizationId == orgId);
            }

            var status = await query
                .Select(e => new {
                    Employee = e,
                    LastEntry = _context.TimeClockEntries
                        .Where(t => t.EmployeeId == e.Id)
                        .OrderByDescending(t => t.EntryDateTime)
                        .Select(t => new { t.Id, t.EntryType, t.EntryDateTime })
                        .FirstOrDefault()
                })
                .ToListAsync();

            return View(status);
        }
    }
}
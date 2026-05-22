using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using WEB_RelogioDePonto.Data;
using WEB_RelogioDePonto.Models;

namespace WEB_RelogioDePonto.Controllers
{
    [Authorize(Roles = "Admin,Manager")]
    public class TimeClockController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly UserManager<IdentityUser> _userManager;

        public TimeClockController(ApplicationDbContext context, UserManager<IdentityUser> userManager)
        {
            _context = context;
            _userManager = userManager;
        }

        // CORRIGIDO: Sincronizado com a mesma lógica segura do AttendanceController
        private async Task<bool> CanManageEntry(TimeClockEntry entry)
        {
            if (User.IsInRole("Admin")) return true;

            var userId = _userManager.GetUserId(User);
            if (string.IsNullOrEmpty(userId)) return false;

            var emp = await _context.Employees
                .IgnoreQueryFilters()
                .AsNoTracking()
                .FirstOrDefaultAsync(e => e.UserId == userId);

            if (emp == null) return false;

            // Fallback caso a propriedade Employee não tenha sido carregada pelo EF
            int? employeeOrgId = entry.Employee?.OrganizationId;
            if (employeeOrgId == null)
            {
                var directEmployee = await _context.Employees
                    .IgnoreQueryFilters()
                    .AsNoTracking()
                    .FirstOrDefaultAsync(e => e.Id == entry.EmployeeId);

                employeeOrgId = directEmployee?.OrganizationId;
            }

            return employeeOrgId != null && employeeOrgId == emp.OrganizationId;
        }

        [HttpGet]
        public async Task<IActionResult> Edit(int id)
        {
            var entry = await _context.TimeClockEntries
                .IgnoreQueryFilters()
                .Include(t => t.Employee)
                .Include(t => t.Review)
                .FirstOrDefaultAsync(t => t.Id == id);

            if (entry == null) return NotFound();

            if (!await CanManageEntry(entry)) return Forbid();

            int targetOrgId = entry.Employee?.OrganizationId ?? 0;
            if (targetOrgId == 0)
            {
                var directEmployee = await _context.Employees.IgnoreQueryFilters().AsNoTracking().FirstOrDefaultAsync(e => e.Id == entry.EmployeeId);
                targetOrgId = directEmployee?.OrganizationId ?? 0;
            }

            await PopulateDropdowns(targetOrgId, entry.EntryType, entry.WorkLocationId);

            return View("~/Views/Admin/TimeClock/EditTimeClock.cshtml", entry);

        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id, DateTime entryDateLocal, EntryType entryType, int workLocationId, string notes)
        {
            var entry = await _context.TimeClockEntries
                .IgnoreQueryFilters()
                .Include(t => t.Employee)
                .FirstOrDefaultAsync(t => t.Id == id);

            if (entry == null) return NotFound();
            if (!await CanManageEntry(entry)) return Forbid();

            entry.EntryDateTime = new DateTimeOffset(entryDateLocal, TimeSpan.Zero);
            entry.EntryType = entryType;
            entry.WorkLocationId = workLocationId;
            entry.Notes = notes ?? string.Empty;
            entry.Source = Source.Backoffice;

            var review = await _context.AttendanceReviews
                .IgnoreQueryFilters()
                .FirstOrDefaultAsync(r => r.TimeClockEntryId == id);

            if (review != null)
            {
                review.Status = ApprovalStatus.Pending;
                review.ManagerNotes = $"Editado em {DateTime.Now:dd/MM HH:mm} por {User.Identity!.Name}. Requer revalidação.";
                review.ValidatedByUserId = null;
                review.ValidatedAt = null;
            }

            await _context.SaveChangesAsync();
            TempData["Success"] = "Registo atualizado com sucesso.";
            return RedirectToAction("Index", "Attendance");
        }

        private async Task PopulateDropdowns(int orgId, EntryType selectedType, int? locId)
        {
            var locations = await _context.WorkLocations
                .IgnoreQueryFilters()
                .Where(w => w.OrganizationId == orgId && w.IsActive)
                .ToListAsync();

            ViewBag.WorkLocations = new SelectList(locations, "Id", "Name", locId);
            ViewBag.EntryTypes = new SelectList(Enum.GetValues<EntryType>()
                .Select(e => new { Value = e, Text = e.ToString() }), "Value", "Text", selectedType);
        }
    }
}
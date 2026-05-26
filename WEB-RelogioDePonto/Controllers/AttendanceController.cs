using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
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

            int? employeeOrgId = entry.Employee?.OrganizationId;
            if (employeeOrgId == null)
            {
                var directEmployee = await _context.Employees
                    .IgnoreQueryFilters()
                    .AsNoTracking()
                    .FirstOrDefaultAsync(e => e.Id == entry.EmployeeId);

                employeeOrgId = directEmployee?.OrganizationId;
            }

            // PERMISSÃO PARA LEGADO: Se for 0, o Manager pode gerir (dado antigo)
            if (employeeOrgId == 0) return true;

            return employeeOrgId != null && employeeOrgId == emp.OrganizationId;
        }

        private async Task<int?> GetLoggedUserOrganizationId()
        {
            var userId = _userManager.GetUserId(User);
            if (userId == null) return null;
            var emp = await _context.Employees.IgnoreQueryFilters().AsNoTracking().FirstOrDefaultAsync(e => e.UserId == userId);
            return emp?.OrganizationId;
        }

        public async Task<IActionResult> Index(DateTime? start, DateTime? end)
        {
            var startDate = start ?? DateTime.Today.AddDays(-30);
            var endDate = end ?? DateTime.Today;

            var query = _context.TimeClockEntries
                .IgnoreQueryFilters()
                .Include(t => t.Employee)
                .Include(t => t.WorkLocation)
                .Include(t => t.Review)
                .Where(t => t.EntryDateTime >= startDate && t.EntryDateTime <= endDate.AddDays(1));

            if (User.IsInRole("Manager") && !User.IsInRole("Admin"))
            {
                var orgId = await GetLoggedUserOrganizationId();
                if (orgId == null) return View(new List<AttendanceEntryViewModel>());

                // FILTRO PARA LEGADO: Inclui dados da org do Manager OU dados antigos (0)
                query = query.Where(t => t.Employee != null && (t.Employee.OrganizationId == orgId || t.Employee.OrganizationId == 0));
            }

            var entries = await query.AsNoTracking()
                .OrderByDescending(t => t.EntryDateTime)
                .ToListAsync();

            var result = entries.Select(e => new AttendanceEntryViewModel
            {
                Entry = e,
                Review = e.Review ?? new AttendanceReview { Status = ApprovalStatus.Pending, ManagerNotes = "" }
            }).ToList();

            return View(result);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Validate(int entryId, string status, string notes)
        {
            if (!Enum.TryParse(status, out ApprovalStatus statusEnum))
            {
                statusEnum = ApprovalStatus.Pending;
            }

            var entry = await _context.TimeClockEntries
                .IgnoreQueryFilters()
                .Include(t => t.Employee)
                .FirstOrDefaultAsync(t => t.Id == entryId);

            if (entry == null) return NotFound();
            if (!await CanManageEntry(entry)) return Forbid();

            var review = await _context.AttendanceReviews
                .IgnoreQueryFilters()
                .FirstOrDefaultAsync(r => r.TimeClockEntryId == entryId);

            if (review == null)
            {
                review = new AttendanceReview
                {
                    TimeClockEntryId = entryId,
                    // Se o employee não tiver org (ou for 0), força 0 para não quebrar
                    OrganizationId = entry.Employee?.OrganizationId ?? 0
                };
                _context.AttendanceReviews.Add(review);
            }

            review.Status = statusEnum;
            review.ManagerNotes = notes;
            review.ValidatedByUserId = _userManager.GetUserId(User);
            review.ValidatedAt = DateTimeOffset.UtcNow;

            await _context.SaveChangesAsync();
            TempData["Success"] = "Validação registada com sucesso.";
            return RedirectToAction(nameof(Index));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> BulkValidate(List<int> selectedIds, string status, string notes)
        {
            if (selectedIds == null || !selectedIds.Any())
            {
                TempData["Error"] = "Nenhum registo selecionado.";
                return RedirectToAction("Index");
            }

            if (!Enum.TryParse(status, out ApprovalStatus statusEnum))
            {
                statusEnum = ApprovalStatus.Pending;
            }

            var entries = await _context.TimeClockEntries
                .IgnoreQueryFilters()
                .Include(t => t.Employee)
                .Include(t => t.Review)
                .Where(t => selectedIds.Contains(t.Id))
                .ToListAsync();

            int updatedCount = 0;
            foreach (var entry in entries)
            {
                if (!await CanManageEntry(entry)) continue;

                var review = entry.Review ?? await _context.AttendanceReviews
                    .IgnoreQueryFilters()
                    .FirstOrDefaultAsync(r => r.TimeClockEntryId == entry.Id);

                if (review == null)
                {
                    review = new AttendanceReview
                    {
                        TimeClockEntryId = entry.Id,
                        OrganizationId = entry.Employee?.OrganizationId ?? 0
                    };
                    _context.AttendanceReviews.Add(review);
                }

                review.Status = statusEnum;
                review.ManagerNotes = string.IsNullOrEmpty(notes)
                    ? $"Editado em massa em {DateTime.Now:dd/MM HH:mm} por {User.Identity!.Name}"
                    : $"{notes} | Editado em massa em {DateTime.Now:dd/MM HH:mm} por {User.Identity!.Name}";

                review.ValidatedByUserId = _userManager.GetUserId(User);
                review.ValidatedAt = DateTimeOffset.UtcNow;
                updatedCount++;
            }

            if (updatedCount > 0)
            {
                await _context.SaveChangesAsync();
                TempData["Success"] = $"{updatedCount} registo(s) atualizado(s) com sucesso.";
            }
            return RedirectToAction("Index");
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> BulkDelete(List<int> selectedIds)
        {
            if (selectedIds == null || !selectedIds.Any())
            {
                TempData["Error"] = "Nenhum registo selecionado para eliminar.";
                return RedirectToAction("Index");
            }

            var entries = await _context.TimeClockEntries
                .IgnoreQueryFilters()
                .Include(t => t.Review)
                .Where(t => selectedIds.Contains(t.Id))
                .ToListAsync();

            int deletedCount = 0;

            using (var transaction = await _context.Database.BeginTransactionAsync())
            {
                try
                {
                    foreach (var entry in entries)
                    {
                        if (!await CanManageEntry(entry)) continue;

                        if (entry.Review != null)
                        {
                            _context.AttendanceReviews.Remove(entry.Review);
                        }

                        _context.TimeClockEntries.Remove(entry);
                        deletedCount++;
                    }

                    if (deletedCount > 0)
                    {
                        await _context.SaveChangesAsync();
                        await transaction.CommitAsync();
                        TempData["Success"] = $"{deletedCount} registo(s) eliminado(s) com sucesso.";
                    }
                    else
                    {
                        TempData["Error"] = "Não foi possível eliminar os registos (sem permissões).";
                    }
                }
                catch (Exception)
                {
                    await transaction.RollbackAsync();
                    TempData["Error"] = "Erro ao eliminar os registos. Tente novamente.";
                }
            }

            return RedirectToAction("Index");
        }

        public async Task<IActionResult> LiveStatus()
        {
            // 1. Obter o ID da Role de "Employee" para filtrar diretamente na base de dados
            var employeeRole = await _context.Roles
                .AsNoTracking()
                .FirstOrDefaultAsync(r => r.Name == "Employee");

            if (employeeRole == null)
            {
                // Caso a role não exista por algum motivo, retorna uma lista vazia de segurança
                return View(new List<EmployeeStatusViewModel>());
            }

            // 2. Filtrar apenas utilizadores que têm a Role "Employee" (.IgnoreQueryFilters() incluído)
            var employeeUserIds = await _context.UserRoles
                .Where(ur => ur.RoleId == employeeRole.Id)
                .Select(ur => ur.UserId)
                .ToListAsync();

            var query = _context.Employees
                .IgnoreQueryFilters()
                .Where(e => e.IsActive && employeeUserIds.Contains(e.UserId!));

            // 3. Aplicar a restrição de Organização se o utilizador atual for apenas Manager
            if (User.IsInRole("Manager") && !User.IsInRole("Admin"))
            {
                var orgId = await GetLoggedUserOrganizationId();
                if (orgId == null) return View(new List<EmployeeStatusViewModel>());

                query = query.Where(e => e.OrganizationId == orgId || e.OrganizationId == 0);
            }

            var employees = await query.ToListAsync();
            var employeeIds = employees.Select(e => e.Id).ToList();

            // 4. Obter os registos de ponto dos colaboradores filtrados
            var allEntries = await _context.TimeClockEntries
                .IgnoreQueryFilters()
                .Where(t => employeeIds.Contains(t.EmployeeId))
                .OrderByDescending(t => t.EntryDateTime)
                .ToListAsync();

            var allReviews = await _context.AttendanceReviews
                .IgnoreQueryFilters()
                .ToListAsync();

            // 5. Mapear para o ViewModel com as regras dos 3 estados
            var statusList = employees.Select(e => {
                var lastEntry = allEntries.FirstOrDefault(t => t.EmployeeId == e.Id);
                var review = lastEntry != null ? allReviews.FirstOrDefault(r => r.TimeClockEntryId == lastEntry.Id) : null;

                bool isRejected = review != null && review.Status == ApprovalStatus.Rejected;

                string currentStatus = "Fora de serviço";
                bool isInside = false;

                if (lastEntry != null && !isRejected)
                {
                    if (lastEntry.EntryType == EntryType.ClockIn || lastEntry.EntryType == EntryType.EndBreak)
                    {
                        currentStatus = "Ao serviço";
                        isInside = true;
                    }
                    else if (lastEntry.EntryType == EntryType.StartBreak)
                    {
                        currentStatus = "Em pausa";
                        isInside = true;
                    }
                    else if (lastEntry.EntryType == EntryType.ClockOut)
                    {
                        currentStatus = "Fora de serviço";
                        isInside = false;
                    }
                }

                return new EmployeeStatusViewModel
                {
                    FullName = e.FullName ?? "Sem Nome",
                    IsInside = isInside,
                    LastAction = currentStatus,
                    LastEntryDate = lastEntry?.EntryDateTime.DateTime
                };
            })
            .OrderByDescending(s => s.LastAction == "Ao serviço")
            .ThenByDescending(s => s.LastAction == "Em pausa")
            .ThenBy(s => s.FullName)
            .ToList();

            return View(statusList);
        }
    }
}
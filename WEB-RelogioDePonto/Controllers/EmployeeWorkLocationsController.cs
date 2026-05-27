using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using WEB_RelogioDePonto.Data;
using WEB_RelogioDePonto.Models;
using WEB_RelogioDePonto.ViewModels;

namespace WEB_RelogioDePonto.Controllers
{
    [Authorize(Roles = "Admin,Manager")]
    [Route("EmployeeWorkLocations")]
    public class EmployeeWorkLocationsController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly UserManager<IdentityUser> _userManager;
        private const string ViewPath = "~/Views/Admin/EmployeeWorkLocations/";

        public EmployeeWorkLocationsController(ApplicationDbContext context, UserManager<IdentityUser> userManager)
        {
            _context = context;
            _userManager = userManager;
        }

        // -- MÉTODOS AUXILIARES ---
        // --- OBTER ORGANIZATION ID ---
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
        // --- LISTAS PARA DROPDOWNS ---
        private async Task PrepareViewModelLists(EmployeeWorkLocationViewModel vm, int? orgId)
        {
            if (User.IsInRole("Admin"))
            {
                vm.Organizations = await _context.Organizations
                    .AsNoTracking()
                    .OrderBy(o => o.Name)
                    .Select(o => new SelectListItem { Value = o.Id.ToString(), Text = o.Name })
                    .ToListAsync();
            }

            var empQuery = _context.Employees.IgnoreQueryFilters().AsNoTracking();
            var locQuery = _context.WorkLocations.IgnoreQueryFilters().AsNoTracking();

            if (User.IsInRole("Manager") && !User.IsInRole("Admin"))
            {
                empQuery = empQuery.Where(e => e.OrganizationId == orgId);
                locQuery = locQuery.Where(w => w.OrganizationId == orgId);
            }
            else if (User.IsInRole("Admin") && orgId.HasValue && orgId.Value > 0)
            {
                empQuery = empQuery.Where(e => e.OrganizationId == orgId);
                locQuery = locQuery.Where(w => w.OrganizationId == orgId);
            }
            else
            {
                vm.Employees = new List<SelectListItem>();
                vm.WorkLocations = new List<SelectListItem>();
                return;
            }

            vm.Employees = await empQuery.OrderBy(e => e.FullName)
                .Select(e => new SelectListItem { Value = e.Id.ToString(), Text = e.FullName })
                .ToListAsync();

            vm.WorkLocations = await locQuery.OrderBy(w => w.Name)
                .Select(w => new SelectListItem { Value = w.Id.ToString(), Text = w.Name })
                .ToListAsync();
        }

        // --- DADOS PARA CRIAÇÃO/EDIÇÃO (AJAX) ---
        [HttpGet]
        [Route("GetOrgData/{orgId:int}")]
        public async Task<IActionResult> GetOrgData(int orgId)
        {
            if (User.IsInRole("Manager") && !User.IsInRole("Admin"))
            {
                var userOrgId = await GetLoggedUserOrganizationId();
                if (userOrgId != orgId) return Forbid();
            }

            var employees = await _context.Employees
                .IgnoreQueryFilters()
                .AsNoTracking()
                .Where(e => e.OrganizationId == orgId)
                .OrderBy(e => e.FullName)
                .Select(e => new { id = e.Id, name = e.FullName })
                .ToListAsync();

            var locations = await _context.WorkLocations
                .IgnoreQueryFilters()
                .AsNoTracking()
                .Where(w => w.OrganizationId == orgId)
                .OrderBy(w => w.Name)
                .Select(w => new { id = w.Id, name = w.Name })
                .ToListAsync();

            return Json(new { employees, locations });
        }

        // --- LISTAR VINCULAÇÕES ---
        [HttpGet]
        [Route("List")]
        public async Task<IActionResult> ListEmployeeWorkLocations()
        {
            var query = _context.EmployeeWorkLocations
                .IgnoreQueryFilters()
                .Include(ew => ew.Employee)
                .Include(ew => ew.WorkLocation)
                .AsNoTracking();

            if (User.IsInRole("Manager") && !User.IsInRole("Admin"))
            {
                var orgId = await GetLoggedUserOrganizationId();
                query = query.Where(ew => ew.OrganizationId == orgId);
            }

            var assignments = await query.ToListAsync();
            return View($"{ViewPath}ListEmployeeWorkLocations.cshtml", assignments);
        }
        // --- CRIAR VINCULAÇÕES ---
        [HttpGet]
        [Route("Create")]
        public async Task<IActionResult> CreateEmployeeWorkLocations()
        {
            var orgId = await GetLoggedUserOrganizationId();

            if (User.IsInRole("Manager") && !User.IsInRole("Admin") && orgId == null)
            {
                TempData["Error"] = "Gestor sem organização vinculada.";
                return RedirectToAction(nameof(ListEmployeeWorkLocations));
            }

            var vm = new EmployeeWorkLocationViewModel
            {
                OrganizationId = orgId ?? 0,
                StartDate = DateTime.Today
            };

            await PrepareViewModelLists(vm, orgId);
            return View($"{ViewPath}CreateEmployeeWorkLocations.cshtml", vm);
        }

        [HttpPost]
        [Route("Create")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CreateEmployeeWorkLocations(EmployeeWorkLocationViewModel vm)
        {
            if (User.IsInRole("Manager") && !User.IsInRole("Admin"))
            {
                var orgId = await GetLoggedUserOrganizationId();
                vm.OrganizationId = orgId ?? 0;
            }

            if (ModelState.IsValid)
            {
                var assignment = new EmployeeWorkLocation
                {
                    EmployeeId = vm.EmployeeId,
                    WorkLocationId = vm.WorkLocationId,
                    OrganizationId = vm.OrganizationId,

                    // CORREÇÃO: Evita problemas de fuso horário garantindo data em formato UTC
                    StartDate = new DateTimeOffset(DateTime.SpecifyKind(vm.StartDate.Date, DateTimeKind.Utc)),
                    EndDate = vm.EndDate.HasValue
                        ? new DateTimeOffset(DateTime.SpecifyKind(vm.EndDate.Value.Date, DateTimeKind.Utc))
                        : null,

                    IsActive = vm.IsActive
                };

                _context.Add(assignment);
                await _context.SaveChangesAsync();
                TempData["Success"] = "Vinculação criada com sucesso!";
                return RedirectToAction(nameof(ListEmployeeWorkLocations));
            }

            await PrepareViewModelLists(vm, vm.OrganizationId);
            return View($"{ViewPath}CreateEmployeeWorkLocations.cshtml", vm);
        }

        // --- EDITAR VINCULAÇÕES ---
        [HttpGet]
        [Route("Edit/{id:int}")]
        public async Task<IActionResult> EditEmployeeWorkLocations(int id)
        {
            var assignment = await _context.EmployeeWorkLocations
                .IgnoreQueryFilters()
                .AsNoTracking()
                .FirstOrDefaultAsync(ew => ew.Id == id);

            if (assignment == null) return NotFound();

            var managerOrgId = await GetLoggedUserOrganizationId();

            if (User.IsInRole("Manager") && !User.IsInRole("Admin"))
            {
                if (assignment.OrganizationId != managerOrgId) return Forbid();
            }

            var vm = new EmployeeWorkLocationViewModel
            {
                Id = assignment.Id,
                EmployeeId = assignment.EmployeeId,
                WorkLocationId = assignment.WorkLocationId,
                OrganizationId = assignment.OrganizationId,
                StartDate = assignment.StartDate.Date,
                EndDate = assignment.EndDate?.Date,
                IsActive = assignment.IsActive
            };

            await PrepareViewModelLists(vm, assignment.OrganizationId);

            return View($"{ViewPath}EditEmployeeWorkLocations.cshtml", vm);
        }

        [HttpPost]
        [Route("Edit/{id:int}")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> EditEmployeeWorkLocations(int id, EmployeeWorkLocationViewModel vm)
        {
            if (id != vm.Id) return BadRequest();

            if (!ModelState.IsValid)
            {
                await PrepareViewModelLists(vm, vm.OrganizationId);
                return View($"{ViewPath}EditEmployeeWorkLocations.cshtml", vm);
            }

            var assignment = await _context.EmployeeWorkLocations
                .IgnoreQueryFilters()
                .FirstOrDefaultAsync(ew => ew.Id == id);

            if (assignment == null) return NotFound();

            if (User.IsInRole("Manager") && !User.IsInRole("Admin"))
            {
                var managerOrgId = await GetLoggedUserOrganizationId();
                if (assignment.OrganizationId != managerOrgId) return Forbid();
            }

            assignment.EmployeeId = vm.EmployeeId;
            assignment.WorkLocationId = vm.WorkLocationId;
            assignment.StartDate = new DateTimeOffset(DateTime.SpecifyKind(vm.StartDate.Date, DateTimeKind.Utc));
            assignment.EndDate = vm.EndDate.HasValue
                ? new DateTimeOffset(DateTime.SpecifyKind(vm.EndDate.Value.Date, DateTimeKind.Utc))
                : null;

            assignment.IsActive = vm.IsActive;

            if (User.IsInRole("Admin"))
            {
                assignment.OrganizationId = vm.OrganizationId;
            }

            _context.Update(assignment);
            await _context.SaveChangesAsync();

            TempData["Success"] = "Alocação atualizada com sucesso!";
            return RedirectToAction(nameof(ListEmployeeWorkLocations));
        }

        // --- APAGAR VINCULAÇÕES ---
        [HttpPost]
        [Route("DeleteAssignment/{id:int}")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteAssignment(int id)
        {
            var assignment = await _context.EmployeeWorkLocations
                .IgnoreQueryFilters()
                .FirstOrDefaultAsync(ew => ew.Id == id);

            if (assignment == null)
                return NotFound();

            if (User.IsInRole("Manager") && !User.IsInRole("Admin"))
            {
                var managerOrgId = await GetLoggedUserOrganizationId();
                if (assignment.OrganizationId != managerOrgId)
                    return Forbid();
            }

            _context.EmployeeWorkLocations.Remove(assignment);
            await _context.SaveChangesAsync();

            TempData["Success"] = "Alocação eliminada com sucesso!";

            return RedirectToAction(nameof(ListEmployeeWorkLocations));
        }

        // --- ASSIGNMENTS DO FUNCIONÁRIO LOGADO ---
        [HttpGet]
        [Route("MyLocations")]
        [Authorize(Roles = "Admin,Manager,Employee")]
        public async Task<IActionResult> MyLocations()
        {
            var userId = _userManager.GetUserId(User);
            if (userId == null) return Challenge();

            var myAssignments = await _context.EmployeeWorkLocations
                .Include(ew => ew.WorkLocation)
                .Include(ew => ew.Employee)
                .Where(ew => ew.Employee!.UserId == userId)
                .AsNoTracking()
                .ToListAsync();

            // 3. Retornar para uma nova view
            return View("~/Views/Employee/MyLocations.cshtml", myAssignments);
        }
    }
}
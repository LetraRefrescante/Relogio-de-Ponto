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

        // Apenas utilizadores base (Exclui Admin e Manager)
        private IQueryable<Employee> GetEmployeesOnlyQuery()
        {
            return _context.Employees
                .IgnoreQueryFilters()
                .AsNoTracking()
                .Where(e => e.UserId == null || !_context.UserRoles.Any(ur => ur.UserId == e.UserId &&
                    _context.Roles.Any(r => r.Id == ur.RoleId &&
                        (r.Name!.ToLower() == "admin" || r.Name.ToLower() == "manager"))));
        }

        private async Task PrepareViewModelLists(EmployeeWorkLocationViewModel vm, int? orgId, bool isManager)
        {
            if (User.IsInRole("Admin"))
            {
                vm.Organizations = await _context.Organizations
                    .AsNoTracking()
                    .OrderBy(o => o.Name)
                    .Select(o => new SelectListItem { Value = o.Id.ToString(), Text = o.Name })
                    .ToListAsync();
            }

            if (User.IsInRole("Admin") && (!orgId.HasValue || orgId.Value <= 0))
            {
                vm.Employees = new List<SelectListItem>();
                vm.WorkLocations = new List<SelectListItem>();
                return;
            }

            var targetOrgId = isManager ? await GetLoggedUserOrganizationId() : orgId;

            var empQuery = GetEmployeesOnlyQuery().Where(e => e.OrganizationId == targetOrgId);
            var locQuery = _context.WorkLocations.IgnoreQueryFilters().AsNoTracking().Where(w => w.OrganizationId == targetOrgId);

            vm.Employees = await empQuery.OrderBy(e => e.FullName)
                .Select(e => new SelectListItem { Value = e.Id.ToString(), Text = e.FullName })
                .ToListAsync();

            vm.WorkLocations = await locQuery.OrderBy(w => w.Name)
                .Select(w => new SelectListItem { Value = w.Id.ToString(), Text = w.Name })
                .ToListAsync();
        }

        // --- DADOS PARA DROPDOWNS (AJAX) ---
        [HttpGet("GetOrgData/{orgId:int}")]
        public async Task<IActionResult> GetOrgData(int orgId)
        {
            if (User.IsInRole("Manager") && !User.IsInRole("Admin"))
            {
                var userOrgId = await GetLoggedUserOrganizationId();
                if (orgId != userOrgId) return Forbid();
            }

            if (orgId <= 0)
            {
                return Json(new { employees = new List<object>(), locations = new List<object>() });
            }

            var employees = await GetEmployeesOnlyQuery()
                .Where(e => e.OrganizationId == orgId)
                .Select(e => new { id = e.Id, name = e.FullName })
                .ToListAsync();

            var locations = await _context.WorkLocations
                .IgnoreQueryFilters()
                .Where(l => l.OrganizationId == orgId)
                .Select(l => new { id = l.Id, name = l.Name })
                .ToListAsync();

            return Json(new { employees, locations });
        }

        // --- LISTAR VINCULAÇÕES ---
        [HttpGet]
        [Route("List")]
        public async Task<IActionResult> ListEmployeeWorkLocations(int? organizationId, int? locationId, bool active = true)
        {
            var userOrgId = await GetLoggedUserOrganizationId();
            bool isManager = User.IsInRole("Manager") && !User.IsInRole("Admin");

            var query = _context.EmployeeWorkLocations
                .IgnoreQueryFilters()
                .Include(ew => ew.Employee)
                .Include(ew => ew.WorkLocation)
                .AsNoTracking();

            if (isManager)
            {
                organizationId = userOrgId;
                query = query.Where(ew => ew.OrganizationId == userOrgId);
            }
            else if (User.IsInRole("Admin") && organizationId.HasValue && organizationId.Value > 0)
            {
                query = query.Where(ew => ew.OrganizationId == organizationId.Value);
            }

            if (locationId.HasValue && locationId.Value > 0)
            {
                query = query.Where(ew => ew.WorkLocationId == locationId.Value);
            }

            query = query.Where(ew => ew.IsActive == active);

            if (User.IsInRole("Admin"))
            {
                ViewBag.Organizations = await _context.Organizations
                    .AsNoTracking()
                    .OrderBy(o => o.Name)
                    .Select(o => new SelectListItem { Value = o.Id.ToString(), Text = o.Name })
                    .ToListAsync();
            }

            var targetOrgId = isManager ? userOrgId : organizationId;
            if (targetOrgId.HasValue && targetOrgId.Value > 0)
            {
                ViewBag.Locations = await _context.WorkLocations
                    .IgnoreQueryFilters()
                    .AsNoTracking()
                    .Where(w => w.OrganizationId == targetOrgId.Value)
                    .OrderBy(w => w.Name)
                    .Select(w => new SelectListItem { Value = w.Id.ToString(), Text = w.Name })
                    .ToListAsync();
            }
            else
            {
                ViewBag.Locations = new List<SelectListItem>();
            }

            ViewBag.CurrentOrgId = organizationId?.ToString() ?? "";
            ViewBag.CurrentLocationId = locationId?.ToString() ?? "";
            ViewBag.CurrentActive = active;

            var assignments = await query.ToListAsync();
            return View($"{ViewPath}ListEmployeeWorkLocations.cshtml", assignments);
        }

        // --- CRIAR ---
        [HttpGet]
        [Route("Create")]
        public async Task<IActionResult> CreateEmployeeWorkLocations()
        {
            var orgId = await GetLoggedUserOrganizationId();
            bool isManager = User.IsInRole("Manager") && !User.IsInRole("Admin");

            if (isManager && orgId == null)
            {
                TempData["Error"] = "Gestor sem organização vinculada.";
                return RedirectToAction(nameof(ListEmployeeWorkLocations));
            }

            var vm = new EmployeeWorkLocationViewModel
            {
                OrganizationId = isManager ? (orgId ?? 0) : 0,
                StartDate = DateTime.Today
            };

            await PrepareViewModelLists(vm, vm.OrganizationId, isManager);
            return View($"{ViewPath}CreateEmployeeWorkLocations.cshtml", vm);
        }

        [HttpPost]
        [Route("Create")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CreateEmployeeWorkLocations(EmployeeWorkLocationViewModel vm)
        {
            bool isManager = User.IsInRole("Manager") && !User.IsInRole("Admin");
            var orgId = await GetLoggedUserOrganizationId();

            if (isManager) vm.OrganizationId = orgId ?? 0;

            if (ModelState.IsValid)
            {
                var isValidEmployee = await GetEmployeesOnlyQuery()
                    .AnyAsync(e => e.Id == vm.EmployeeId && e.OrganizationId == vm.OrganizationId);

                var isValidLocation = await _context.WorkLocations
                    .IgnoreQueryFilters()
                    .AnyAsync(w => w.Id == vm.WorkLocationId && w.OrganizationId == vm.OrganizationId);

                if (!isValidEmployee || !isValidLocation)
                {
                    ModelState.AddModelError(string.Empty, "Erro de Segurança: O colaborador ou local selecionado não pertence a esta organização.");
                    await PrepareViewModelLists(vm, vm.OrganizationId, isManager);
                    return View($"{ViewPath}CreateEmployeeWorkLocations.cshtml", vm);
                }

                // --- VALIDAÇÃO MATEMÁTICA PERFEITA CONTRA SOBREPOSIÇÕES (CREATE) ---
                var dataInicioNova = new DateTimeOffset(DateTime.SpecifyKind(vm.StartDate.Date, DateTimeKind.Utc));
                var dataFimNova = vm.EndDate.HasValue ? new DateTimeOffset(DateTime.SpecifyKind(vm.EndDate.Value.Date, DateTimeKind.Utc)) : (DateTimeOffset?)null;

                bool existeSobreposicao = await _context.EmployeeWorkLocations
                    .IgnoreQueryFilters()
                    .AnyAsync(ew => ew.EmployeeId == vm.EmployeeId
                                 && ew.WorkLocationId == vm.WorkLocationId
                                 && ew.IsActive
                                 && (dataFimNova == null || dataFimNova >= ew.StartDate)
                                 && (ew.EndDate == null || dataInicioNova <= ew.EndDate));

                if (existeSobreposicao)
                {
                    ModelState.AddModelError(string.Empty, "Conflito de Agendamento: Este colaborador já possui uma vinculação ativa para este local de trabalho que se sobrepõe ao período selecionado.");
                    await PrepareViewModelLists(vm, vm.OrganizationId, isManager);
                    return View($"{ViewPath}CreateEmployeeWorkLocations.cshtml", vm);
                }
                // --- FIM DA VALIDAÇÃO ---

                var assignment = new EmployeeWorkLocation
                {
                    EmployeeId = vm.EmployeeId,
                    WorkLocationId = vm.WorkLocationId,
                    OrganizationId = vm.OrganizationId,
                    StartDate = dataInicioNova,
                    EndDate = dataFimNova,
                    IsActive = vm.IsActive
                };

                _context.Add(assignment);
                await _context.SaveChangesAsync();
                TempData["Success"] = "Vinculação criada com sucesso!";
                return RedirectToAction(nameof(ListEmployeeWorkLocations));
            }

            await PrepareViewModelLists(vm, vm.OrganizationId, isManager);
            return View($"{ViewPath}CreateEmployeeWorkLocations.cshtml", vm);
        }

        // --- EDITAR ---
        [HttpGet]
        [Route("Edit/{id:int}")]
        public async Task<IActionResult> EditEmployeeWorkLocations(int id)
        {
            var assignment = await _context.EmployeeWorkLocations.IgnoreQueryFilters().AsNoTracking().FirstOrDefaultAsync(ew => ew.Id == id);
            if (assignment == null) return NotFound();

            var managerOrgId = await GetLoggedUserOrganizationId();
            bool isManager = User.IsInRole("Manager") && !User.IsInRole("Admin");

            if (isManager && assignment.OrganizationId != managerOrgId) return Forbid();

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

            await PrepareViewModelLists(vm, assignment.OrganizationId, isManager);
            return View($"{ViewPath}EditEmployeeWorkLocations.cshtml", vm);
        }

        [HttpPost]
        [Route("Edit/{id:int}")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> EditEmployeeWorkLocations(int id, EmployeeWorkLocationViewModel vm)
        {
            if (id != vm.Id) return BadRequest();

            bool isManager = User.IsInRole("Manager") && !User.IsInRole("Admin");
            var managerOrgId = await GetLoggedUserOrganizationId();

            var assignment = await _context.EmployeeWorkLocations.IgnoreQueryFilters().FirstOrDefaultAsync(ew => ew.Id == id);
            if (assignment == null) return NotFound();
            if (isManager && assignment.OrganizationId != managerOrgId) return Forbid();

            var targetOrgId = User.IsInRole("Admin") ? vm.OrganizationId : assignment.OrganizationId;

            if (!ModelState.IsValid)
            {
                await PrepareViewModelLists(vm, targetOrgId, isManager);
                return View($"{ViewPath}EditEmployeeWorkLocations.cshtml", vm);
            }

            var isValidEmployee = await GetEmployeesOnlyQuery().AnyAsync(e => e.Id == vm.EmployeeId && e.OrganizationId == targetOrgId);
            var isValidLocation = await _context.WorkLocations.IgnoreQueryFilters().AnyAsync(w => w.Id == vm.WorkLocationId && w.OrganizationId == targetOrgId);

            if (!isValidEmployee || !isValidLocation)
            {
                ModelState.AddModelError(string.Empty, "Erro de Segurança: O colaborador ou local selecionado não pertence a esta organização.");
                await PrepareViewModelLists(vm, targetOrgId, isManager);
                return View($"{ViewPath}EditEmployeeWorkLocations.cshtml", vm);
            }

            // --- VALIDAÇÃO MATEMÁTICA PERFEITA CONTRA SOBREPOSIÇÕES (EDIT) ---
            var dataInicioNova = new DateTimeOffset(DateTime.SpecifyKind(vm.StartDate.Date, DateTimeKind.Utc));
            var dataFimNova = vm.EndDate.HasValue ? new DateTimeOffset(DateTime.SpecifyKind(vm.EndDate.Value.Date, DateTimeKind.Utc)) : (DateTimeOffset?)null;

            if (vm.IsActive)
            {
                bool existeSobreposicao = await _context.EmployeeWorkLocations
                    .IgnoreQueryFilters()
                    .AnyAsync(ew => ew.Id != id // Ignora o próprio registo
                                 && ew.EmployeeId == vm.EmployeeId
                                 && ew.WorkLocationId == vm.WorkLocationId
                                 && ew.IsActive
                                 && (dataFimNova == null || dataFimNova >= ew.StartDate)
                                 && (ew.EndDate == null || dataInicioNova <= ew.EndDate));

                if (existeSobreposicao)
                {
                    ModelState.AddModelError(string.Empty, "Conflito de Agendamento: As alterações falharam porque este colaborador já possui outra vinculação ativa para este local no período indicado.");
                    await PrepareViewModelLists(vm, targetOrgId, isManager);
                    return View($"{ViewPath}EditEmployeeWorkLocations.cshtml", vm);
                }
            }
            // --- FIM DA VALIDAÇÃO ---

            assignment.EmployeeId = vm.EmployeeId;
            assignment.WorkLocationId = vm.WorkLocationId;
            assignment.StartDate = dataInicioNova;
            assignment.EndDate = dataFimNova;
            assignment.IsActive = vm.IsActive;

            if (User.IsInRole("Admin")) assignment.OrganizationId = vm.OrganizationId;

            _context.Update(assignment);
            await _context.SaveChangesAsync();

            TempData["Success"] = "Alocação actualizada com sucesso!";
            return RedirectToAction(nameof(ListEmployeeWorkLocations));
        }

        // --- APAGAR ---
        [HttpPost]
        [Route("DeleteAssignment/{id:int}")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteAssignment(int id)
        {
            var assignment = await _context.EmployeeWorkLocations.IgnoreQueryFilters().FirstOrDefaultAsync(ew => ew.Id == id);
            if (assignment == null) return NotFound();

            if (User.IsInRole("Manager") && !User.IsInRole("Admin"))
            {
                var managerOrgId = await GetLoggedUserOrganizationId();
                if (assignment.OrganizationId != managerOrgId) return Forbid();
            }

            _context.EmployeeWorkLocations.Remove(assignment);
            await _context.SaveChangesAsync();
            TempData["Success"] = "Alocação eliminada com sucesso!";
            return RedirectToAction(nameof(ListEmployeeWorkLocations));
        }
    }
}
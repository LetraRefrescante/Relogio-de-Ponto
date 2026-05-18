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

        private async Task PrepareViewModelLists(EmployeeWorkLocationViewModel vm, int? orgId)
        {
            // Se for Admin, carrega a lista de todas as Organizações
            if (User.IsInRole("Admin"))
            {
                vm.Organizations = await _context.Organizations
                    .AsNoTracking()
                    .OrderBy(o => o.Name)
                    .Select(o => new SelectListItem { Value = o.Id.ToString(), Text = o.Name })
                    .ToListAsync();
            }

            // Queries Base com IgnoreQueryFilters para contornar restrições multi-tenant ao Admin
            var empQuery = _context.Employees.IgnoreQueryFilters().AsNoTracking();
            var locQuery = _context.WorkLocations.IgnoreQueryFilters().AsNoTracking();

            // Filtros de escopo por papel (Role)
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
                // Se for Admin e ainda não escolheu Org, as listas de funcionários/locais começam vazias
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

        // ENDPOINT AJAX: Carrega dados dinamicamente ao mudar a Organização (Usado pelo Admin)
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
                    StartDate = new DateTimeOffset(vm.StartDate, TimeSpan.Zero),
                    EndDate = vm.EndDate.HasValue ? new DateTimeOffset(vm.EndDate.Value, TimeSpan.Zero) : null,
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


        [HttpGet]
        [Route("Edit/{id:int}")] // URL: /EmployeeWorkLocations/Edit/1
        public async Task<IActionResult> EditEmployeeWorkLocations(int id)
        {
            var assignment = await _context.EmployeeWorkLocations
                .IgnoreQueryFilters()
                .AsNoTracking()
                .FirstOrDefaultAsync(ew => ew.Id == id);

            if (assignment == null) return NotFound();

            var managerOrgId = await GetLoggedUserOrganizationId();

            // Proteção para o Manager não editar alocações de outras empresas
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

            // Prepara as listas (já filtradas para a Organização atual da alocação)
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

            // Proteção de segurança no Post
            if (User.IsInRole("Manager") && !User.IsInRole("Admin"))
            {
                var managerOrgId = await GetLoggedUserOrganizationId();
                if (assignment.OrganizationId != managerOrgId) return Forbid();
            }

            // Atualiza os dados
            assignment.EmployeeId = vm.EmployeeId;
            assignment.WorkLocationId = vm.WorkLocationId;
            assignment.StartDate = new DateTimeOffset(vm.StartDate, TimeSpan.Zero);
            assignment.EndDate = vm.EndDate.HasValue ? new DateTimeOffset(vm.EndDate.Value, TimeSpan.Zero) : null;
            assignment.IsActive = vm.IsActive;

            // Se for Admin, permite que a Organização da alocação também seja alterada
            if (User.IsInRole("Admin"))
            {
                assignment.OrganizationId = vm.OrganizationId;
            }

            _context.Update(assignment);
            await _context.SaveChangesAsync();

            TempData["Success"] = "Alocação atualizada com sucesso!";
            return RedirectToAction(nameof(ListEmployeeWorkLocations));
        }
    }
}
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
    [Route("EmployeeWorkLocations")] // Força o início da URL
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

            // Usamos AsNoTracking para performance
            var emp = await _context.Employees
                .IgnoreQueryFilters()
                .AsNoTracking()
                .FirstOrDefaultAsync(e => e.UserId == userId);

            return emp?.OrganizationId;
        }

        private async Task PrepareViewModelLists(EmployeeWorkLocationViewModel vm, int? orgId)
        {
            // Carrega queries base
            var empQuery = _context.Employees.Include(e => e.Organization).AsNoTracking();
            var locQuery = _context.WorkLocations.Include(w => w.Organization).AsNoTracking();

            // Se for Manager (e NÃO for Admin), filtra pela organização
            if (User.IsInRole("Manager") && !User.IsInRole("Admin"))
            {
                empQuery = empQuery.Where(e => e.OrganizationId == orgId);
                locQuery = locQuery.Where(w => w.OrganizationId == orgId);
            }

            // Popula Colaboradores
            var employees = await empQuery.OrderBy(e => e.FullName).ToListAsync();
            vm.Employees = employees.Select(e => new SelectListItem
            {
                Value = e.Id.ToString(),
                Text = User.IsInRole("Admin")
                    ? $"[{e.Organization?.Name ?? "Sem Org"}] {e.FullName}"
                    : e.FullName
            }).ToList();

            // Popula Locais
            var locations = await locQuery.OrderBy(w => w.Name).ToListAsync();
            vm.WorkLocations = locations.Select(w => new SelectListItem
            {
                Value = w.Id.ToString(),
                Text = User.IsInRole("Admin")
                    ? $"[{w.Organization?.Name ?? "Sem Org"}] {w.Name}"
                    : w.Name
            }).ToList();
        }

        [HttpGet]
        [Route("List")] // URL: /EmployeeWorkLocations/List
        public async Task<IActionResult> ListEmployeeWorkLocations()
        {
            var query = _context.EmployeeWorkLocations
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
        [Route("Create")] // URL: /EmployeeWorkLocations/Create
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
            if (ModelState.IsValid)
            {
                // Se for Admin, herdar a org do funcionário selecionado
                if (User.IsInRole("Admin"))
                {
                    var emp = await _context.Employees.AsNoTracking().FirstOrDefaultAsync(e => e.Id == vm.EmployeeId);
                    if (emp != null) vm.OrganizationId = emp.OrganizationId;
                }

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
                TempData["Success"] = "Vinculação criada!";
                return RedirectToAction(nameof(ListEmployeeWorkLocations));
            }

            // Se falhou, recarregar listas
            var currentOrgId = await GetLoggedUserOrganizationId();
            await PrepareViewModelLists(vm, currentOrgId);
            return View($"{ViewPath}CreateEmployeeWorkLocations.cshtml", vm);
        }
    }
}
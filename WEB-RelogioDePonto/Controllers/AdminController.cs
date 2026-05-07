using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;
using WEB_RelogioDePonto.Data;
using WEB_RelogioDePonto.Models;
using WEB_RelogioDePonto.ViewModels;

namespace WEB_RelogioDePonto.Controllers
{
    [Authorize(Roles = "Admin")]
    public class AdminController : Controller
    {
        private readonly UserManager<IdentityUser> _userManager;
        private readonly ApplicationDbContext _context;

        public AdminController(UserManager<IdentityUser> userManager, ApplicationDbContext context)
        {
            _userManager = userManager;
            _context = context;
        }

        public IActionResult Index() => View();

        // LISTAGEM
        public async Task<IActionResult> ListEmployees()
        {
            var employees = await _context.Employees
                .IgnoreQueryFilters()
                .Include(e => e.Organization)
                .OrderBy(e => e.FullName)
                .ToListAsync();

            return View("Employees/ListEmployees", employees);
        }

        // CRIAR
        [HttpGet]
        public async Task<IActionResult> CreateEmployee()
        {
            bool isAdmin = User.IsInRole("Admin");

            var model = new CreateEmployeeViewModel
            {
                Organizations = await _context.Organizations
                    .Select(o => new SelectListItem { Value = o.Id.ToString(), Text = o.Name })
                    .ToListAsync(),

                Roles = new List<SelectListItem>
                {
                    new SelectListItem { Value = "Employee", Text = "Colaborador" }
                }
            };

            if (isAdmin)
            {
                model.Roles.Add(new SelectListItem { Value = "Manager", Text = "Gestor (Manager)" });
            }

            return View("Employees/CreateEmployee", model);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CreateEmployee(CreateEmployeeViewModel model)
        {
            if (ModelState.IsValid)
            {
                var user = new IdentityUser { UserName = model.Email, Email = model.Email, EmailConfirmed = true };
                var result = await _userManager.CreateAsync(user, model.Password);

                if (result.Succeeded)
                {
                    string roleToAssign = User.IsInRole("Admin") ? model.SelectedRole : "Employee";

                    await _userManager.AddToRoleAsync(user, roleToAssign);
                    await _userManager.AddClaimAsync(user, new Claim("OrganizationId", model.OrganizationId.ToString()));

                    var employee = new Employee
                    {
                        FullName = model.FullName,
                        EmployeeNumber = model.EmployeeNumber,
                        Department = model.Department,
                        UserId = user.Id,
                        OrganizationId = model.OrganizationId,
                        IsActive = true,
                        CreatedAt = DateTimeOffset.Now
                    };

                    _context.Employees.Add(employee);
                    await _context.SaveChangesAsync();

                    TempData["Success"] = "Colaborador criado com sucesso!";
                    return RedirectToAction(nameof(ListEmployees));
                }
                foreach (var error in result.Errors) ModelState.AddModelError("", error.Description);
            }

            model.Organizations = await _context.Organizations
                .Select(o => new SelectListItem { Value = o.Id.ToString(), Text = o.Name })
                .ToListAsync();

            model.Roles = new List<SelectListItem> { new SelectListItem { Value = "Employee", Text = "Colaborador" } };
            if (User.IsInRole("Admin")) model.Roles.Add(new SelectListItem { Value = "Manager", Text = "Gestor (Manager)" });

            return View("Employees/CreateEmployee", model);
        }

        // EDITAR 
        [HttpGet]
        public async Task<IActionResult> EditEmployee(int id)
        {
            var employee = await _context.Employees
                .IgnoreQueryFilters()
                .FirstOrDefaultAsync(e => e.Id == id);

            if (employee == null) return NotFound();

            var model = new EditEmployeeViewModel
            {
                Id = employee.Id,
                FullName = employee.FullName,
                EmployeeNumber = employee.EmployeeNumber,
                Department = employee.Department,
                OrganizationId = employee.OrganizationId,
                IsActive = employee.IsActive,
                Organizations = await _context.Organizations
                    .Select(o => new SelectListItem { Value = o.Id.ToString(), Text = o.Name })
                    .ToListAsync()
            };

            return View("Employees/EditEmployee", model);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> EditEmployee(EditEmployeeViewModel model)
        {
            if (ModelState.IsValid)
            {
                var employee = await _context.Employees
                    .IgnoreQueryFilters()
                    .FirstOrDefaultAsync(e => e.Id == model.Id);

                if (employee == null) return NotFound();

                employee.FullName = model.FullName;
                employee.EmployeeNumber = model.EmployeeNumber;
                employee.Department = model.Department;
                employee.OrganizationId = model.OrganizationId;
                employee.IsActive = model.IsActive;

                _context.Update(employee);
                await _context.SaveChangesAsync();

                TempData["Success"] = "Atualizado com sucesso!";
                return RedirectToAction(nameof(ListEmployees));
            }

            model.Organizations = await _context.Organizations
                .Select(o => new SelectListItem { Value = o.Id.ToString(), Text = o.Name })
                .ToListAsync();
            return View("Employees/EditEmployee", model);
        }
    }
}
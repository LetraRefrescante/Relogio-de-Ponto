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

        // PAINEL DE CONTROLO
        public IActionResult Index()
        {
            return View();
        }

        // LISTAGEM DE COLABORADORES
        public async Task<IActionResult> ListEmployees()
        {
            var orgIdClaim = User.FindFirst("OrganizationId")?.Value;
            if (string.IsNullOrEmpty(orgIdClaim)) return View(new List<Employee>());

            int orgId = int.Parse(orgIdClaim);

            var employees = await _context.Employees
                .Include(e => e.Organization)
                .Where(e => e.OrganizationId == orgId)
                .OrderBy(e => e.FullName)
                .ToListAsync();

            return View(employees);
        }

        // CRIAR COLABORADOR (GET)
        [HttpGet]
        public async Task<IActionResult> CreateEmployee()
        {
            var model = new CreateEmployeeViewModel
            {
                // Carrega as organizações registradas no SQL para o Dropdown
                Organizations = await _context.Organizations
                    .Select(o => new SelectListItem { Value = o.Id.ToString(), Text = o.Name })
                    .ToListAsync(),
                CreatedAt = DateTimeOffset.Now
            };
            return View(model);
        }

        // CRIAR COLABORADOR (POST)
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
                    await _userManager.AddToRoleAsync(user, "Employee");

                    await _userManager.AddClaimAsync(user, new Claim("OrganizationId", model.OrganizationId.ToString()));

                    var employee = new Employee
                    {
                        FullName = model.FullName,
                        EmployeeNumber = model.EmployeeNumber,
                        Department = model.Department,
                        UserId = user.Id,
                        OrganizationId = model.OrganizationId, // ID vindo do formulário
                        IsActive = true,
                        CreatedAt = model.CreatedAt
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
            return View(model);
        }

        // EDITAR COLABORADOR (GET)
        [HttpGet]
        public async Task<IActionResult> EditEmployee(int id)
        {
            var employee = await _context.Employees.FindAsync(id);
            if (employee == null) return NotFound();

            ViewBag.Organizations = await _context.Organizations
                .Select(o => new SelectListItem { Value = o.Id.ToString(), Text = o.Name })
                .ToListAsync();

            return View(employee);
        }

        // EDITAR COLABORADOR (POST)
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> EditEmployee(Employee model)
        {
            if (ModelState.IsValid)
            {
                var dbEmp = await _context.Employees.AsNoTracking().FirstOrDefaultAsync(e => e.Id == model.Id);
                if (dbEmp == null) return NotFound();

                _context.Update(model);
                await _context.SaveChangesAsync();

                TempData["Success"] = "Alterações guardadas!";
                return RedirectToAction(nameof(ListEmployees));
            }
            return View(model);
        }
    }
}
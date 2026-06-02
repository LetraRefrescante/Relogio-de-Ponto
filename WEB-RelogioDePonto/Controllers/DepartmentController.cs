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
    [Route("Department")]
    public class DepartmentController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly UserManager<IdentityUser> _userManager;
        private const string ViewPath = "~/Views/Admin/Departments/";

        public DepartmentController(ApplicationDbContext context, UserManager<IdentityUser> userManager)
        {
            _context = context;
            _userManager = userManager;
        }

        private async Task<int?> GetLoggedUserOrganizationId()
        {
            var userId = _userManager.GetUserId(User);
            if (userId == null) return null;
            var emp = await _context.Employees.IgnoreQueryFilters().AsNoTracking().FirstOrDefaultAsync(e => e.UserId == userId);
            return emp?.OrganizationId;
        }

        // --- LISTAR DEPARTAMENTOS ---
        [HttpGet("ListDepartments")]
        public async Task<IActionResult> ListDepartments()
        {
            var query = _context.Departments
                                .IgnoreQueryFilters()
                                .Include(d => d.Organization)
                                .AsQueryable();

            if (User.IsInRole("Manager") && !User.IsInRole("Admin"))
            {
                var managerOrgId = await GetLoggedUserOrganizationId();
                query = query.Where(d => d.OrganizationId == managerOrgId);
            }

            var departments = await query.AsNoTracking().ToListAsync();
            return View($"{ViewPath}ListDepartments.cshtml", departments);
        }

        // --- CRIAR DEPARTAMENTO ---
        [HttpGet("CreateDepartment")]
        public async Task<IActionResult> CreateDepartment()
        {
            var managerOrgId = await GetLoggedUserOrganizationId();

            if (User.IsInRole("Admin"))
            {
                ViewBag.Organizations = new SelectList(await _context.Organizations.IgnoreQueryFilters().ToListAsync(), "Id", "Name");
            }

            return View($"{ViewPath}CreateDepartment.cshtml", new Department { OrganizationId = managerOrgId ?? 0 });
        }

        [HttpPost("CreateDepartment")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CreateDepartment(Department model)
        {
            var managerOrgId = await GetLoggedUserOrganizationId();

            if (!User.IsInRole("Admin"))
            {
                model.OrganizationId = managerOrgId ?? 0;
                ModelState.Remove("Organization");
            }

            if (!string.IsNullOrEmpty(model.Name))
            {
                var nameExists = await _context.Departments
                    .IgnoreQueryFilters()
                    .AnyAsync(d => d.OrganizationId == model.OrganizationId &&
                                   d.Name.ToLower().Trim() == model.Name.ToLower().Trim());

                if (nameExists)
                {
                    ModelState.AddModelError("Name", "Já existe um departamento com este nome nesta organização.");
                }
            }

            if (!ModelState.IsValid)
            {
                if (User.IsInRole("Admin"))
                    ViewBag.Organizations = new SelectList(await _context.Organizations.IgnoreQueryFilters().ToListAsync(), "Id", "Name", model.OrganizationId);

                return View($"{ViewPath}CreateDepartment.cshtml", model);
            }

            _context.Departments.Add(model);
            await _context.SaveChangesAsync();

            TempData["Success"] = "Departamento criado com sucesso!";
            return RedirectToAction(nameof(ListDepartments));
        }

        // --- EDITAR DEPARTAMENTO ---
        [HttpGet("EditDepartment/{id:int}")]
        public async Task<IActionResult> EditDepartment(int id)
        {
            var dept = await _context.Departments
                                     .IgnoreQueryFilters()
                                     .FirstOrDefaultAsync(d => d.Id == id);

            if (dept == null) return NotFound();

            var managerOrgId = await GetLoggedUserOrganizationId();
            if (User.IsInRole("Manager") && !User.IsInRole("Admin") && dept.OrganizationId != managerOrgId)
            {
                return Forbid();
            }

            if (User.IsInRole("Admin"))
            {
                ViewBag.Organizations = new SelectList(await _context.Organizations.IgnoreQueryFilters().ToListAsync(), "Id", "Name", dept.OrganizationId);
            }

            return View($"{ViewPath}EditDepartment.cshtml", dept);
        }

        [HttpPost("EditDepartment/{id:int}")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> EditDepartment(int id, Department model)
        {
            if (id != model.Id) return BadRequest();

            var dbDept = await _context.Departments
                                       .IgnoreQueryFilters()
                                       .FirstOrDefaultAsync(d => d.Id == id);

            if (dbDept == null) return NotFound();

            var managerOrgId = await GetLoggedUserOrganizationId();
            if (User.IsInRole("Manager") && !User.IsInRole("Admin") && dbDept.OrganizationId != managerOrgId)
            {
                return Forbid();
            }

            if (!string.IsNullOrEmpty(model.Name))
            {
                var targetOrganizationId = User.IsInRole("Admin") ? model.OrganizationId : dbDept.OrganizationId;

                var nameExists = await _context.Departments
                    .IgnoreQueryFilters()
                    .AnyAsync(d => d.Id != id &&
                                   d.OrganizationId == targetOrganizationId &&
                                   d.Name.ToLower().Trim() == model.Name.ToLower().Trim());

                if (nameExists)
                {
                    ModelState.AddModelError("Name", "Já existe outro departamento com este nome nesta organização.");
                }
            }

            if (!ModelState.IsValid)
            {
                if (User.IsInRole("Admin"))
                    ViewBag.Organizations = new SelectList(await _context.Organizations.IgnoreQueryFilters().ToListAsync(), "Id", "Name", model.OrganizationId);

                return View($"{ViewPath}EditDepartment.cshtml", model);
            }

            dbDept.Name = model.Name;
            if (User.IsInRole("Admin"))
            {
                dbDept.OrganizationId = model.OrganizationId;
            }

            _context.Update(dbDept);
            await _context.SaveChangesAsync();

            TempData["Success"] = "Departamento atualizado com sucesso!";
            return RedirectToAction(nameof(ListDepartments));
        }

        // --- APAGAR DEPARTAMENTO ---
        [HttpPost("DeleteDepartment/{id:int}")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteDepartment(int id)
        {
            var dept = await _context.Departments.IgnoreQueryFilters().FirstOrDefaultAsync(d => d.Id == id);
            if (dept == null) return NotFound();

            var managerOrgId = await GetLoggedUserOrganizationId();
            if (User.IsInRole("Manager") && !User.IsInRole("Admin") && dept.OrganizationId != managerOrgId)
            {
                return Forbid();
            }

            // Opcional: Validar se existem colaboradores associados antes de apagar
            var hasEmployees = await _context.Employees.IgnoreQueryFilters().AnyAsync(e => e.DepartmentId == id);
            if (hasEmployees)
            {
                TempData["Error"] = "Não é possível eliminar este departamento porque existem colaboradores associados a ele.";
                return RedirectToAction(nameof(EditDepartment), new { id = id });
            }

            _context.Departments.Remove(dept);
            await _context.SaveChangesAsync();

            TempData["Success"] = "Departamento eliminado com sucesso!";
            return RedirectToAction(nameof(ListDepartments));
        }
    }
}
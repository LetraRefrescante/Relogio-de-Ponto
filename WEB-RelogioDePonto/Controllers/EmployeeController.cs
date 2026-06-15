using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Claims;
using System.Threading.Tasks;
using WEB_RelogioDePonto.Data;
using WEB_RelogioDePonto.Models;
using WEB_RelogioDePonto.ViewModels;

namespace WEB_RelogioDePonto.Controllers
{
    [Authorize(Roles = "Admin,Manager")]
    [Route("Employee")]
    public class EmployeeController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly UserManager<IdentityUser> _userManager;
        private readonly RoleManager<IdentityRole> _roleManager;
        private readonly IWebHostEnvironment _webHostEnvironment;

        private const string ViewPath = "~/Views/Admin/Employees/";

        private static readonly string[] _allowedImageExtensions = { ".jpg", ".jpeg", ".png", ".gif", ".webp" };
        public EmployeeController(
            ApplicationDbContext context,
            UserManager<IdentityUser> userManager,
            RoleManager<IdentityRole> roleManager,
            IWebHostEnvironment webHostEnvironment)
        {
            _context = context;
            _userManager = userManager;
            _roleManager = roleManager;
            _webHostEnvironment = webHostEnvironment;
        }

        // --- MÉTODOS AUXILIARES ---
        private bool IsValidImageExtension(IFormFile file)
        {
            var ext = Path.GetExtension(file.FileName).ToLowerInvariant();
            return _allowedImageExtensions.Contains(ext);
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

        private async Task<List<SelectListItem>> GetDepartmentsAsync(int? organizationId)
        {
            var query = _context.Departments
                .Include(d => d.Organization)
                .IgnoreQueryFilters()
                .AsNoTracking();

            if (organizationId.HasValue)
                query = query.Where(d => d.OrganizationId == organizationId);

            return await query
                .OrderBy(d => d.Organization != null ? d.Organization.Name : "ZZZ")
                .ThenBy(d => d.Name)
                .Select(d => new SelectListItem
                {
                    Value = d.Id.ToString(),
                    Text = $"{d.Name} ({(d.Organization != null ? d.Organization.Name : "Sem Organização")})"
                })
                .ToListAsync();
        }

        private async Task PopulateLists(EditEmployeeViewModel model, int targetOrganizationId, bool isManager)
        {
            var orgsQuery = _context.Organizations.IgnoreQueryFilters().AsNoTracking();

            if (isManager)
            {
                var loggedOrgId = await GetLoggedUserOrganizationId();
                orgsQuery = orgsQuery.Where(o => o.Id == loggedOrgId);
            }

            model.Organizations = await orgsQuery
                .Select(o => new SelectListItem { Value = o.Id.ToString(), Text = o.Name })
                .ToListAsync();

            model.Roles = await _roleManager.Roles
                .Where(r => r.Name != "Admin")
                .Select(r => new SelectListItem
                {
                    Value = r.Name!,
                    Text = r.Name == "Manager" ? "Gestor" : "Colaborador"
                })
                .ToListAsync();

            model.Departments = await GetDepartmentsAsync(targetOrganizationId);
        }

        private async Task PopulateCreateLists(CreateEmployeeViewModel model, int? managerOrgId)
        {
            var orgsQuery = _context.Organizations.IgnoreQueryFilters().AsNoTracking();

            if (User.IsInRole("Manager") && !User.IsInRole("Admin"))
                orgsQuery = orgsQuery.Where(o => o.Id == managerOrgId);

            model.Organizations = await orgsQuery
                .Select(o => new SelectListItem { Value = o.Id.ToString(), Text = o.Name })
                .ToListAsync();

            model.Roles = await _roleManager.Roles
                .Where(r => r.Name != "Admin")
                .Select(r => new SelectListItem
                {
                    Value = r.Name!,
                    Text = r.Name == "Manager" ? "Gestor" : "Colaborador"
                })
                .ToListAsync();

            model.Departments = await GetDepartmentsAsync(managerOrgId);
        }

        private async Task<string?> UploadProfilePictureAsync(IFormFile? file)
        {
            if (file == null || file.Length == 0) return null;

            string uploadsFolder = Path.Combine(_webHostEnvironment.WebRootPath, "uploads", "profiles");

            if (!Directory.Exists(uploadsFolder))
                Directory.CreateDirectory(uploadsFolder);

            string uniqueFileName = Guid.NewGuid().ToString() + "_" + Path.GetFileName(file.FileName);
            string filePath = Path.Combine(uploadsFolder, uniqueFileName);

            using (var fileStream = new FileStream(filePath, FileMode.Create))
            {
                await file.CopyToAsync(fileStream);
            }

            return uniqueFileName;
        }

        private void DeleteProfilePicture(string? fileName)
        {
            if (string.IsNullOrEmpty(fileName) || fileName == "default-profile.png") return;

            string fullPath = Path.Combine(_webHostEnvironment.WebRootPath, "uploads", "profiles", fileName);

            if (System.IO.File.Exists(fullPath))
                System.IO.File.Delete(fullPath);
        }

        // --- LISTAGEM ---

        [HttpGet("ListEmployees")]
        public async Task<IActionResult> ListEmployees()
        {
            var query = _context.Employees
                .IgnoreQueryFilters()
                .Include(e => e.User)
                .Include(e => e.Organization)
                .Include(e => e.Department)
                .AsQueryable();

            if (User.IsInRole("Manager") && !User.IsInRole("Admin"))
            {
                var managerOrgId = await GetLoggedUserOrganizationId();
                query = managerOrgId != null
                    ? query.Where(e => e.OrganizationId == managerOrgId)
                    : query.Where(e => false);
            }

            var allEmployees = await query.AsNoTracking().ToListAsync();

            var userIds = allEmployees
                .Where(e => !string.IsNullOrEmpty(e.UserId))
                .Select(e => e.UserId!)
                .ToList();

            var rolesLookup = await (
                from ur in _context.UserRoles
                join r in _context.Roles on ur.RoleId equals r.Id
                where userIds.Contains(ur.UserId)
                select new { ur.UserId, r.Name }
            ).ToListAsync();

            var dbUserRolesDict = rolesLookup
                .GroupBy(x => x.UserId)
                .ToDictionary(g => g.Key, g => g.Select(x => x.Name!).ToList());

            var userRolesDict = new Dictionary<string, IList<string>>();
            var filteredEmployees = new List<Employee>();

            foreach (var emp in allEmployees)
            {
                IList<string> roles = (emp.UserId != null && dbUserRolesDict.ContainsKey(emp.UserId))
                    ? dbUserRolesDict[emp.UserId].ToList()
                    : new List<string>();

                if (User.IsInRole("Manager") && !User.IsInRole("Admin"))
                {
                    if (roles.Contains("Admin") || roles.Contains("Manager")) continue;
                }

                userRolesDict[emp.UserId ?? "SEM_ID_" + emp.Id] = roles;
                filteredEmployees.Add(emp);
            }

            ViewBag.UserRoles = userRolesDict;
            ViewBag.DebugCount = filteredEmployees.Count;
            return View($"{ViewPath}ListEmployees.cshtml", filteredEmployees);
        }

        // --- CRIAÇÃO ---
        [HttpGet("CreateEmployee")]
        public async Task<IActionResult> CreateEmployee()
        {
            var model = new CreateEmployeeViewModel();
            var managerOrgId = await GetLoggedUserOrganizationId();
            await PopulateCreateLists(model, managerOrgId);
            return View($"{ViewPath}CreateEmployee.cshtml", model);
        }

        [HttpPost("CreateEmployee")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CreateEmployee(CreateEmployeeViewModel model)
        {
            var managerOrgId = await GetLoggedUserOrganizationId();

            if (!ModelState.IsValid)
            {
                await PopulateCreateLists(model, managerOrgId);
                return View($"{ViewPath}CreateEmployee.cshtml", model);
            }

            var existingUser = await _userManager.FindByEmailAsync(model.Email);
            if (existingUser != null)
            {
                ModelState.AddModelError("Email", "Já existe um utilizador registado com este e-mail.");
                await PopulateCreateLists(model, managerOrgId);
                return View($"{ViewPath}CreateEmployee.cshtml", model);
            }

            using var transaction = await _context.Database.BeginTransactionAsync();
            try
            {
                var user = new IdentityUser
                {
                    UserName = model.Email,
                    Email = model.Email,
                    EmailConfirmed = true
                };

                var result = await _userManager.CreateAsync(user, model.Password);

                if (!result.Succeeded)
                {
                    foreach (var error in result.Errors)
                        ModelState.AddModelError(string.Empty, error.Description);

                    await PopulateCreateLists(model, managerOrgId);
                    return View($"{ViewPath}CreateEmployee.cshtml", model);
                }

                var roleToAssign = User.IsInRole("Admin") && !string.IsNullOrEmpty(model.SelectedRole)
                    ? model.SelectedRole
                    : "Employee";

                await _userManager.AddToRoleAsync(user, roleToAssign);

                if (model.ProfilePictureFile != null && !IsValidImageExtension(model.ProfilePictureFile))
                {
                    ModelState.AddModelError("ProfilePictureFile", "Formato não suportado. Use: .jpg, .jpeg, .png, .gif, .webp");
                    await _userManager.DeleteAsync(user); // reverte a criação do utilizador
                    await transaction.RollbackAsync();
                    await PopulateCreateLists(model, managerOrgId);
                    return View($"{ViewPath}CreateEmployee.cshtml", model);
                }

                string? uploadedFileName = await UploadProfilePictureAsync(model.ProfilePictureFile);

                var newEmployee = new Employee
                {
                    FullName = model.FullName,
                    EmployeeNumber = model.EmployeeNumber,
                    DepartmentId = model.DepartmentId == 0 ? null : model.DepartmentId,
                    IsActive = true,
                    UserId = user.Id,
                    OrganizationId = User.IsInRole("Admin") ? model.OrganizationId : (managerOrgId ?? 0),
                    CreatedAt = DateTime.UtcNow
                };

                if (!string.IsNullOrEmpty(uploadedFileName))
                    newEmployee.ProfilePicture = uploadedFileName;

                _context.Employees.Add(newEmployee);
                await _context.SaveChangesAsync();
                await transaction.CommitAsync();

                TempData["Success"] = "Colaborador criado com sucesso!";
                return RedirectToAction(nameof(ListEmployees));
            }
            catch (Exception ex)
            {
                await transaction.RollbackAsync();
                var msg = ex.InnerException?.Message ?? ex.Message;
                ModelState.AddModelError(string.Empty, $"Erro crítico ao criar colaborador: {msg}");
            }

            await PopulateCreateLists(model, managerOrgId);
            return View($"{ViewPath}CreateEmployee.cshtml", model);
        }

        // --- EDIÇÃO ---
        [HttpGet("EditEmployee/{id:int}")]
        public async Task<IActionResult> EditEmployee(int id)
        {
            var emp = await _context.Employees
                .IgnoreQueryFilters()
                .Include(e => e.User)
                .FirstOrDefaultAsync(e => e.Id == id);

            if (emp == null) return NotFound();

            var managerOrgId = await GetLoggedUserOrganizationId();
            bool isManager = User.IsInRole("Manager") && !User.IsInRole("Admin");

            if (isManager && emp.OrganizationId != managerOrgId) return Forbid();

            var model = new EditEmployeeViewModel
            {
                Id = emp.Id,
                FullName = emp.FullName,
                Email = emp.User?.Email ?? string.Empty,
                EmployeeNumber = emp.EmployeeNumber,
                DepartmentId = emp.DepartmentId ?? 0,
                OrganizationId = emp.OrganizationId,
                IsActive = emp.IsActive,
                ExistingProfilePicture = emp.ProfilePicture,
                SelectedRole = emp.User != null
                    ? (await _userManager.GetRolesAsync(emp.User)).FirstOrDefault() ?? "Employee"
                    : "Employee"
            };

            await PopulateLists(model, emp.OrganizationId, isManager);
            return View($"{ViewPath}EditEmployee.cshtml", model);
        }

        [HttpPost("EditEmployee/{id:int}")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> EditEmployee(int id, EditEmployeeViewModel model)
        {
            if (id != model.Id) return BadRequest();

            var emp = await _context.Employees
                .IgnoreQueryFilters()
                .Include(e => e.User)
                .FirstOrDefaultAsync(e => e.Id == id);

            if (emp == null) return NotFound();

            bool isManager = User.IsInRole("Manager") && !User.IsInRole("Admin");
            var managerOrgId = await GetLoggedUserOrganizationId();

            if (isManager)
            {
                if (emp.OrganizationId != managerOrgId) return Forbid();
                model.SelectedRole = "Employee";
            }

            if (!ModelState.IsValid)
            {
                model.ExistingProfilePicture = emp.ProfilePicture;
                await PopulateLists(model, emp.OrganizationId, isManager);
                return View($"{ViewPath}EditEmployee.cshtml", model);
            }

            if (model.ProfilePictureFile != null && model.ProfilePictureFile.Length > 0)
            {
                if (!IsValidImageExtension(model.ProfilePictureFile))
                {
                    ModelState.AddModelError("ProfilePictureFile", "Formato não suportado. Use: .jpg, .jpeg, .png, .gif, .webp");
                    model.ExistingProfilePicture = emp.ProfilePicture;
                    await PopulateLists(model, emp.OrganizationId, isManager);
                    return View($"{ViewPath}EditEmployee.cshtml", model);
                }
                string? newFileName = await UploadProfilePictureAsync(model.ProfilePictureFile);

                if (!string.IsNullOrEmpty(newFileName))
                {
                    DeleteProfilePicture(emp.ProfilePicture);
                    emp.ProfilePicture = newFileName;
                }
            }

            emp.FullName = model.FullName;
            emp.EmployeeNumber = model.EmployeeNumber;
            emp.DepartmentId = model.DepartmentId == 0 ? null : model.DepartmentId;
            emp.IsActive = model.IsActive;

            if (User.IsInRole("Admin"))
                emp.OrganizationId = model.OrganizationId;

            if (emp.User != null)
            {
                emp.User.Email = model.Email;
                emp.User.UserName = model.Email;

                var currentRoles = await _userManager.GetRolesAsync(emp.User);
                if (!currentRoles.Contains(model.SelectedRole))
                {
                    await _userManager.RemoveFromRolesAsync(emp.User, currentRoles);
                    await _userManager.AddToRoleAsync(emp.User, model.SelectedRole);
                }
            }

            _context.Update(emp);
            await _context.SaveChangesAsync();

            TempData["Success"] = "Colaborador atualizado com sucesso!";
            return RedirectToAction(nameof(ListEmployees));
        }

        // --- REDEFINIÇÃO DE PASSWORD ---
        [HttpPost("ResetPassword")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ResetPassword(int id, string newPassword)
        {
            if (string.IsNullOrWhiteSpace(newPassword) || newPassword.Length < 6)
            {
                TempData["Error"] = "A nova password deve conter pelo menos 6 caracteres.";
                return RedirectToAction(nameof(EditEmployee), new { id });
            }

            var emp = await _context.Employees
                .IgnoreQueryFilters()
                .Include(e => e.User)
                .FirstOrDefaultAsync(e => e.Id == id);

            if (emp == null || emp.User == null) return NotFound();

            var managerOrgId = await GetLoggedUserOrganizationId();
            if (User.IsInRole("Manager") && !User.IsInRole("Admin") && emp.OrganizationId != managerOrgId)
                return Forbid();

            var targetRoles = await _userManager.GetRolesAsync(emp.User);
            if (targetRoles.Contains("Admin"))
            {
                TempData["Error"] = "Impossível processar: A password de uma conta Admin não pode ser alterada externamente.";
                return RedirectToAction(nameof(ListEmployees));
            }

            var token = await _userManager.GeneratePasswordResetTokenAsync(emp.User);
            var result = await _userManager.ResetPasswordAsync(emp.User, token, newPassword);

            TempData[result.Succeeded ? "Success" : "Error"] = result.Succeeded
                ? "Password redefinida com sucesso!"
                : "Erro ao redefinir password: " + string.Join(", ", result.Errors.Select(e => e.Description));

            return RedirectToAction(nameof(EditEmployee), new { id });
        }

        // --- ELIMINAÇÃO ---
        [HttpPost("DeleteEmployee/{id:int}")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteEmployee(int id)
        {
            if (!User.IsInRole("Admin")) return Forbid();

            using var transaction = await _context.Database.BeginTransactionAsync();
            try
            {
                var emp = await _context.Employees
                    .IgnoreQueryFilters()
                    .FirstOrDefaultAsync(e => e.Id == id);

                if (emp == null) return NotFound();

                string? userId = emp.UserId;

                if (!string.IsNullOrEmpty(userId))
                {
                    var identityUser = await _context.Users.FirstOrDefaultAsync(u => u.Id == userId);
                    if (identityUser != null)
                    {
                        var targetRoles = await _userManager.GetRolesAsync(identityUser);
                        if (targetRoles.Contains("Admin"))
                        {
                            TempData["Error"] = "Ação Inválida: Uma conta de Administrador não pode ser eliminada.";
                            return RedirectToAction(nameof(ListEmployees));
                        }
                    }
                }

                var linkedLocations = await _context.Set<EmployeeWorkLocation>()
                    .Where(wl => wl.EmployeeId == id)
                    .ToListAsync();

                if (linkedLocations.Any())
                    _context.RemoveRange(linkedLocations);

                var linkedEntries = await _context.TimeClockEntries
                    .IgnoreQueryFilters()
                    .Where(t => t.EmployeeId == id)
                    .ToListAsync();

                if (linkedEntries.Any())
                    _context.TimeClockEntries.RemoveRange(linkedEntries);

                DeleteProfilePicture(emp.ProfilePicture);

                _context.Employees.Remove(emp);
                await _context.SaveChangesAsync();

                if (!string.IsNullOrEmpty(userId))
                {
                    bool userAindaEmUso = await _context.Employees
                        .IgnoreQueryFilters()
                        .AnyAsync(e => e.UserId == userId);

                    if (!userAindaEmUso)
                    {
                        var userInContext = await _context.Users.FirstOrDefaultAsync(u => u.Id == userId);
                        if (userInContext != null)
                        {
                            _context.Users.Remove(userInContext);
                            await _context.SaveChangesAsync();
                        }
                    }
                }

                await transaction.CommitAsync();
                TempData["Success"] = "Registo eliminado com sucesso da base de dados.";
            }
            catch (Exception ex)
            {
                await transaction.RollbackAsync();
                var realMessage = ex.InnerException?.Message ?? ex.Message;
                TempData["Error"] = $"Erro ao eliminar: {realMessage}";
            }

            return RedirectToAction(nameof(ListEmployees));
        }
    }
}
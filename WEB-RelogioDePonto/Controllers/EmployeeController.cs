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
    [Route("Employee")]
    public class EmployeeController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly UserManager<IdentityUser> _userManager;
        private readonly RoleManager<IdentityRole> _roleManager;

        // CAMINHO CORRIGIDO: Aponta exatamente para a sua pasta Views/Admin/Employees/
        private const string ViewPath = "~/Views/Admin/Employees/";

        public EmployeeController(
            ApplicationDbContext context,
            UserManager<IdentityUser> userManager,
            RoleManager<IdentityRole> roleManager)
        {
            _context = context;
            _userManager = userManager;
            _roleManager = roleManager;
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

        private async Task PopulateLists(EditEmployeeViewModel model, int? managerOrgId)
        {
            var orgsQuery = _context.Organizations.AsNoTracking();
            if (User.IsInRole("Manager") && !User.IsInRole("Admin"))
            {
                orgsQuery = orgsQuery.Where(o => o.Id == managerOrgId);
            }

            model.Organizations = await orgsQuery
                .Select(o => new SelectListItem { Value = o.Id.ToString(), Text = o.Name })
                .ToListAsync();

            model.Roles = await _roleManager.Roles
                .Where(r => r.Name != "Admin")
                .Select(r => new SelectListItem { Value = r.Name!, Text = r.Name == "Manager" ? "Gestor" : "Colaborador" })
                .ToListAsync();
        }

        private async Task PopulateCreateLists(CreateEmployeeViewModel model, int? managerOrgId)
        {
            var orgsQuery = _context.Organizations.AsNoTracking();
            if (User.IsInRole("Manager") && !User.IsInRole("Admin"))
            {
                orgsQuery = orgsQuery.Where(o => o.Id == managerOrgId);
            }

            model.Organizations = await orgsQuery
                .Select(o => new SelectListItem { Value = o.Id.ToString(), Text = o.Name })
                .ToListAsync();

            model.Roles = await _roleManager.Roles
                .Where(r => r.Name != "Admin")
                .Select(r => new SelectListItem { Value = r.Name!, Text = r.Name == "Manager" ? "Gestor" : "Colaborador" })
                .ToListAsync();
        }

        // --- ACÇÕES CONTROLLER ---

        [HttpGet("ListEmployees")]
        public async Task<IActionResult> ListEmployees()
        {
            var employees = await _context.Employees
                .IgnoreQueryFilters() 
                .Include(e => e.User)
                .Include(e => e.Organization)
                .AsNoTracking()
                .ToListAsync();

            var userRolesDict = new Dictionary<string, IList<string>>();

            foreach (var emp in employees)
            {
                if (emp.User != null && !string.IsNullOrEmpty(emp.UserId))
                {
                    var roles = await _userManager.GetRolesAsync(emp.User);
                    userRolesDict[emp.UserId] = roles;
                }
                else
                {
                    userRolesDict[emp.UserId ?? "SEM_ID_" + emp.Id] = new List<string>();
                }
            }

            // 2. Passamos os dados necessários para a View
            ViewBag.UserRoles = userRolesDict;

            // 3. Isto vai enviar o contador para a página. 
            // Na View, o Debug block que criámos anteriormente lerá isto.
            ViewBag.DebugCount = employees.Count;

            // 4. CAMINHO EXPLÍCITO (Isto resolve o erro 'View not found')
            return View("~/Views/Admin/Employees/ListEmployees.cshtml", employees);
        }

        // --- NOVOS MÉTODOS DE CRIAÇÃO ---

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

            // Validação de email existente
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
                var user = new IdentityUser { UserName = model.Email, Email = model.Email, EmailConfirmed = true };
                var result = await _userManager.CreateAsync(user, model.Password);

                if (result.Succeeded)
                {
                    var roleToAssign = User.IsInRole("Admin") && !string.IsNullOrEmpty(model.SelectedRole) ? model.SelectedRole : "Employee";
                    await _userManager.AddToRoleAsync(user, roleToAssign);

                    var newEmployee = new Employee
                    {
                        FullName = model.FullName,
                        EmployeeNumber = model.EmployeeNumber,
                        Department = model.Department,
                        IsActive = true,
                        UserId = user.Id,
                        OrganizationId = User.IsInRole("Admin") ? model.OrganizationId : (managerOrgId ?? 0),
                        CreatedAt = DateTime.UtcNow
                    };

                    _context.Employees.Add(newEmployee);

                    // --- AQUI ESTÁ A ALTERAÇÃO ---
                    await _context.SaveChangesAsync();
                    await transaction.CommitAsync();

                    TempData["Success"] = "Colaborador criado com sucesso!";
                    return RedirectToAction(nameof(ListEmployees));
                }

                foreach (var error in result.Errors)
                {
                    ModelState.AddModelError(string.Empty, error.Description);
                }
            }
            catch (DbUpdateException ex) // Captura erro de Unique Constraint do SQL
            {
                await transaction.RollbackAsync();
                // 2627 é o código de erro SQL para violação de Unique Constraint
                if (ex.InnerException is Microsoft.Data.SqlClient.SqlException sqlEx && sqlEx.Number == 2627)
                {
                    ModelState.AddModelError("EmployeeNumber", "Este Nº Mecanográfico já existe para esta organização.");
                }
                else
                {
                    ModelState.AddModelError(string.Empty, "Erro ao gravar na base de dados.");
                }
            }
            catch (Exception)
            {
                await transaction.RollbackAsync();
                ModelState.AddModelError(string.Empty, "Ocorreu um erro crítico. Tente novamente.");
            }

            await PopulateCreateLists(model, managerOrgId);
            return View($"{ViewPath}CreateEmployee.cshtml", model);
        }

        // --- MÉTODOS DE EDIÇÃO E ELIMINAÇÃO ---

        [HttpGet("EditEmployee/{id:int}")]
        public async Task<IActionResult> EditEmployee(int id)
        {
            var emp = await _context.Employees
                .IgnoreQueryFilters()
                .Include(e => e.User)
                .FirstOrDefaultAsync(e => e.Id == id);

            if (emp == null) return NotFound();

            var managerOrgId = await GetLoggedUserOrganizationId();
            if (User.IsInRole("Manager") && !User.IsInRole("Admin") && emp.OrganizationId != managerOrgId)
            {
                return Forbid();
            }

            if (emp.User != null)
            {
                var targetRoles = await _userManager.GetRolesAsync(emp.User);
                if (targetRoles.Contains("Admin"))
                {
                    TempData["Error"] = "Ação revogada: Contas de Administração do Sistema são protegidas e imutáveis.";
                    return RedirectToAction(nameof(ListEmployees));
                }
            }

            string currentRole = "Employee";
            if (emp.User != null)
            {
                var roles = await _userManager.GetRolesAsync(emp.User);
                currentRole = roles.FirstOrDefault() ?? "Employee";
            }

            var model = new EditEmployeeViewModel
            {
                Id = emp.Id,
                FullName = emp.FullName,
                Email = emp.User?.Email ?? string.Empty,
                EmployeeNumber = emp.EmployeeNumber,
                Department = emp.Department,
                OrganizationId = emp.OrganizationId,
                IsActive = emp.IsActive,
                SelectedRole = currentRole
            };

            await PopulateLists(model, managerOrgId);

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

            var managerOrgId = await GetLoggedUserOrganizationId();
            if (User.IsInRole("Manager") && !User.IsInRole("Admin"))
            {
                if (emp.OrganizationId != managerOrgId) return Forbid();
                model.SelectedRole = "Employee";
            }

            if (emp.User != null)
            {
                var targetRoles = await _userManager.GetRolesAsync(emp.User);
                if (targetRoles.Contains("Admin"))
                {
                    TempData["Error"] = "Operação Proibida: Não pode modificar dados de Administradores globais.";
                    return RedirectToAction(nameof(ListEmployees));
                }
            }

            if (!ModelState.IsValid)
            {
                await PopulateLists(model, managerOrgId);
                return View($"{ViewPath}EditEmployee.cshtml", model);
            }

            emp.FullName = model.FullName;
            emp.EmployeeNumber = model.EmployeeNumber;
            emp.Department = model.Department;
            emp.IsActive = model.IsActive;

            if (User.IsInRole("Admin"))
            {
                emp.OrganizationId = model.OrganizationId;
            }

            if (emp.User != null)
            {
                emp.User.Email = model.Email;
                emp.User.UserName = model.Email;
                emp.User.NormalizedEmail = model.Email.ToUpper();
                emp.User.NormalizedUserName = model.Email.ToUpper();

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
            {
                return Forbid();
            }

            var targetRoles = await _userManager.GetRolesAsync(emp.User);
            if (targetRoles.Contains("Admin"))
            {
                TempData["Error"] = "Impossível processar: A password de uma conta Admin não pode ser alterada externamente.";
                return RedirectToAction(nameof(ListEmployees));
            }

            var token = await _userManager.GeneratePasswordResetTokenAsync(emp.User);
            var result = await _userManager.ResetPasswordAsync(emp.User, token, newPassword);

            if (result.Succeeded)
            {
                TempData["Success"] = "Password redefinida com sucesso!";
            }
            else
            {
                TempData["Error"] = "Erro ao redefinir password: " + string.Join(", ", result.Errors.Select(e => e.Description));
            }

            return RedirectToAction(nameof(EditEmployee), new { id });
        }
        [HttpPost("DeleteEmployee/{id:int}")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteEmployee(int id)
        {
            if (!User.IsInRole("Admin")) return Forbid();

            using var transaction = await _context.Database.BeginTransactionAsync();

            try
            {
                // 1. Procurar o colaborador que queremos eliminar
                var emp = await _context.Employees
                    .IgnoreQueryFilters()
                    .FirstOrDefaultAsync(e => e.Id == id);

                if (emp == null) return NotFound();

                string? userId = emp.UserId;

                // 2. Proteção contra eliminação de Administradores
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

                // 3. Limpar tabelas dependentes do EmployeeId (Picagens e Localizações)
                var linkedLocations = await _context.Set<EmployeeWorkLocation>().Where(wl => wl.EmployeeId == id).ToListAsync();
                if (linkedLocations.Any()) _context.RemoveRange(linkedLocations);

                var linkedEntries = await _context.TimeClockEntries.IgnoreQueryFilters().Where(t => t.EmployeeId == id).ToListAsync();
                if (linkedEntries.Any()) _context.TimeClockEntries.RemoveRange(linkedEntries);

                // 4. Apagar o Colaborador alvo
                _context.Employees.Remove(emp);
                await _context.SaveChangesAsync(); // Grava imediatamente para libertar este registo

                // 5. VERIFICAÇÃO CRUCIAL PARA DUPLICADOS:
                // Verificamos se ainda existe OUTRO colaborador na base de dados a usar o mesmo UserId
                if (!string.IsNullOrEmpty(userId))
                {
                    bool userAindaEmUso = await _context.Employees
                        .IgnoreQueryFilters()
                        .AnyAsync(e => e.UserId == userId);

                    // Só tentamos apagar o utilizador do Identity se MAIS NINGUÉM o estiver a usar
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
                var realMessage = ex.InnerException != null ? ex.InnerException.Message : ex.Message;
                TempData["Error"] = $"Erro ao eliminar: {realMessage}";
            }

            return RedirectToAction(nameof(ListEmployees));
        }
    }
}
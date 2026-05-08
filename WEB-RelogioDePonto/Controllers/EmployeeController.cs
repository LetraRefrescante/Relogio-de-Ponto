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
    public class EmployeeController : Controller
    {
        private readonly UserManager<IdentityUser> _userManager;
        private readonly ApplicationDbContext _context;
        private const string ViewBase = "~/Views/Admin/Employees/";

        public EmployeeController(UserManager<IdentityUser> userManager, ApplicationDbContext context)
        {
            _userManager = userManager;
            _context = context;
        }

        // --- MÉTODOS AUXILIARES ---

        private async Task<int?> GetLoggedUserOrganizationId()
        {
            var userId = _userManager.GetUserId(User);
            if (string.IsNullOrEmpty(userId)) return null;

            var employee = await _context.Employees
                .IgnoreQueryFilters()
                .AsNoTracking()
                .FirstOrDefaultAsync(e => e.UserId == userId);

            return employee?.OrganizationId;
        }

        private async Task<List<SelectListItem>> GetFilteredOrganizations(int? managerOrgId)
        {
            var query = _context.Organizations.AsNoTracking();

            if (!User.IsInRole("Admin"))
            {
                query = query.Where(o => o.Id == managerOrgId);
            }

            return await query
                .Select(o => new SelectListItem { Value = o.Id.ToString(), Text = o.Name })
                .ToListAsync();
        }

        private List<SelectListItem> GetAvailableRoles()
        {
            var list = new List<SelectListItem>();
            if (User.IsInRole("Admin"))
            {
                list.Add(new SelectListItem { Value = "Manager", Text = "Gestor" });
                list.Add(new SelectListItem { Value = "Employee", Text = "Colaborador" });
            }
            else
            {
                // Manager só pode criar Colaboradores
                list.Add(new SelectListItem { Value = "Employee", Text = "Colaborador" });
            }
            return list;
        }

        // --- ACÇÕES ---

        public async Task<IActionResult> ListEmployees()
        {
            var query = _context.Employees
                .IgnoreQueryFilters()
                .Include(e => e.Organization)
                .Include(e => e.User)
                .AsNoTracking()
                .AsQueryable();

            if (User.IsInRole("Manager") && !User.IsInRole("Admin"))
            {
                var orgId = await GetLoggedUserOrganizationId();
                query = query.Where(e => e.OrganizationId == orgId);
            }

            var employees = await query.OrderBy(e => e.FullName).ToListAsync();
            return View($"{ViewBase}ListEmployees.cshtml", employees);
        }

        [HttpGet]
        public async Task<IActionResult> CreateEmployee()
        {
            var orgId = await GetLoggedUserOrganizationId();

            // Se orgId for null aqui, significa que o utilizador logado 
            // (Admin ou Manager) não tem uma ficha na tabela Employees.
            if (orgId == null && !User.IsInRole("Admin"))
            {
                TempData["Error"] = "A sua conta não está vinculada a nenhuma organização.";
                return RedirectToAction(nameof(ListEmployees));
            }

            var model = new CreateEmployeeViewModel
            {
                Organizations = await GetFilteredOrganizations(orgId),
                Roles = GetAvailableRoles(),
                OrganizationId = orgId ?? 0,
                SelectedRole = "Employee"
            };

            return View($"{ViewBase}CreateEmployee.cshtml", model);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CreateEmployee(CreateEmployeeViewModel model)
        {
            var currentOrgId = await GetLoggedUserOrganizationId();

            // Validação de Segurança para Managers
            if (!User.IsInRole("Admin"))
            {
                if (currentOrgId == null)
                {
                    ModelState.AddModelError(string.Empty, "Erro: A sua conta de gestor não está vinculada a uma empresa.");
                }
                else
                {
                    model.OrganizationId = currentOrgId.Value;
                    model.SelectedRole = "Employee";
                }
            }

            if (ModelState.IsValid)
            {
                // 1. Criar o Utilizador de Autenticação (Identity)
                var user = new IdentityUser { UserName = model.Email, Email = model.Email, EmailConfirmed = true };
                var result = await _userManager.CreateAsync(user, model.Password);

                if (result.Succeeded)
                {
                    // 2. Atribuir a Role
                    await _userManager.AddToRoleAsync(user, model.SelectedRole ?? "Employee");

                    // 3. Criar o Perfil de Employee (Tabela de Negócio)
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

                // Adicionar erros do Identity (ex: password fraca) ao ModelState
                foreach (var error in result.Errors)
                    ModelState.AddModelError(string.Empty, error.Description);
            }

            // Se chegou aqui, recarrega os dados da view
            model.Organizations = await GetFilteredOrganizations(currentOrgId);
            model.Roles = GetAvailableRoles();
            return View($"{ViewBase}CreateEmployee.cshtml", model);
        }

        [HttpGet]
        public async Task<IActionResult> EditEmployee(int id)
        {
            var employee = await _context.Employees
                .IgnoreQueryFilters()
                .Include(e => e.User)
                .FirstOrDefaultAsync(e => e.Id == id);

            if (employee == null || employee.User == null) return NotFound();

            var managerOrgId = await GetLoggedUserOrganizationId();

            if (!User.IsInRole("Admin") && employee.OrganizationId != managerOrgId)
            {
                TempData["Error"] = "Acesso negado.";
                return RedirectToAction(nameof(ListEmployees));
            }

            var currentRoles = await _userManager.GetRolesAsync(employee.User);
            if (currentRoles.Contains("Admin"))
            {
                TempData["Error"] = "Não é possível editar Administradores aqui.";
                return RedirectToAction(nameof(ListEmployees));
            }

            var model = new EditEmployeeViewModel
            {
                Id = employee.Id,
                FullName = employee.FullName,
                EmployeeNumber = employee.EmployeeNumber,
                Department = employee.Department,
                OrganizationId = employee.OrganizationId,
                IsActive = employee.IsActive,
                SelectedRole = currentRoles.FirstOrDefault() ?? "Employee",
                Organizations = await GetFilteredOrganizations(managerOrgId),
                Roles = GetAvailableRoles()
            };

            return View($"{ViewBase}EditEmployee.cshtml", model);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> EditEmployee(EditEmployeeViewModel model)
        {
            var employee = await _context.Employees
                .IgnoreQueryFilters()
                .Include(e => e.User)
                .FirstOrDefaultAsync(e => e.Id == model.Id);

            if (employee == null || employee.User == null) return NotFound();

            var managerOrgId = await GetLoggedUserOrganizationId();

            if (ModelState.IsValid)
            {
                var currentRoles = await _userManager.GetRolesAsync(employee.User);

                // Impedir alteração de Admin por quem não é Admin
                if (currentRoles.Contains("Admin")) return Forbid();

                employee.FullName = model.FullName;
                employee.EmployeeNumber = model.EmployeeNumber;
                employee.Department = model.Department;
                employee.IsActive = model.IsActive;

                if (User.IsInRole("Admin"))
                {
                    employee.OrganizationId = model.OrganizationId;
                    if (model.SelectedRole != null && !currentRoles.Contains(model.SelectedRole))
                    {
                        await _userManager.RemoveFromRolesAsync(employee.User, currentRoles);
                        await _userManager.AddToRoleAsync(employee.User, model.SelectedRole);
                    }
                }

                _context.Update(employee);
                await _context.SaveChangesAsync();

                TempData["Success"] = "Atualizado com sucesso!";
                return RedirectToAction(nameof(ListEmployees));
            }

            model.Organizations = await GetFilteredOrganizations(managerOrgId);
            model.Roles = GetAvailableRoles();
            return View($"{ViewBase}EditEmployee.cshtml", model);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> DeleteEmployee(int id)
        {
            // 1. Procurar o Employee ignorando filtros (essencial para o Admin limpar tudo)
            var employee = await _context.Employees
                .IgnoreQueryFilters()
                .Include(e => e.User)
                .FirstOrDefaultAsync(e => e.Id == id);

            if (employee == null) return NotFound();

            var user = employee.User;

            using var transaction = await _context.Database.BeginTransactionAsync();
            try
            {
                // 2. Limpar Histórico de Ponto
                var timeEntries = await _context.TimeClockEntries
                    .IgnoreQueryFilters() // Ignora o filtro que causa o erro de coluna
                    .Where(t => t.EmployeeId == id)
                    .ToListAsync();
                _context.TimeClockEntries.RemoveRange(timeEntries);

                // 3. Limpar Alocações de Locais de Trabalho
                var workLocs = await _context.EmployeeWorkLocations
                    .IgnoreQueryFilters()
                    .Where(w => w.EmployeeId == id)
                    .ToListAsync();
                _context.EmployeeWorkLocations.RemoveRange(workLocs);

                // 4. Remover o Employee
                _context.Employees.Remove(employee);

                // Guardar mudanças no BD para libertar a Foreign Key do AspNetUser
                await _context.SaveChangesAsync();

                // 5. Remover o Login (IdentityUser)
                if (user != null)
                {
                    // Impede que o Admin se apague a si próprio
                    if (user.Id == _userManager.GetUserId(User))
                    {
                        throw new Exception("Operação cancelada: Não pode apagar a sua própria conta de utilizador.");
                    }

                    var result = await _userManager.DeleteAsync(user);
                    if (!result.Succeeded)
                    {
                        throw new Exception("Erro ao apagar login: " + string.Join(", ", result.Errors.Select(e => e.Description)));
                    }
                }

                await transaction.CommitAsync();
                TempData["Success"] = "Colaborador e todos os registos associados foram eliminados.";
            }
            catch (Exception ex)
            {
                await transaction.RollbackAsync();
                // Se houver erro de coluna, o ex.Message dirá qual é
                TempData["Error"] = "Erro fatal: " + ex.Message;
            }

            return RedirectToAction(nameof(ListEmployees));
        }
    }
}
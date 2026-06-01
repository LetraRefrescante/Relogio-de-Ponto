using System;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Extensions.Logging;
using Microsoft.EntityFrameworkCore;
using WEB_RelogioDePonto.Data;
using WEB_RelogioDePonto.Models;

namespace WEB_RelogioDePonto.Areas.Identity.Pages.Account.Manage
{
    public class DeletePersonalDataModel : PageModel
    {
        private readonly UserManager<IdentityUser> _userManager;
        private readonly SignInManager<IdentityUser> _signInManager;
        private readonly ILogger<DeletePersonalDataModel> _logger;
        private readonly ApplicationDbContext _context;

        public DeletePersonalDataModel(
            UserManager<IdentityUser> userManager,
            SignInManager<IdentityUser> signInManager,
            ILogger<DeletePersonalDataModel> logger,
            ApplicationDbContext context)
        {
            _userManager = userManager;
            _signInManager = signInManager;
            _logger = logger;
            _context = context;
        }

        [BindProperty]
        public InputModel Input { get; set; } = default!;

        public class InputModel
        {
            [Required]
            [DataType(DataType.Password)]
            public string Password { get; set; } = default!;
        }

        public bool RequirePassword { get; set; }

        public async Task<IActionResult> OnGet()
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null)
            {
                return NotFound($"Não foi possível carregar o utilizador com ID '{_userManager.GetUserId(User)}'.");
            }

            RequirePassword = await _userManager.HasPasswordAsync(user);
            return Page();
        }

        public async Task<IActionResult> OnPostAsync()
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null)
            {
                return NotFound($"Não foi possível carregar o utilizador com ID '{_userManager.GetUserId(User)}'.");
            }

            RequirePassword = await _userManager.HasPasswordAsync(user);
            if (RequirePassword)
            {
                if (!await _userManager.CheckPasswordAsync(user, Input.Password))
                {
                    ModelState.AddModelError(string.Empty, "Palavra-passe incorreta.");
                    return Page();
                }
            }

            // Início da Transação
            using var transaction = await _context.Database.BeginTransactionAsync();

            try
            {
                // 1. Procurar o Employee associado ao utilizador
                var employee = await _context.Employees
                    .IgnoreQueryFilters()
                    .FirstOrDefaultAsync(e => e.UserId == user.Id);

                if (employee != null)
                {
                    // 2. Apagar TODAS as dependências primeiro
                    // Apagar EmployeeWorkLocations
                    var linkedLocations = await _context.Set<EmployeeWorkLocation>()
                        .IgnoreQueryFilters()
                        .Where(wl => wl.EmployeeId == employee.Id)
                        .ToListAsync();

                    if (linkedLocations.Any())
                        _context.Set<EmployeeWorkLocation>().RemoveRange(linkedLocations);

                    // Apagar TimeClockEntries
                    var linkedEntries = await _context.TimeClockEntries
                        .IgnoreQueryFilters()
                        .Where(t => t.EmployeeId == employee.Id)
                        .ToListAsync();

                    if (linkedEntries.Any())
                        _context.TimeClockEntries.RemoveRange(linkedEntries);

                    // 3. Agora podemos apagar o Employee
                    _context.Employees.Remove(employee);

                    // 4. Salvar as alterações dos dados (Business Data) ANTES de apagar o User
                    await _context.SaveChangesAsync();
                }

                // 5. Agora removemos o utilizador do Identity
                var result = await _userManager.DeleteAsync(user);
                if (!result.Succeeded)
                {
                    throw new Exception("Erro ao apagar o utilizador: " + string.Join(", ", result.Errors.Select(e => e.Description)));
                }

                // 6. Se chegámos aqui, está tudo bem
                await transaction.CommitAsync();

                _logger.LogInformation("Utilizador com ID '{UserId}' eliminou a conta com sucesso.", user.Id);
            }
            catch (Exception ex)
            {
                await transaction.RollbackAsync(); // Reverte tudo se algo falhar
                _logger.LogError(ex, "Erro fatal ao apagar conta.");

                // Exibe o erro real para si, em vez de uma mensagem genérica
                var errorMessage = ex.InnerException != null ? ex.InnerException.Message : ex.Message;
                ModelState.AddModelError(string.Empty, $"Erro na base de dados: {errorMessage}");

                return Page();
            }

            await _signInManager.SignOutAsync();
            return Redirect("~/");
        }
    }
}
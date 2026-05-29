using System;
using System.ComponentModel.DataAnnotations;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using WEB_RelogioDePonto.Data; // Ajusta para o teu namespace correto da Data

namespace WEB_RelogioDePonto.Areas.Identity.Pages.Account.Manage
{
    public class IndexModel : PageModel
    {
        private readonly UserManager<IdentityUser> _userManager;
        private readonly SignInManager<IdentityUser> _signInManager;
        private readonly ApplicationDbContext _context;

        public IndexModel(
            UserManager<IdentityUser> userManager,
            SignInManager<IdentityUser> signInManager,
            ApplicationDbContext context)
        {
            _userManager = userManager;
            _signInManager = signInManager;
            _context = context;

            // Inicializar propriedades não-anuláveis para evitar o erro do construtor
            Username = string.Empty;
            EmployeeNumber = string.Empty;
            OrganizationName = string.Empty;
            DepartmentName = string.Empty;
            Input = new InputModel();
        }

        public string Username { get; set; }
        public string EmployeeNumber { get; set; }
        public string OrganizationName { get; set; }
        public string DepartmentName { get; set; }

        [TempData]
        public string? StatusMessage { get; set; } // O StatusMessage pode ser nulo

        [BindProperty]
        public InputModel Input { get; set; }

        public class InputModel
        {
            [Phone]
            [Display(Name = "Número de Telefone")]
            public string? PhoneNumber { get; set; } // Número de telefone pode ser nulo

            [Display(Name = "Nome Completo")]
            public string? FullName { get; set; } // Nome completo pode ser nulo na validação inicial
        }

        private async Task LoadAsync(IdentityUser user)
        {
            var userName = await _userManager.GetUserNameAsync(user);
            var phoneNumber = await _userManager.GetPhoneNumberAsync(user);

            Username = userName ?? "Sem Utilizador";

            // Procura a ficha de colaborador associada a este UserId do Identity
            var employee = await _context.Employees
                .Include(e => e.Organization)
                .Include(e => e.Department)
                .IgnoreQueryFilters()
                .AsNoTracking()
                .FirstOrDefaultAsync(e => e.UserId == user.Id);

            if (employee != null)
            {
                EmployeeNumber = employee.EmployeeNumber ?? "N/A";
                OrganizationName = employee.Organization?.Name ?? "Sem Organização";
                DepartmentName = employee.Department?.Name ?? "Sem Departamento";

                Input = new InputModel
                {
                    PhoneNumber = phoneNumber,
                    FullName = employee.FullName
                };
            }
            else
            {
                EmployeeNumber = "Não Associado";
                OrganizationName = "N/A";
                DepartmentName = "N/A";

                Input = new InputModel
                {
                    PhoneNumber = phoneNumber,
                    FullName = string.Empty
                };
            }
        }

        public async Task<IActionResult> OnGetAsync()
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null)
            {
                return NotFound($"Não foi possível carregar o utilizador com o ID '{_userManager.GetUserId(User)}'.");
            }

            await LoadAsync(user);
            return Page();
        }

        public async Task<IActionResult> OnPostAsync()
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null)
            {
                return NotFound($"Não foi possível carregar o utilizador com o ID '{_userManager.GetUserId(User)}'.");
            }

            if (!ModelState.IsValid)
            {
                await LoadAsync(user);
                return Page();
            }

            var phoneNumber = await _userManager.GetPhoneNumberAsync(user);
            if (Input.PhoneNumber != phoneNumber)
            {
                var setPhoneResult = await _userManager.SetPhoneNumberAsync(user, Input.PhoneNumber);
                if (!setPhoneResult.Succeeded)
                {
                    StatusMessage = "Erro inesperado ao tentar guardar o número de telefone.";
                    return RedirectToPage();
                }
            }

            // Tratamento seguro contra referências nulas ao atualizar o Nome Completo
            var employee = await _context.Employees.FirstOrDefaultAsync(e => e.UserId == user.Id);
            if (employee != null && Input.FullName != null && employee.FullName != Input.FullName)
            {
                employee.FullName = Input.FullName;
                _context.Update(employee);
                await _context.SaveChangesAsync();
            }

            await _signInManager.RefreshSignInAsync(user);
            StatusMessage = "O teu perfil foi atualizado com sucesso.";
            return RedirectToPage();
        }
    }
}
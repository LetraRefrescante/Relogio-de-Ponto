using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using WEB_RelogioDePonto.Data;
using WEB_RelogioDePonto.Models;
using WEB_RelogioDePonto.ViewModels;

namespace WEB_RelogioDePonto.Controllers
{
    [Authorize]
    public class HomeController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly UserManager<IdentityUser> _userManager;

        public HomeController(ApplicationDbContext context, UserManager<IdentityUser> userManager)
        {
            _context = context;
            _userManager = userManager;
        }

        public async Task<IActionResult> Index()
        {
            if (User.IsInRole("Admin") || User.IsInRole("Manager"))
            {
                return RedirectToAction("Index", "Admin");
            }

            var userId = _userManager.GetUserId(User);
            if (userId == null) return Challenge();

            // Busca única e segura. 
            // O IgnoreQueryFilters garante que, mesmo que o user esteja 'inativo', o sistema o encontra.
            var employee = await _context.Employees
                .IgnoreQueryFilters()
                .Include(e => e.Organization)
                .FirstOrDefaultAsync(e => e.UserId == userId);

            // SE NÃO EXISTIR, NÃO CRIA! Retorna um aviso.
            if (employee == null)
            {
                return View("ErrorAccess", (object)"O seu perfil de colaborador não foi encontrado. Contacte o administrador.");
            }

            var allowedLocations = await _context.EmployeeWorkLocations
                .Include(ewl => ewl.WorkLocation)
                .Where(ewl => ewl.EmployeeId == employee.Id && ewl.IsActive)
                .Select(ewl => ewl.WorkLocation)
                .ToListAsync();

            var startOfDay = DateTimeOffset.Now.Date;
            var lastEntry = await _context.TimeClockEntries
                .Where(t => t.EmployeeId == employee.Id && t.EntryDateTime >= startOfDay)
                .OrderByDescending(t => t.EntryDateTime)
                .FirstOrDefaultAsync();

            var viewModel = new HomeIndexViewModel
            {
                Employee = employee,
                AllowedLocations = allowedLocations!,
                LastEntryType = lastEntry?.EntryType
            };

            return View(viewModel);
        }
    }
}
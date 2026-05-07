using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using WEB_RelogioDePonto.Data;
using WEB_RelogioDePonto.Models;

namespace WEB_RelogioDePonto.Controllers
{
    [Authorize]
    public class SelfServiceController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly UserManager<IdentityUser> _userManager;

        public SelfServiceController(ApplicationDbContext context, UserManager<IdentityUser> userManager)
        {
            _context = context;
            _userManager = userManager;
        }

        public async Task<IActionResult> Index()
        {
            var userId = _userManager.GetUserId(User);

            // 1. Verificamos se o userId é nulo antes de usar na query
            if (string.IsNullOrEmpty(userId))
            {
                return Challenge();
            }

            var myData = await _context.Employees
                .Include(e => e.Organization)
                .FirstOrDefaultAsync(e => e.UserId == userId);

            if (myData == null)
            {
                return NotFound("Perfil de colaborador não encontrado.");
            }

            return View(myData);
        }

        public async Task<IActionResult> MyTimeClock()
        {
            var userId = _userManager.GetUserId(User);

            if (string.IsNullOrEmpty(userId))
            {
                return Challenge();
            }

            // 2. Usamos o operador '!' ou verificamos a navegação para evitar o aviso no Where
            var entries = await _context.TimeClockEntries
                .Include(t => t.WorkLocation)
                .Where(t => t.Employee != null && t.Employee.UserId == userId)
                .OrderByDescending(t => t.EntryDateTime)
                .ToListAsync();

            return View(entries);
        }
    }
}
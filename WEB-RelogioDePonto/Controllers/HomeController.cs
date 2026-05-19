using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Diagnostics;
using WEB_RelogioDePonto.Data;
using WEB_RelogioDePonto.Models;
using WEB_RelogioDePonto.ViewModels;

namespace WEB_RelogioDePonto.Controllers
{
    [Authorize]
    public class HomeController : Controller
    {
        private readonly ILogger<HomeController> _logger;
        private readonly ApplicationDbContext _context;
        private readonly UserManager<IdentityUser> _userManager;

        public HomeController(
            ILogger<HomeController> logger,
            ApplicationDbContext context,
            UserManager<IdentityUser> userManager)
        {
            _logger = logger;
            _context = context;
            _userManager = userManager;
        }

        public async Task<IActionResult> Index()
        {
            var userId = _userManager.GetUserId(User);
            if (userId == null) return Challenge();

            var employee = await _context.Employees
                .Include(e => e.Organization)
                .FirstOrDefaultAsync(e => e.UserId == userId);

            if (employee == null)
            {
                if (User.IsInRole("Admin") || User.IsInRole("Manager"))
                {
                    return RedirectToAction("Index", "Admin");
                }

                return NotFound("Perfil de colaborador não encontrado.");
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

        [AllowAnonymous]
        public IActionResult Privacy()
        {
            return View();
        }

        public IActionResult Map()
        {
            return View();
        }

        [AllowAnonymous]
        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        public IActionResult Error()
        {
            return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
        }
    }
}
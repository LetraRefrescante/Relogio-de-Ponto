using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using WEB_RelogioDePonto.Data;
using WEB_RelogioDePonto.Models;

namespace WEB_RelogioDePonto.Controllers
{
    [Authorize] // Garante que apenas utilizadores autenticados acedem
    public class SelfServiceController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly UserManager<IdentityUser> _userManager;

        public SelfServiceController(ApplicationDbContext context, UserManager<IdentityUser> userManager)
        {
            _context = context;
            _userManager = userManager;
        }

        // --- DASHBOARD PRINCIPAL (Ecrã de Picagem) ---
        // GET: /SelfService/Index
        public async Task<IActionResult> Index()
        {
            var userId = _userManager.GetUserId(User);

            if (string.IsNullOrEmpty(userId)) return Challenge();

            var myData = await _context.Employees
                .Include(e => e.Organization)
                .FirstOrDefaultAsync(e => e.UserId == userId);

            if (myData == null)
            {
                TempData["Error"] = "O seu perfil de colaborador ainda não foi configurado pelo administrador.";
                return RedirectToAction("Index", "Home");
            }

            return View(myData);
        }

        // --- HISTÓRICO DE PICAGENS ---
        // GET: /SelfService/MyTimeClock
        public async Task<IActionResult> MyTimeClock()
        {
            var userId = _userManager.GetUserId(User);

            if (string.IsNullOrEmpty(userId)) return Challenge();

            var entries = await _context.TimeClockEntries
                .Include(t => t.WorkLocation)
                .Where(t => t.Employee != null && t.Employee.UserId == userId)
                .OrderByDescending(t => t.EntryDateTime)
                .ToListAsync();

            return View(entries);
        }

        // --- ACÇÕES DE REGISTO (POST) ---

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ClockIn()
        {
            return await RegisterEntry(EntryType.ClockIn, "Entrada registada com sucesso!");
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ClockOut()
        {
            return await RegisterEntry(EntryType.ClockOut, "Saída registada com sucesso!");
        }

        // --- MÉTODO AUXILIAR PRIVADO ---
        // Evita repetição de código para entrada e saída
        private async Task<IActionResult> RegisterEntry(EntryType type, string successMessage)
        {
            var userId = _userManager.GetUserId(User);

            // Procuramos o colaborador associado ao IdentityUser logado
            var employee = await _context.Employees
                .FirstOrDefaultAsync(e => e.UserId == userId);

            if (employee == null)
            {
                TempData["Error"] = "Erro: Perfil de colaborador não encontrado.";
                return RedirectToAction(nameof(Index));
            }

            if (!employee.IsActive)
            {
                TempData["Error"] = "A sua conta está inativa. Contacte o administrador.";
                return RedirectToAction(nameof(Index));
            }

            // Criamos o novo registo de ponto
            var entry = new TimeClockEntry
            {
                EmployeeId = employee.Id,
                EntryDateTime = DateTime.Now,
                EntryType = type,
                IsLocationValid = true, // Por defeito aceitamos, no futuro podes validar GPS aqui
                CreatedAt = DateTime.Now
            };

            try
            {
                _context.TimeClockEntries.Add(entry);
                await _context.SaveChangesAsync();
                TempData["Success"] = successMessage;
            }
            catch (Exception)
            {
                TempData["Error"] = "Ocorreu um erro ao gravar o registo de ponto.";
            }

            return RedirectToAction(nameof(Index));
        }
    }
}
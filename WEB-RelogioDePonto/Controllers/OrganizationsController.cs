using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using WEB_RelogioDePonto.Data;
using WEB_RelogioDePonto.Models;
using WEB_RelogioDePonto.ViewModels;

namespace WEB_RelogioDePonto.Controllers
{
    [Authorize(Roles = "Admin")]
    public class OrganizationsController : Controller
    {
        private readonly ApplicationDbContext _context;
        private const string ViewPath = "~/Views/Admin/Organizations/";

        public OrganizationsController(ApplicationDbContext context)
        {
            _context = context;
        }

        public IActionResult Index() => RedirectToAction(nameof(ListOrganizations));

        // --- LISTAGEM ---
        [HttpGet]
        public async Task<IActionResult> ListOrganizations()
        {
            var orgs = await _context.Organizations
                .OrderByDescending(o => o.CreatedAt)
                .ToListAsync();
            return View($"{ViewPath}ListOrganizations.cshtml", orgs);
        }

        // --- CRIAR ---
        [HttpGet]
        public IActionResult CreateOrganization()
        {
            return View($"{ViewPath}CreateOrganization.cshtml", new OrganizationViewModel());
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CreateOrganization(OrganizationViewModel model)
        {
            if (!ModelState.IsValid)
                return View($"{ViewPath}CreateOrganization.cshtml", model);

            var org = new Organization
            {
                Name = model.Name,
                TaxNumber = model.TaxNumber,
                Address = model.Address ?? "",
                IsActive = true,
                CreatedAt = DateTimeOffset.UtcNow
            };

            _context.Organizations.Add(org);
            await _context.SaveChangesAsync();

            TempData["Success"] = "Organização criada com sucesso!";
            return RedirectToAction(nameof(ListOrganizations));
        }

        // --- EDITAR ---
        [HttpGet]
        public async Task<IActionResult> EditOrganization(int id)
        {
            var org = await _context.Organizations.FindAsync(id);
            if (org == null) return NotFound();

            var model = new OrganizationViewModel
            {
                Id = org.Id,
                Name = org.Name,
                TaxNumber = org.TaxNumber,
                Address = org.Address,
                IsActive = org.IsActive
                // CreatedAt não costuma ser editável, mantemos na base de dados
            };

            return View($"{ViewPath}EditOrganization.cshtml", model);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> EditOrganization(OrganizationViewModel model)
        {
            if (!ModelState.IsValid)
                return View($"{ViewPath}EditOrganization.cshtml", model);

            var org = await _context.Organizations.FindAsync(model.Id);
            if (org == null) return NotFound();

            org.Name = model.Name;
            org.TaxNumber = model.TaxNumber;
            org.Address = model.Address ?? "";
            org.IsActive = model.IsActive;

            try
            {
                _context.Update(org);
                await _context.SaveChangesAsync();
                TempData["Success"] = "Organização atualizada!";
                return RedirectToAction(nameof(ListOrganizations));
            }
            catch (DbUpdateConcurrencyException)
            {
                ModelState.AddModelError("", "Erro de concorrência ao salvar. Tente novamente.");
                return View($"{ViewPath}EditOrganization.cshtml", model);
            }
        }

        // --- ELIMINAR ---
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteOrganization(int id)
        {
            var org = await _context.Organizations.FindAsync(id);
            if (org == null) return NotFound();

            // Verifica se existem funcionários antes de apagar
            bool hasEmployees = await _context.Employees.AnyAsync(e => e.OrganizationId == id);

            if (hasEmployees)
            {
                TempData["Error"] = $"Não é possível remover '{org.Name}' porque existem colaboradores associados.";
                return RedirectToAction(nameof(EditOrganization), new { id = id });
            }

            _context.Organizations.Remove(org);
            await _context.SaveChangesAsync();
            TempData["Success"] = "Organização eliminada com sucesso!";

            return RedirectToAction(nameof(ListOrganizations));
        }
    }
}
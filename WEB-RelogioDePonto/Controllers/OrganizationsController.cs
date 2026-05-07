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
        private const string ViewBase = "~/Views/Admin/Organizations/";

        public OrganizationsController(ApplicationDbContext context)
        {
            _context = context;
        }

        public IActionResult Index() => RedirectToAction(nameof(ListOrganizations));

        // LISTAGEM
        public async Task<IActionResult> ListOrganizations()
        {
            var orgs = await _context.Organizations.OrderByDescending(o => o.CreatedAt).ToListAsync();
            return View("~/Views/Admin/Organizations/ListOrganizations.cshtml", orgs);
        }

        // CRIAR
        [HttpGet]
        public IActionResult CreateOrganization()
        {
            return View("~/Views/Admin/Organizations/CreateOrganization.cshtml", new OrganizationViewModel());
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CreateOrganization(OrganizationViewModel model)
        {
            if (ModelState.IsValid)
            {
                var org = new Organization
                {
                    Name = model.Name,
                    TaxNumber = model.TaxNumber,
                    Address = model.Address,
                    IsActive = true,
                    CreatedAt = DateTimeOffset.UtcNow
                };

                _context.Organizations.Add(org);
                await _context.SaveChangesAsync();

                TempData["Success"] = "Organização criada com sucesso!";
                return RedirectToAction(nameof(ListOrganizations));
            }
            return View("~/Views/Admin/Organizations/CreateOrganization.cshtml", model);
        }

        // EDITAR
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
                IsActive = org.IsActive,
                CreatedAt = org.CreatedAt
            };

            return View("~/Views/Admin/Organizations/EditOrganization.cshtml", model);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> EditOrganization(OrganizationViewModel model)
        {
            if (ModelState.IsValid)
            {
                var org = await _context.Organizations.FindAsync(model.Id);
                if (org == null) return NotFound();

                // Atualizamos apenas os campos permitidos pelo ViewModel
                org.Name = model.Name;
                org.TaxNumber = model.TaxNumber;
                org.Address = model.Address;
                org.IsActive = model.IsActive;

                try
                {
                    _context.Update(org);
                    await _context.SaveChangesAsync();
                    TempData["Success"] = "Atualizada com sucesso!";
                    return RedirectToAction(nameof(ListOrganization));
                }
                catch (DbUpdateConcurrencyException)
                {
                    ModelState.AddModelError("", "Erro de concorrência ao salvar. Tente novamente.");
                }
            }
            return View($"{ViewBase}EditOrganization.cshtml", model);
        }

        // --- DELETE ---
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteOrganization(int id)
        {
            var org = await _context.Organizations.FindAsync(id);
            if (org == null) return NotFound();

            bool hasEmployees = await _context.Employees.AnyAsync(e => e.OrganizationId == id);

            if (hasEmployees)
            {
                TempData["Error"] = $"Não é possível remover '{org.Name}' porque existem colaboradores associados.";
                return RedirectToAction(nameof(EditOrganization), new { id = id });
            }

                TempData["Success"] = "Organização atualizada!";
                return RedirectToAction(nameof(ListOrganizations));
            }
            return View("~/Views/Admin/Organizations/EditOrganization.cshtml", model);
        }
    }
}
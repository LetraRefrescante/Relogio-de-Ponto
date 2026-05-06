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

        public OrganizationsController(ApplicationDbContext context)
        {
            _context = context;
        }

        // LISTAGEM
        public async Task<IActionResult> Index()
        {
            var orgs = await _context.Organizations.OrderByDescending(o => o.CreatedAt).ToListAsync();
            return View(orgs);
        }

        // GET: CRIAR
        [HttpGet]
        public IActionResult Create()
        {
            return View(new OrganizationViewModel());
        }

        // POST: CRIAR
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(OrganizationViewModel model)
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
                return RedirectToAction(nameof(Index));
            }
            return View(model);
        }

        // GET: EDITAR
        [HttpGet]
        public async Task<IActionResult> Edit(int id)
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

            return View(model);
        }

        // POST: EDITAR
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(OrganizationViewModel model)
        {
            if (ModelState.IsValid)
            {
                var org = await _context.Organizations.FindAsync(model.Id);
                if (org == null) return NotFound();

                org.Name = model.Name;
                org.TaxNumber = model.TaxNumber;
                org.Address = model.Address;
                org.IsActive = model.IsActive;

                _context.Update(org);
                await _context.SaveChangesAsync();

                TempData["Success"] = "Dados da empresa atualizados!";
                return RedirectToAction(nameof(Index));
            }
            return View(model);
        }
    }
}
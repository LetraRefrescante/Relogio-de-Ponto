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
    [Route("WorkLocations")]
    public class WorkLocationsController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly UserManager<IdentityUser> _userManager;
        private const string ViewPath = "~/Views/Admin/WorkLocations/";

        public WorkLocationsController(ApplicationDbContext context, UserManager<IdentityUser> userManager)
        {
            _context = context;
            _userManager = userManager;
        }

        // --- MÉTODOS AUXILIARES ---
        // --- OBTER ORGANIZATION ID ---
        private async Task<int?> GetLoggedUserOrganizationId()
        {
            var userId = _userManager.GetUserId(User);
            if (userId == null) return null;

            var emp = await _context.Employees
                .IgnoreQueryFilters()
                .AsNoTracking()
                .FirstOrDefaultAsync(e => e.UserId == userId);

            return emp?.OrganizationId;
        }

        // --- OBTER LISTA DE ORGANIZAÇÕES PARA SELECT ---
        private async Task<List<SelectListItem>> GetOrgsList(int? managerOrgId)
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

        // --- AÇÕES ---
        // --- LISTAR LOCAIS DE TRABALHO ---

        [HttpGet("ListWorkLocations")]
        public async Task<IActionResult> ListWorkLocations()
        {
            var query = _context.WorkLocations
                .IgnoreQueryFilters()
                .Include(w => w.Organization)
                .AsNoTracking()
                .AsQueryable();

            if (User.IsInRole("Manager") && !User.IsInRole("Admin"))
            {
                var orgId = await GetLoggedUserOrganizationId();
                if (orgId == null) return View($"{ViewPath}ListWorkLocations.cshtml", new List<WorkLocation>());

                query = query.Where(w => w.OrganizationId == orgId);
            }

            var locations = await query.OrderBy(w => w.Name).ToListAsync();
            return View($"{ViewPath}ListWorkLocations.cshtml", locations);
        }

        // --- CRIAR LOCAL DE TRABALHO ---

        [HttpGet("CreateWorkLocation")]
        public async Task<IActionResult> CreateWorkLocation()
        {
            var orgId = await GetLoggedUserOrganizationId();

            if (orgId == null && !User.IsInRole("Admin"))
            {
                TempData["Error"] = "A sua conta de gestor não está vinculada a nenhuma organização.";
                return RedirectToAction(nameof(ListWorkLocations));
            }

            var model = new WorkLocationViewModel
            {
                OrganizationId = orgId ?? 0,
                IsActive = true,
                RequiresGeofence = true, // Ativado por default
                AllowedRadiusMeters = 300, // Valor padrão de 300m
                Organizations = await GetOrgsList(orgId)
            };

            return View($"{ViewPath}CreateWorkLocation.cshtml", model);
        }

        [HttpPost("CreateWorkLocation")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CreateWorkLocation(WorkLocationViewModel model)
        {
            var currentOrgId = await GetLoggedUserOrganizationId();

            if (!User.IsInRole("Admin"))
            {
                if (currentOrgId == null)
                {
                    ModelState.AddModelError(string.Empty, "Erro: A sua conta não está vinculada a uma empresa.");
                }
                else
                {
                    model.OrganizationId = currentOrgId.Value;
                }
            }

            // Validação de intervalo (100 - 500)
            if (model.RequiresGeofence)
            {
                if (!model.AllowedRadiusMeters.HasValue || model.AllowedRadiusMeters < 100 || model.AllowedRadiusMeters > 500)
                {
                    ModelState.AddModelError(nameof(model.AllowedRadiusMeters), "O raio deve estar entre 100 e 500 metros.");
                }
            }

            if (ModelState.IsValid)
            {
                var loc = new WorkLocation
                {
                    Name = model.Name,
                    Address = model.Address,
                    LocationType = model.LocationType,
                    OrganizationId = model.OrganizationId,
                    Latitude = model.Latitude ?? 0,
                    Longitude = model.Longitude ?? 0,
                    AllowedRadiusMeters = model.RequiresGeofence ? (model.AllowedRadiusMeters ?? 0) : 0,
                    IsActive = model.IsActive
                };

                _context.WorkLocations.Add(loc);
                await _context.SaveChangesAsync();

                TempData["Success"] = "Local de trabalho criado com sucesso!";
                return RedirectToAction(nameof(ListWorkLocations));
            }

            model.Organizations = await GetOrgsList(currentOrgId);
            return View($"{ViewPath}CreateWorkLocation.cshtml", model);
        }

        // --- EDITAR LOCAL DE TRABALHO ---
        [HttpGet("EditWorkLocation/{id:int}")]
        public async Task<IActionResult> EditWorkLocation(int id)
        {
            var loc = await _context.WorkLocations
                .IgnoreQueryFilters()
                .AsNoTracking()
                .FirstOrDefaultAsync(l => l.Id == id);

            if (loc == null) return NotFound();

            var managerOrgId = await GetLoggedUserOrganizationId();

            if (User.IsInRole("Manager") && !User.IsInRole("Admin"))
            {
                if (loc.OrganizationId != managerOrgId)
                {
                    TempData["Error"] = "Acesso negado. Este local pertence a outra organização.";
                    return RedirectToAction(nameof(ListWorkLocations));
                }
            }

            var model = new WorkLocationViewModel
            {
                Id = loc.Id,
                Name = loc.Name,
                Address = loc.Address,
                LocationType = loc.LocationType,
                OrganizationId = loc.OrganizationId,
                Latitude = loc.Latitude,
                Longitude = loc.Longitude,
                RequiresGeofence = loc.AllowedRadiusMeters > 0,
                AllowedRadiusMeters = loc.AllowedRadiusMeters > 0 ? loc.AllowedRadiusMeters : 300,
                IsActive = loc.IsActive,
                Organizations = await GetOrgsList(managerOrgId)
            };

            return View($"{ViewPath}EditWorkLocation.cshtml", model);
        }

        [HttpPost("EditWorkLocation/{id:int}")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> EditWorkLocation(int id, WorkLocationViewModel model)
        {
            var managerOrgId = await GetLoggedUserOrganizationId();

            // Validação de intervalo (100 - 500)
            if (model.RequiresGeofence)
            {
                if (!model.AllowedRadiusMeters.HasValue || model.AllowedRadiusMeters < 100 || model.AllowedRadiusMeters > 500)
                {
                    ModelState.AddModelError(nameof(model.AllowedRadiusMeters), "O raio deve estar entre 100 e 500 metros.");
                }
            }

            if (!ModelState.IsValid)
            {
                model.Organizations = await GetOrgsList(managerOrgId);
                return View($"{ViewPath}EditWorkLocation.cshtml", model);
            }

            var loc = await _context.WorkLocations
                .IgnoreQueryFilters()
                .FirstOrDefaultAsync(l => l.Id == id);

            if (loc == null) return NotFound();

            if (User.IsInRole("Manager") && !User.IsInRole("Admin"))
            {
                if (loc.OrganizationId != managerOrgId) return Forbid();
            }

            loc.Name = model.Name;
            loc.Address = model.Address;
            loc.LocationType = model.LocationType;

            loc.Latitude = model.Latitude ?? 0;
            loc.Longitude = model.Longitude ?? 0;

            loc.AllowedRadiusMeters = model.RequiresGeofence ? (model.AllowedRadiusMeters ?? 0) : 0;
            loc.IsActive = model.IsActive;

            if (User.IsInRole("Admin"))
            {
                loc.OrganizationId = model.OrganizationId;
            }

            _context.Update(loc);
            await _context.SaveChangesAsync();

            TempData["Success"] = "Local atualizado com sucesso!";
            return RedirectToAction(nameof(ListWorkLocations));
        }

        // --- APAGAR LOCAL DE TRABALHO ---

        [HttpPost("DeleteWorkLocation/{id:int}")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteWorkLocation(int id)
        {
            var loc = await _context.WorkLocations
                .IgnoreQueryFilters()
                .FirstOrDefaultAsync(l => l.Id == id);

            if (loc == null) return NotFound();

            if (User.IsInRole("Manager") && !User.IsInRole("Admin"))
            {
                var orgId = await GetLoggedUserOrganizationId();
                if (loc.OrganizationId != orgId) return Forbid();
            }

            try
            {
                _context.WorkLocations.Remove(loc);
                await _context.SaveChangesAsync();
                TempData["Success"] = "Local eliminado com sucesso.";
            }
            catch (DbUpdateException)
            {
                TempData["Error"] = "Não foi possível eliminar o local. Certifique-se de que não existem colaboradores ou picagens de ponto associadas a este estaleiro.";
            }
            catch (Exception ex)
            {
                TempData["Error"] = "Ocorreu um erro ao eliminar: " + ex.Message;
            }

            return RedirectToAction(nameof(ListWorkLocations));
        }
    }
}
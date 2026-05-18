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

        private async Task<int?> GetLoggedUserOrganizationId()
        {
            var userId = _userManager.GetUserId(User);
            if (string.IsNullOrEmpty(userId)) return null;

            var emp = await _context.Employees
                .IgnoreQueryFilters()
                .AsNoTracking()
                .FirstOrDefaultAsync(e => e.UserId == userId);

            return emp?.OrganizationId;
        }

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
                RequiresGeofence = false, // Desativado por padrão
                AllowedRadiusMeters = null,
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

            // MODIFICADO: Validação foca-se exclusivamente na Checkmark / Switch
            if (model.RequiresGeofence && !model.AllowedRadiusMeters.HasValue)
            {
                ModelState.AddModelError(nameof(model.AllowedRadiusMeters), "Como ativou a limitação por raio, deve definir um valor entre 100 e 1000 metros.");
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

                    // Se a checkmark estiver ativa, grava o valor, caso contrário limpa para 0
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

                // Se na base de dados o raio for maior que 0, a Checkmark inicia como ativa (true)
                RequiresGeofence = loc.AllowedRadiusMeters > 0,
                AllowedRadiusMeters = loc.AllowedRadiusMeters > 0 ? loc.AllowedRadiusMeters : null,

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

            // MODIFICADO: Validação idêntica baseada na Checkmark para o método de Edição
            if (model.RequiresGeofence && !model.AllowedRadiusMeters.HasValue)
            {
                ModelState.AddModelError(nameof(model.AllowedRadiusMeters), "Como ativou a limitação por raio, deve definir um valor entre 100 e 1000 metros.");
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
            loc.Latitude = model.Latitude ?? loc.Latitude;
            loc.Longitude = model.Longitude ?? loc.Longitude;

            // Se o switch estiver ligado, salva o raio submetido. Caso contrário, repõe a 0.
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
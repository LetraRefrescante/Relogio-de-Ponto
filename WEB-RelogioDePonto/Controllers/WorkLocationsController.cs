using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using WEB_RelogioDePonto.Data;
using WEB_RelogioDePonto.Models;
using WEB_RelogioDePonto.ViewModels;

namespace WEB_RelogioDePonto.Controllers
{
    [Authorize(Roles = "Admin,Manager")]
    public class WorkLocationsController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly Microsoft.AspNetCore.Identity.UserManager<Microsoft.AspNetCore.Identity.IdentityUser> _userManager;
        private const string ViewPath = "~/Views/Admin/WorkLocations/";

        public WorkLocationsController(ApplicationDbContext context, Microsoft.AspNetCore.Identity.UserManager<Microsoft.AspNetCore.Identity.IdentityUser> userManager)
        {
            _context = context;
            _userManager = userManager;
        }

        private async Task<int?> GetLoggedUserOrganizationId()
        {
            var userId = _userManager.GetUserId(User);
            var emp = await _context.Employees.IgnoreQueryFilters().FirstOrDefaultAsync(e => e.UserId == userId);
            return emp?.OrganizationId;
        }

        public async Task<IActionResult> ListWorkLocations()
        {
            var query = _context.WorkLocations
                .IgnoreQueryFilters()
                .Include(w => w.Organization)
                .AsNoTracking();

            if (User.IsInRole("Manager") && !User.IsInRole("Admin"))
            {
                var orgId = await GetLoggedUserOrganizationId();
                if (orgId == null) return View($"{ViewPath}ListWorkLocations.cshtml", new List<WorkLocation>());

                query = query.Where(w => w.OrganizationId == orgId);
            }

            var locations = await query.OrderBy(w => w.Name).ToListAsync();
            return View($"{ViewPath}ListWorkLocations.cshtml", locations);
        }

        [HttpGet]
        public async Task<IActionResult> CreateWorkLocation()
        {
            var orgId = await GetLoggedUserOrganizationId();
            var model = new WorkLocationViewModel
            {
                OrganizationId = orgId ?? 0,
                Organizations = await GetOrgsList(orgId)
            };
            return View($"{ViewPath}CreateWorkLocation.cshtml", model);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CreateWorkLocation(WorkLocationViewModel model)
        {
            if (ModelState.IsValid)
            {
                var loc = new WorkLocation
                {
                    Name = model.Name,
                    OrganizationId = model.OrganizationId,
                    LocationType = model.LocationType,
                    Address = model.Address,
                    Latitude = model.Latitude ?? 0,
                    Longitude = model.Longitude ?? 0,
                    AllowedRadiusMeters = model.AllowedRadiusMeters,
                    IsActive = model.IsActive
                };
                _context.Add(loc);
                await _context.SaveChangesAsync();
                return RedirectToAction(nameof(ListWorkLocations));
            }
            model.Organizations = await GetOrgsList(await GetLoggedUserOrganizationId());
            return View($"{ViewPath}CreateWorkLocation.cshtml", model);
        }

        [HttpGet]
        public async Task<IActionResult> EditWorkLocation(int id)
        {
            var loc = await _context.WorkLocations.FindAsync(id);
            if (loc == null) return NotFound();

            var model = new WorkLocationViewModel
            {
                Id = loc.Id,
                Name = loc.Name,
                Address = loc.Address,
                LocationType = loc.LocationType,
                OrganizationId = loc.OrganizationId,
                Latitude = loc.Latitude,
                Longitude = loc.Longitude,
                AllowedRadiusMeters = loc.AllowedRadiusMeters,
                IsActive = loc.IsActive,
                Organizations = await GetOrgsList(await GetLoggedUserOrganizationId())
            };
            return View($"{ViewPath}EditWorkLocation.cshtml", model);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> EditWorkLocation(WorkLocationViewModel model)
        {
            if (ModelState.IsValid)
            {
                var loc = await _context.WorkLocations.FindAsync(model.Id);

                // Se o 'loc' for nulo, paramos logo aqui para evitar a desreferência
                if (loc == null) return NotFound();

                loc.Name = model.Name;
                loc.Address = model.Address;
                loc.LocationType = model.LocationType;
                loc.Latitude = model.Latitude ?? loc.Latitude;
                loc.Longitude = model.Longitude ?? loc.Longitude;
                loc.AllowedRadiusMeters = model.AllowedRadiusMeters;
                loc.IsActive = model.IsActive;

                _context.Update(loc);
                await _context.SaveChangesAsync();
                return RedirectToAction(nameof(ListWorkLocations));
            }
            return View($"{ViewPath}EditWorkLocation.cshtml", model);
        }

        private async Task<List<SelectListItem>> GetOrgsList(int? orgId)
        {
            var query = _context.Organizations.AsNoTracking();
            if (!User.IsInRole("Admin")) query = query.Where(o => o.Id == orgId);
            return await query.Select(o => new SelectListItem { Value = o.Id.ToString(), Text = o.Name }).ToListAsync();
        }
    }
}
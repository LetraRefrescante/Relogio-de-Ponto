using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System;
using System.Threading.Tasks;
using WEB_RelogioDePonto.Data;
using WEB_RelogioDePonto.Models;

namespace WEB_RelogioDePonto.Controllers
{
    [Authorize]
    public class NotificationsController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly UserManager<IdentityUser> _userManager;

        public NotificationsController(ApplicationDbContext context, UserManager<IdentityUser> userManager)
        {
            _context = context;
            _userManager = userManager;
        }

        public class PushSubscriptionDTO
        {
            public string Endpoint { get; set; } = null!;
            public PushKeys Keys { get; set; } = null!;
        }

        public class PushKeys
        {
            public string P256dh { get; set; } = null!;
            public string Auth { get; set; } = null!;
        }

        [HttpPost]
        [Route("GuardarSubscricaoPush")]
        public async Task<IActionResult> GuardarSubscricaoPush([FromBody] PushSubscriptionDTO model)
        {
            if (model == null || string.IsNullOrEmpty(model.Endpoint))
            {
                return BadRequest(new { ok = false, erro = "Dados de subscrição inválidos." });
            }

            var userId = _userManager.GetUserId(User);
            if (string.IsNullOrEmpty(userId))
            {
                return Unauthorized(new { ok = false, erro = "Utilizador não identificado." });
            }

            var subscricaoExistente = await _context.PushSubscriptions
                .IgnoreQueryFilters()
                .FirstOrDefaultAsync(s => s.Endpoint == model.Endpoint);

            if (subscricaoExistente != null)
            {
                subscricaoExistente.UserId = userId;
                subscricaoExistente.IsActive = true;
                subscricaoExistente.P256DH = model.Keys.P256dh;
                subscricaoExistente.Auth = model.Keys.Auth;
                subscricaoExistente.UpdatedAt = DateTimeOffset.UtcNow;

                _context.PushSubscriptions.Update(subscricaoExistente);
            }
            else
            {
                var novaSub = new PushSubscription
                {
                    UserId = userId,
                    Endpoint = model.Endpoint,
                    P256DH = model.Keys.P256dh,
                    Auth = model.Keys.Auth,
                    IsActive = true,
                    CreatedAt = DateTimeOffset.UtcNow,
                    UpdatedAt = DateTimeOffset.UtcNow
                };
                await _context.PushSubscriptions.AddAsync(novaSub);
            }

            await _context.SaveChangesAsync();
            return Ok(new { ok = true });
        }
    }
}
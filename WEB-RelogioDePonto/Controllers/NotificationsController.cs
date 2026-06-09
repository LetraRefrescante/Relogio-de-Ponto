using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using System;
using System.Linq;
using System.Threading.Tasks;
using WebPush;
using WEB_RelogioDePonto.Data;
using WEB_RelogioDePonto.Models;

namespace WEB_RelogioDePonto.Controllers
{
    [Authorize] // Só utilizadores logados podem registar dispositivos
    public class NotificationsController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly UserManager<IdentityUser> _userManager;
        private readonly IConfiguration _configuration;

        public NotificationsController(ApplicationDbContext context, UserManager<IdentityUser> userManager, IConfiguration configuration)
        {
            _context = context;
            _userManager = userManager;
            _configuration = configuration;
        }

        // 1. ENDPOINT QUE O JAVASCRIPT CHAMA PARA GUARDAR O TOKEN
        [HttpPost]
        public async Task<IActionResult> SaveSubscription([FromBody] WebPushSubscriptionViewModel model)
        {
            if (model == null || string.IsNullOrEmpty(model.Endpoint))
            {
                return BadRequest("Dados inválidos.");
            }

            var userId = _userManager.GetUserId(User);
            if (string.IsNullOrEmpty(userId)) return Unauthorized();

            // Evita duplicar o mesmo browser para o mesmo utilizador
            var existing = await _context.WebPushSubscriptions
                .FirstOrDefaultAsync(s => s.UserId == userId && s.Endpoint == model.Endpoint);

            if (existing == null)
            {
                var subscription = new WebPushSubscription
                {
                    UserId = userId,
                    Endpoint = model.Endpoint,
                    P256dh = model.P256dh,
                    Auth = model.Auth,
                    CreatedAt = DateTime.UtcNow
                };

                _context.WebPushSubscriptions.Add(subscription);
                await _context.SaveChangesAsync();
            }

            return Ok(new { success = true });
        }

        // 2. ENDPOINT DE TESTE: Abre no browser para forçar uma notificação agora
        [HttpGet]
        public async Task<IActionResult> TestSend()
        {
            var userId = _userManager.GetUserId(User);
            var subscriptions = await _context.WebPushSubscriptions
                .Where(s => s.UserId == userId)
                .ToListAsync();

            if (!subscriptions.Any())
            {
                return BadRequest("Nenhum dispositivo registado. Garante que deste permissão de notificações no browser.");
            }

            var publicKey = _configuration["VapidKeys:PublicKey"];
            var privateKey = _configuration["VapidKeys:PrivateKey"];
            var vapidDetails = new VapidDetails("mailto:geral@empresa.com", publicKey, privateKey);

            var webPushClient = new WebPushClient();
            int enviados = 0;

            foreach (var sub in subscriptions)
            {
                try
                {
                    var pushSubscription = new PushSubscription(sub.Endpoint, sub.P256dh, sub.Auth);
                    var payload = "{\"title\":\"Teste de Ponto\",\"body\":\"Olá! O teu sistema de PWA Push está a funcionar a 100%!\"}";

                    await webPushClient.SendNotificationAsync(pushSubscription, payload, vapidDetails);
                    enviados++;
                }
                catch (WebPushException ex) when (ex.StatusCode == System.Net.HttpStatusCode.Gone || ex.StatusCode == System.Net.HttpStatusCode.NotFound)
                {
                    _context.WebPushSubscriptions.Remove(sub); // Limpa tokens antigos/expirados
                }
                catch (Exception)
                {
                    // Ignora falhas temporárias de rede
                }
            }

            await _context.SaveChangesAsync();
            return Ok($"Sucesso! Notificação enviada para {enviados} dispositivo(s).");
        }
    }

    public class WebPushSubscriptionViewModel
    {
        public string Endpoint { get; set; } = string.Empty;
        public string P256dh { get; set; } = string.Empty;
        public string Auth { get; set; } = string.Empty;
    }
}
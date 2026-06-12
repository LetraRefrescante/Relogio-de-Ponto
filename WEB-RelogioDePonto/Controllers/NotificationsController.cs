using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Newtonsoft.Json;
using System;
using System.IO;
using System.Security.Claims;
using System.Threading.Tasks;
using WEB_RelogioDePonto.Data;
using WEB_RelogioDePonto.Models;
using WEB_RelogioDePonto.Services;

namespace WEB_RelogioDePonto.Controllers
{
    [AllowAnonymous]
    public class NotificationsController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly IHttpContextAccessor _httpContextAccessor;
        private readonly PushService _pushService; // Injeção do serviço moderno

        // O .NET Core injeta automaticamente as dependências configuradas no teu Program.cs
        public NotificationsController(
            ApplicationDbContext context,
            IHttpContextAccessor httpContextAccessor,
            PushService pushService)
        {
            _context = context;
            _httpContextAccessor = httpContextAccessor;
            _pushService = pushService;
        }

        [HttpGet("/EnviarPushTeste")]
        public IActionResult EnviarPushTeste()
        {
            return View();
        }

        [HttpPost("/EnviarPushTeste")]
        public async Task<IActionResult> EnviarPushTeste(string txtSubscription)
        {
            try
            {
                if (string.IsNullOrEmpty(txtSubscription))
                {
                    ViewBag.Resultado = "Erro: O JSON da subscrição está vazio!";
                    return View();
                }

                ViewBag.Subscription = txtSubscription;

                // 1. Descodifica o JSON temporário inserido na View de testes
                dynamic? sub = JsonConvert.DeserializeObject(txtSubscription);
                string endpoint = sub!.endpoint;
                string p256dh = sub!.keys.p256dh;
                string auth = sub!.keys.auth;

                // 2. Cria uma subscrição temporária em memória com o modelo do pacote WebPush
                var subscription = new WebPush.PushSubscription(endpoint, p256dh, auth);

                // 3. Reutiliza as chaves centralizadas que configurámos dentro do teu PushService
                var vapidDetails = _pushService.ObterVapidDetails();

                var payload = JsonConvert.SerializeObject(new
                {
                    title = "Relógio de Ponto",
                    body = "Teste real: Ainda não picou o ponto.",
                });

                // 4. Dispara o push usando o método assíncrono nativo do pacote original
                var webPushClient = new WebPush.WebPushClient();
                await webPushClient.SendNotificationAsync(subscription, payload, vapidDetails);

                ViewBag.Resultado = "Notificação de teste enviada com sucesso!";
            }
            catch (Exception ex)
            {
                ViewBag.Resultado = "Erro ao enviar teste: " + ex.Message;
            }

            return View();
        }

        [HttpPost("/GuardarSubscricaoPush")]
        public async Task<IActionResult> GuardarSubscricao()
        {
            try
            {
                string json;
                using (var reader = new StreamReader(Request.Body))
                {
                    json = await reader.ReadToEndAsync();
                }

                if (string.IsNullOrEmpty(json))
                {
                    return BadRequest(new { ok = false, erro = "Payload vazio." });
                }

                dynamic? sub = JsonConvert.DeserializeObject(json);
                string endpoint = sub!.endpoint;
                string p256dh = sub!.keys.p256dh;
                string auth = sub!.keys.auth;

                var user = _httpContextAccessor.HttpContext?.User;
                if (user?.Identity?.IsAuthenticated != true)
                {
                    return Unauthorized(new { ok = false, erro = "Utilizador não autenticado." });
                }

                var currentUserId = user.FindFirst(ClaimTypes.NameIdentifier)?.Value;
                if (string.IsNullOrEmpty(currentUserId))
                {
                    return Unauthorized(new { ok = false, erro = "ID do Utilizador não encontrado." });
                }

                var employee = await _context.Employees
                    .IgnoreQueryFilters()
                    .FirstOrDefaultAsync(e => e.UserId == currentUserId);

                if (employee == null)
                {
                    return BadRequest(new { ok = false, erro = "Funcionário não associado a uma Organização." });
                }

                string userAgent = Request.Headers["User-Agent"].ToString() ?? "";

                var existingSub = await _context.PushSubscriptions
                    .IgnoreQueryFilters()
                    .FirstOrDefaultAsync(s => s.Endpoint == endpoint);

                if (existingSub != null)
                {
                    existingSub.UserId = currentUserId;
                    existingSub.OrganizationId = employee.OrganizationId;
                    existingSub.P256DH = p256dh;
                    existingSub.Auth = auth;
                    existingSub.UserAgent = userAgent;
                    existingSub.IsActive = true;
                    existingSub.UpdatedAt = DateTimeOffset.UtcNow;
                }
                else
                {
                    var newSub = new WEB_RelogioDePonto.Models.PushSubscription
                    {
                        UserId = currentUserId,
                        OrganizationId = employee.OrganizationId,
                        Endpoint = endpoint,
                        P256DH = p256dh,
                        Auth = auth,
                        UserAgent = userAgent,
                        IsActive = true,
                        CreatedAt = DateTimeOffset.UtcNow
                    };
                    _context.PushSubscriptions.Add(newSub);
                }

                await _context.SaveChangesAsync();

                return Json(new { ok = true });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { ok = false, erro = ex.Message });
            }
        }
    }
}
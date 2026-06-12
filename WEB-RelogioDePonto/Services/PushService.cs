using Microsoft.EntityFrameworkCore;
using Newtonsoft.Json;
using System;
using System.Linq;
using System.Threading.Tasks;
using WebPush;
using WEB_RelogioDePonto.Data;

namespace WEB_RelogioDePonto.Services
{
    public class PushService
    {
        private readonly ApplicationDbContext _context;

        private const string VapidPublicKey = "BB11vA_p-wzDwqng7tFgzNbBNpoLDH5Uz1W31hVb3AT_pURnpQ72VvB3rM2cKfu5JdQBm3zizAZgoVoViOOB-vU";
        private const string VapidPrivateKey = "o6IqsuQq3aMu8f_I0pUwQ1Rrs0nszJ5f9AQysBC6N94";
        private const string VapidSubject = "mailto: <themasterishee@gmail.com>";

        public PushService(ApplicationDbContext context)
        {
            _context = context;
        }

        public WebPush.VapidDetails ObterVapidDetails()
        {
            return new WebPush.VapidDetails(VapidSubject, VapidPublicKey, VapidPrivateKey);
        }

        public async Task NotificarFuncionarioAsync(int funcionarioId)
        {
            var funcionario = await _context.Employees
                .IgnoreQueryFilters()
                .FirstOrDefaultAsync(e => e.Id == funcionarioId);

            if (funcionario == null || string.IsNullOrEmpty(funcionario.UserId))
            {
                Console.WriteLine($"[PushService] Aviso: Funcionário com ID {funcionarioId} não foi encontrado ou não tem UserId mapeado.");
                return;
            }

            await EnviarPushParaUtilizadorAsync(
                funcionario.UserId,
                "Relógio de Ponto",
                "Ainda não picou o ponto. Por favor, pique o ponto."
            );
        }

        public async Task EnviarPushParaUtilizadorAsync(string userId, string titulo, string mensagem)
        {
            var subscricoes = await _context.PushSubscriptions
                .IgnoreQueryFilters()
                .Where(s => s.UserId == userId && s.IsActive)
                .ToListAsync();

            if (!subscricoes.Any()) return;

            var vapidDetails = new VapidDetails(VapidSubject, VapidPublicKey, VapidPrivateKey);
            var webPushClient = new WebPushClient();

            var payload = JsonConvert.SerializeObject(new
            {
                title = titulo,
                body = mensagem
            });

            foreach (var sub in subscricoes)
            {
                try
                {
                    var pushSubscription = new WebPush.PushSubscription(sub.Endpoint, sub.P256DH, sub.Auth);

                    await webPushClient.SendNotificationAsync(pushSubscription, payload, vapidDetails);
                }
                catch (WebPushException ex) when (ex.StatusCode == System.Net.HttpStatusCode.Gone || ex.StatusCode == System.Net.HttpStatusCode.NotFound)
                {
                    sub.IsActive = false;
                    sub.UpdatedAt = DateTimeOffset.UtcNow;
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"[PushService] Erro ao enviar para a subscrição {sub.Id}: {ex.Message}");
                }
            }
            await _context.SaveChangesAsync();
        }
    }
}
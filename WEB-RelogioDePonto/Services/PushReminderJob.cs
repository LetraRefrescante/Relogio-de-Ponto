using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using WEB_RelogioDePonto.Data;
using WEB_RelogioDePonto.Models;

namespace WEB_RelogioDePonto.Services
{
    public class PushReminderJob : BackgroundService
    {
        private readonly IServiceScopeFactory _scopeFactory;
        private readonly ILogger<PushReminderJob> _logger;
        private readonly TimeSpan _intervalo = TimeSpan.FromMinutes(10);

        public PushReminderJob(IServiceScopeFactory scopeFactory, ILogger<PushReminderJob> logger)
        {
            _scopeFactory = scopeFactory;
            _logger = logger;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            _logger.LogInformation("[PushReminderJob] Serviço iniciado com ciclo de 10 minutos.");

            while (!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    await ProcessarLembretes();
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "[PushReminderJob] Erro crítico no ciclo.");
                }

                await Task.Delay(_intervalo, stoppingToken);
            }
        }

        private async Task ProcessarLembretes()
        {
            using var scope = _scopeFactory.CreateScope();
            var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var pushService = scope.ServiceProvider.GetRequiredService<PushService>();

            TimeZoneInfo ptZone;
            try { ptZone = TimeZoneInfo.FindSystemTimeZoneById("Europe/Lisbon"); }
            catch { ptZone = TimeZoneInfo.FindSystemTimeZoneById("GMT Standard Time"); }

            var agoraUtc = DateTimeOffset.UtcNow;
            var agoraLocal = TimeZoneInfo.ConvertTime(agoraUtc, ptZone);
            var hojeLocal = agoraLocal.Date;

            // Filtros de Segurança
            var rolesAExcluir = await context.Roles.Where(r => r.Name == "Admin" || r.Name == "Manager").Select(r => r.Id).ToListAsync();
            var userIdsExcluidos = await context.UserRoles.Where(ur => rolesAExcluir.Contains(ur.RoleId)).Select(ur => ur.UserId).Distinct().ToListAsync();

            // Filtros de Atividade (apenas quem esteve ativo nas últimas 24h)
            var limiteLoginRecente = DateTimeOffset.UtcNow.AddDays(-1);
            var userIdsComSubscricao = await context.PushSubscriptions.IgnoreQueryFilters().Where(s => s.IsActive && s.UpdatedAt >= limiteLoginRecente).Select(s => s.UserId).Distinct().ToListAsync();

            if (!userIdsComSubscricao.Any()) return;

            var colaboradores = await context.Employees.IgnoreQueryFilters()
                .Where(e => e.IsActive && e.UserId != null && userIdsComSubscricao.Contains(e.UserId) && !userIdsExcluidos.Contains(e.UserId))
                .ToListAsync();

            if (!colaboradores.Any()) return;

            var empIds = colaboradores.Select(e => e.Id).ToList();

            // Dados de suporte
            var calendariosHoje = await context.EmployeeCalendars.IgnoreQueryFilters().Include(c => c.BaseShift).Where(c => empIds.Contains(c.EmployeeId) && c.Date.Date == hojeLocal).ToListAsync();

            var historicoTurnos = await context.EmployeeCalendars.IgnoreQueryFilters().Include(c => c.BaseShift)
                .Where(c => empIds.Contains(c.EmployeeId) && c.Date.Date < hojeLocal && c.BaseShiftId != null && !c.BaseShift!.IsDayOff)
                .OrderByDescending(c => c.Date).ToListAsync();

            var mapaTurnosPadrao = historicoTurnos.GroupBy(h => h.EmployeeId).ToDictionary(g => g.Key, g => g.First().BaseShift!);

            var startOfDayUtc = new DateTimeOffset(hojeLocal, ptZone.GetUtcOffset(hojeLocal)).ToUniversalTime();
            var picagensHoje = await context.TimeClockEntries.IgnoreQueryFilters().Where(t => empIds.Contains(t.EmployeeId) && t.EntryDateTime >= startOfDayUtc).ToListAsync();
            var notificacoesHoje = await context.NotificacoesPonto.IgnoreQueryFilters().Where(n => empIds.Contains(n.EmployeeId) && n.Data.Date == hojeLocal).ToListAsync();

            foreach (var emp in colaboradores)
            {
                mapaTurnosPadrao.TryGetValue(emp.Id, out var turnoHistorico);
                await AvaliarColaborador(context, pushService, emp, agoraLocal, hojeLocal, calendariosHoje, turnoHistorico, picagensHoje, notificacoesHoje);
            }
        }

        private async Task AvaliarColaborador(ApplicationDbContext context, PushService pushService, Employee emp,
            DateTimeOffset agoraLocal, DateTime hojeLocal, List<EmployeeCalendar> calendariosHoje, BaseShift? turnoHistorico,
            List<TimeClockEntry> todasPicagens, List<NotificacaoPonto> todasNotificacoes)
        {
            var calendarioHoje = calendariosHoje.FirstOrDefault(c => c.EmployeeId == emp.Id);
            var horaAgora = agoraLocal.TimeOfDay;

            _logger.LogInformation("[PushDebug] Avaliando: {Nome}. Hora atual: {Hora}", emp.FullName, horaAgora);

            if (calendarioHoje?.Period != PeriodType.Normal) { _logger.LogInformation("[PushDebug] {Nome} ignorado: Não é dia de trabalho normal.", emp.FullName); return; }

            TimeSpan startTime, endTime;

            if (calendarioHoje?.BaseShift == null)
            {
                if (hojeLocal.DayOfWeek == DayOfWeek.Saturday || hojeLocal.DayOfWeek == DayOfWeek.Sunday) return;
                startTime = turnoHistorico?.StartTime ?? new TimeSpan(9, 0, 0);
                endTime = turnoHistorico?.EndTime ?? new TimeSpan(18, 0, 0);
            }
            else
            {
                if (calendarioHoje.BaseShift.IsDayOff) return;
                startTime = calendarioHoje.BaseShift.StartTime;
                endTime = calendarioHoje.BaseShift.EndTime;
            }

            if (horaAgora < startTime || horaAgora >= endTime)
            {
                _logger.LogInformation("[PushDebug] {Nome} ignorado: Fora de horário ({Start}-{End}).", emp.FullName, startTime, endTime);
                return;
            }

            var picagensEmp = todasPicagens.Where(p => p.EmployeeId == emp.Id).OrderBy(p => p.EntryDateTime).ToList();
            string? tipoLembrete = null;
            string? message = null;

            if (!picagensEmp.Any(p => p.EntryType == EntryType.ClockIn))
            {
                tipoLembrete = "SemClockIn";
                message = "Ainda não registou a sua entrada hoje. Por favor, registe agora.";
            }
            else
            {
                var ultimoStart = picagensEmp.Where(p => p.EntryType == EntryType.StartBreak).OrderByDescending(p => p.EntryDateTime).FirstOrDefault();
                var ultimoEnd = picagensEmp.Where(p => p.EntryType == EntryType.EndBreak).OrderByDescending(p => p.EntryDateTime).FirstOrDefault();
                if (ultimoStart != null && (ultimoEnd == null || ultimoEnd.EntryDateTime < ultimoStart.EntryDateTime))
                {
                    tipoLembrete = "PausaAberta";
                    message = "Tem uma pausa em aberto. Por favor, registar o regresso.";
                }
            }

            if (tipoLembrete == null) return;

            if (todasNotificacoes.Any(n => n.EmployeeId == emp.Id && n.Tipo == tipoLembrete && n.EnviadaEm >= DateTimeOffset.UtcNow.AddMinutes(-9))) return;

            await pushService.EnviarPushParaUtilizadorAsync(emp.UserId!, "Relógio de Ponto", message!);

            context.NotificacoesPonto.Add(new NotificacaoPonto { EmployeeId = emp.Id, Data = hojeLocal, Tipo = tipoLembrete, EnviadaEm = DateTimeOffset.UtcNow });
            await context.SaveChangesAsync();
            _logger.LogInformation("[PushDebug] Notificação enviada para {Nome}: {Tipo}", emp.FullName, tipoLembrete);
        }
    }
}
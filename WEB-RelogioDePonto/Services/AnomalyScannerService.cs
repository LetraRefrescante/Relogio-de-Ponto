using WEB_RelogioDePonto.Data;
using WEB_RelogioDePonto.Models;
using Microsoft.EntityFrameworkCore;

namespace WEB_RelogioDePonto.Services
{
    public class AnomalyScannerService
    {
        private readonly ApplicationDbContext _context;

        // Lista estática das anomalias geradas automaticamente pelo sistema
        private static readonly AnomalyType[] SystemAnomalies = {
            AnomalyType.FaltaDePicagemSaida,
            AnomalyType.PausaExcessiva,
            AnomalyType.EntradaTardia,
            AnomalyType.SaidaAntecipada,
            AnomalyType.Ficticia
        };

        public AnomalyScannerService(ApplicationDbContext context)
        {
            _context = context;
        }

        // Scan de um dia específico — chamado pelo controller com filtro de colaborador
        public async Task ScanEmployeeDay(int employeeId, DateTime date)
        {
            var dateUnspecified = DateTime.SpecifyKind(date.Date, DateTimeKind.Unspecified);
            var startUtc = new DateTimeOffset(dateUnspecified, TimeSpan.Zero);
            var endUtc = startUtc.AddDays(1);

            var entries = await _context.TimeClockEntries
                .IgnoreQueryFilters()
                .Where(e => e.EmployeeId == employeeId
                         && e.EntryDateTime >= startUtc
                         && e.EntryDateTime < endUtc)
                .OrderBy(e => e.EntryDateTime)
                .ToListAsync();

            var orgId = await GetOrganizationId(employeeId);

            await AnalyseDay(employeeId, orgId, date.Date, entries);
        }

        // Scan de todos os dias com picagens de um colaborador — chamado no Index sem filtro
        public async Task ScanAllDaysForEmployee(int employeeId)
        {
            var orgId = await GetOrganizationId(employeeId);

            // Obter todos os dias distintos com picagens
            var daysWithEntries = await _context.TimeClockEntries
                .IgnoreQueryFilters()
                .Where(e => e.EmployeeId == employeeId)
                .Select(e => e.EntryDateTime.Date)
                .Distinct()
                .ToListAsync();

            foreach (var day in daysWithEntries)
            {
                var dateUnspecified = DateTime.SpecifyKind(day, DateTimeKind.Unspecified);
                var startUtc = new DateTimeOffset(dateUnspecified, TimeSpan.Zero);
                var endUtc = startUtc.AddDays(1);

                var entries = await _context.TimeClockEntries
                    .IgnoreQueryFilters()
                    .Where(e => e.EmployeeId == employeeId
                             && e.EntryDateTime >= startUtc
                             && e.EntryDateTime < endUtc)
                    .OrderBy(e => e.EntryDateTime)
                    .ToListAsync();

                await AnalyseDay(employeeId, orgId, day, entries);
            }
        }

        // Scan de um intervalo de datas (Ex: Sincronização Histórica)
        public async Task ScanDateRangeForEmployee(int employeeId, DateTime startDate, DateTime endDate)
        {
            var orgId = await GetOrganizationId(employeeId);

            for (var day = startDate.Date; day <= endDate.Date; day = day.AddDays(1))
            {
                var dateUnspecified = DateTime.SpecifyKind(day, DateTimeKind.Unspecified);
                var startUtc = new DateTimeOffset(dateUnspecified, TimeSpan.Zero);
                var endUtc = startUtc.AddDays(1);

                var entries = await _context.TimeClockEntries
                    .IgnoreQueryFilters()
                    .Where(e => e.EmployeeId == employeeId
                             && e.EntryDateTime >= startUtc
                             && e.EntryDateTime < endUtc)
                    .OrderBy(e => e.EntryDateTime)
                    .ToListAsync();

                await AnalyseDay(employeeId, orgId, day, entries);
            }
        }

        // --- LÓGICA DE ANÁLISE ---
        private async Task AnalyseDay(int employeeId, int orgId, DateTime date, List<TimeClockEntry> entries)
        {
            // 1. Verifica se já existe uma justificação manual (ex: Férias, Baixa) neste dia
            // Se o Type não estiver na lista de SystemAnomalies, assumimos que é justificação.
            bool hasManualJustification = await _context.Anomalies
                .IgnoreQueryFilters()
                .AnyAsync(a => a.EmployeeId == employeeId
                            && a.StartDate.Date <= date.Date
                            && a.EndDate.Date >= date.Date
                            && !SystemAnomalies.Contains(a.Type));

            // 2. Abortar criação de anomalias de sistema se não houver picagens OU se o dia já estiver justificado
            if (!entries.Any() || hasManualJustification)
            {
                await ClearPendingSystemAnomalies(employeeId, date);
                return;
            }

            // --- Turno do dia ---
            BaseShift? shift = null;
            var baseShiftId = entries.FirstOrDefault(e => e.BaseShiftId.HasValue)?.BaseShiftId;
            if (baseShiftId.HasValue)
            {
                shift = await _context.BaseShifts
                    .IgnoreQueryFilters()
                    .AsNoTracking()
                    .FirstOrDefaultAsync(s => s.Id == baseShiftId.Value);
            }

            // --- FaltaDePicagemSaida: verificar par a par, não só contagens ---
            bool faltaPicagemSaida = HasUnpairedClockIn(entries);

            if (faltaPicagemSaida)
                await CreateOrUpdateAnomaly(employeeId, orgId, date, AnomalyType.FaltaDePicagemSaida, 1, "Entrada sem picagem de saída correspondente.");
            else
                await ResolveAnomaly(employeeId, date, AnomalyType.FaltaDePicagemSaida);

            // --- PausaExcessiva: pausa não fechada, superior a 60 min ou ausência de pausa obrigatória ---
            bool pausaAberta = HasUnclosedBreak(entries);
            decimal duracaoPausaMax = GetLongestBreakMinutes(entries);
            bool fezAlgumaPausa = entries.Any(e => e.EntryType == EntryType.StartBreak);

            if (pausaAberta)
            {
                await CreateOrUpdateAnomaly(employeeId, orgId, date, AnomalyType.PausaExcessiva, 0, "Pausa iniciada mas não finalizada.");
            }
            else if (duracaoPausaMax > 60)
            {
                await CreateOrUpdateAnomaly(employeeId, orgId, date, AnomalyType.PausaExcessiva, duracaoPausaMax, $"Pausa excessiva: {duracaoPausaMax:F0} min.");
            }
            // NOVO: Deteta se o turno exige pausa (> 6 horas esperadas) e o colaborador trabalhou direto sem picar descanso
            else if (shift != null && !shift.IsDayOff && (shift.EndTime - shift.StartTime).TotalHours > 6 && !fezAlgumaPausa)
            {
                await CreateOrUpdateAnomaly(employeeId, orgId, date, AnomalyType.PausaExcessiva, 0, "O colaborador não registou nenhuma pausa num turno superior a 6 horas.");
            }
            else
            {
                await ResolveAnomaly(employeeId, date, AnomalyType.PausaExcessiva);
            }

            // --- EntradaTardia e SaidaAntecipada (só com turno definido e não folga) ---
            if (shift != null && !shift.IsDayOff)
            {
                var firstClockIn = entries.FirstOrDefault(e => e.EntryType == EntryType.ClockIn);
                if (firstClockIn != null)
                {
                    var entradaReal = firstClockIn.EntryDateTime.TimeOfDay;
                    var entradaEsperada = shift.StartTime + shift.GracePeriod;

                    if (entradaReal > entradaEsperada)
                    {
                        var atraso = (decimal)(entradaReal - shift.StartTime).TotalMinutes;
                        await CreateOrUpdateAnomaly(employeeId, orgId, date, AnomalyType.EntradaTardia, atraso, $"Entrada com {atraso:F0} min de atraso (esperado: {shift.StartTime:hh\\:mm}).");
                    }
                    else
                    {
                        await ResolveAnomaly(employeeId, date, AnomalyType.EntradaTardia);
                    }
                }

                var lastClockOut = entries.LastOrDefault(e => e.EntryType == EntryType.ClockOut);
                if (lastClockOut != null)
                {
                    var saidaReal = lastClockOut.EntryDateTime.TimeOfDay;
                    var saidaEsperada = shift.EndTime - shift.GracePeriod;

                    if (saidaReal < saidaEsperada)
                    {
                        var antecipacao = (decimal)(shift.EndTime - saidaReal).TotalMinutes;
                        await CreateOrUpdateAnomaly(employeeId, orgId, date, AnomalyType.SaidaAntecipada, antecipacao, $"Saída com {antecipacao:F0} min de antecipação (esperado: {shift.EndTime:hh\\:mm}).");
                    }
                    else
                    {
                        await ResolveAnomaly(employeeId, date, AnomalyType.SaidaAntecipada);
                    }
                }
            }
        }

        // --- LÓGICA DE PARIDADE ---

        private static bool HasUnpairedClockIn(List<TimeClockEntry> entries)
        {
            int openIns = 0;
            foreach (var e in entries)
            {
                if (e.EntryType == EntryType.ClockIn) openIns++;
                if (e.EntryType == EntryType.ClockOut) openIns = Math.Max(0, openIns - 1);
            }
            return openIns > 0;
        }

        private static bool HasUnclosedBreak(List<TimeClockEntry> entries)
        {
            int openBreaks = 0;
            foreach (var e in entries)
            {
                if (e.EntryType == EntryType.StartBreak) openBreaks++;
                if (e.EntryType == EntryType.EndBreak) openBreaks = Math.Max(0, openBreaks - 1);
            }
            return openBreaks > 0;
        }

        private static decimal GetLongestBreakMinutes(List<TimeClockEntry> entries)
        {
            decimal max = 0;
            for (int i = 0; i < entries.Count - 1; i++)
            {
                if (entries[i].EntryType == EntryType.StartBreak && entries[i + 1].EntryType == EntryType.EndBreak)
                {
                    var dur = (decimal)(entries[i + 1].EntryDateTime - entries[i].EntryDateTime).TotalMinutes;
                    if (dur > max) max = dur;
                }
            }
            return max;
        }

        // --- PERSISTÊNCIA & HELPERS ---

        private async Task<int> GetOrganizationId(int employeeId)
        {
            return await _context.Employees
                .IgnoreQueryFilters()
                .Where(e => e.Id == employeeId)
                .Select(e => e.OrganizationId)
                .FirstOrDefaultAsync();
        }

        private async Task CreateOrUpdateAnomaly(int employeeId, int orgId, DateTime date, AnomalyType type, decimal quantity, string description)
        {
            var existing = await _context.Anomalies
                .IgnoreQueryFilters()
                .FirstOrDefaultAsync(a => a.EmployeeId == employeeId
                                       && a.StartDate.Date == date.Date
                                       && a.Type == type);

            if (existing == null)
            {
                _context.Anomalies.Add(new Anomalies
                {
                    OrganizationId = orgId,
                    EmployeeId = employeeId,
                    StartDate = date.Date,
                    EndDate = date.Date,
                    Quantity = quantity,
                    Type = type,
                    Description = description,
                    Status = ApprovalStatus.Pending
                });
            }
            else if (existing.Status == ApprovalStatus.Pending)
            {
                existing.Quantity = quantity;
                existing.Description = description;
            }

            await _context.SaveChangesAsync();
        }

        private async Task ResolveAnomaly(int employeeId, DateTime date, AnomalyType type)
        {
            var existing = await _context.Anomalies
                .IgnoreQueryFilters()
                .FirstOrDefaultAsync(a => a.EmployeeId == employeeId
                                       && a.StartDate.Date == date.Date
                                       && a.Type == type
                                       && a.Status == ApprovalStatus.Pending);

            if (existing != null)
            {
                _context.Anomalies.Remove(existing);
                await _context.SaveChangesAsync();
            }
        }

        // Remove todas as anomalias de sistema pendentes de uma vez (muito mais eficiente do que chamar ResolveAnomaly 4x)
        private async Task ClearPendingSystemAnomalies(int employeeId, DateTime date)
        {
            var pendingSystem = await _context.Anomalies
                .IgnoreQueryFilters()
                .Where(a => a.EmployeeId == employeeId
                         && a.StartDate.Date == date.Date
                         && a.Status == ApprovalStatus.Pending
                         && SystemAnomalies.Contains(a.Type))
                .ToListAsync();

            if (pendingSystem.Any())
            {
                _context.Anomalies.RemoveRange(pendingSystem);
                await _context.SaveChangesAsync();
            }
        }
    }
}
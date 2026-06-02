using WEB_RelogioDePonto.Data;
using WEB_RelogioDePonto.Models;
using Microsoft.EntityFrameworkCore;

namespace WEB_RelogioDePonto.Services
{
    public class AnomalyScannerService
    {
        private readonly ApplicationDbContext _context;

        public AnomalyScannerService(ApplicationDbContext context)
        {
            _context = context;
        }

        public async Task ScanEmployeeDay(int employeeId, DateTime date)
        {
            var entries = await _context.TimeClockEntries
                .Where(e => e.EmployeeId == employeeId && e.EntryDateTime.Date == date.Date)
                .OrderBy(e => e.EntryDateTime)
                .ToListAsync();

            if (!entries.Any()) return;

            var orgId = entries.First().OrganizationId;

            // 1. Regra: Falta de Picagem de Saída (Entradas ímpares)
            var clockIns = entries.Count(e => e.EntryType == EntryType.ClockIn);
            var clockOuts = entries.Count(e => e.EntryType == EntryType.ClockOut);
            if (clockIns > clockOuts)
            {
                await CreateOrUpdateAnomaly(employeeId, orgId, date, AnomalyType.FaltaDePicagemSaida, 1, "Número de entradas superior a saídas.");
            }

            // 2. Regra: Pausa não finalizada
            var startBreaks = entries.Count(e => e.EntryType == EntryType.StartBreak);
            var endBreaks = entries.Count(e => e.EntryType == EntryType.EndBreak);
            if (startBreaks > endBreaks)
            {
                await CreateOrUpdateAnomaly(employeeId, orgId, date, AnomalyType.PausaExcessiva, 0, "Pausa iniciada mas não finalizada.");
            }

            // 3. Regra: Pausa Excessiva (> 60 min)
            var limitePausa = TimeSpan.FromMinutes(60);
            for (int i = 0; i < entries.Count - 1; i++)
            {
                if (entries[i].EntryType == EntryType.StartBreak && entries[i + 1].EntryType == EntryType.EndBreak)
                {
                    var duracao = entries[i + 1].EntryDateTime - entries[i].EntryDateTime;
                    if (duracao > limitePausa)
                    {
                        await CreateOrUpdateAnomaly(employeeId, orgId, date, AnomalyType.PausaExcessiva, (decimal)duracao.TotalMinutes, $"Pausa excessiva: {duracao.TotalMinutes:F0} min.");
                    }
                }
            }
        }

        private async Task CreateOrUpdateAnomaly(int employeeId, int orgId, DateTime date, AnomalyType type, decimal quantity, string description)
        {
            // Verifica se já existe para evitar duplicados
            var existing = await _context.Anomalies
                .FirstOrDefaultAsync(a => a.EmployeeId == employeeId && a.StartDate.Date == date.Date && a.Type == type);

            if (existing == null)
            {
                var anomaly = new Anomalies
                {
                    OrganizationId = orgId,
                    EmployeeId = employeeId,
                    StartDate = date,
                    EndDate = date,
                    Quantity = quantity,
                    Type = type,
                    Description = description,
                    Status = ApprovalStatus.Pending
                };
                _context.Anomalies.Add(anomaly);
                await _context.SaveChangesAsync();
            }
        }
    }
}
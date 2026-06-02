using System;
using System.Collections.Generic;
using System.Linq;
using PublicHoliday;
using WEB_RelogioDePonto.Models;

namespace WEB_RelogioDePonto.Services
{
    public class TimeBankCalculator
    {
        // --- CONFIGURAÇÕES FIXAS ---
        private readonly TimeSpan _contractedHours = TimeSpan.FromHours(8);
        private readonly TimeSpan _lunchBreak = TimeSpan.FromHours(1);

        /// <summary>
        /// Calcula o saldo de horas e o total trabalhado considerando calendários e anomalias.
        /// </summary>
        public (TimeSpan saldo, TimeSpan totalTrabalhado) CalcularEmMemoria(
            List<TimeClockEntry> picagens,
            List<Anomalies> anomalias,
            List<EmployeeCalendar> calendarios,
            DateTime start,
            DateTime end)
        {
            TimeSpan saldoTotal = TimeSpan.Zero;
            TimeSpan totalTrabalhado = TimeSpan.Zero;
            var portugalCalendar = new PortugalPublicHoliday();

            for (DateTime date = start.Date; date <= end.Date; date = date.AddDays(1))
            {
                // 1. Obter contexto do dia
                var diaPicagens = picagens
                    .Where(p => p.EntryDateTime.ToLocalTime().Date == date.Date)
                    .OrderBy(p => p.EntryDateTime)
                    .ToList();

                var diaAnomalias = anomalias
                    .Where(a => date.Date >= a.StartDate.Date && date.Date <= a.EndDate.Date)
                    .ToList();

                // 2. Determinar expectativa de trabalho baseada no calendário
                var infoCalendario = calendarios.FirstOrDefault(c => c.Date.Date == date.Date);

                // Se não houver calendário, assume Normal, a menos que seja fim de semana/feriado
                PeriodType period = infoCalendario?.Period ??
                                   (IsDiaDeDescanso(date, portugalCalendar) ? PeriodType.Folga : PeriodType.Normal);

                TimeSpan horasEsperadas = GetExpectedHours(period);

                // 3. Processamento
                if (diaAnomalias.Any())
                {
                    // Se existem anomalias, processa cada uma delas
                    foreach (var anomalia in diaAnomalias)
                    {
                        saldoTotal += CalcularSaldoPorOcorrencia(anomalia);
                    }
                }
                else if (diaPicagens.Any())
                {
                    var tempoBruto = CalcularTempoEfetivo(diaPicagens);

                    // Lógica de almoço original mantida: aplica-se se for dia de trabalho completo (Normal)
                    // e o colaborador não registou as pausas manualmente (apenas Entrada e Saída)
                    TimeSpan tempoAjustado = (diaPicagens.Count <= 2 && tempoBruto.TotalHours > 5)
                        ? tempoBruto - _lunchBreak
                        : tempoBruto;

                    totalTrabalhado += tempoAjustado;
                    saldoTotal += (tempoAjustado - horasEsperadas);
                }
                else
                {
                    // Se não há picagens nem anomalias, subtrai as horas esperadas (se houver)
                    saldoTotal -= horasEsperadas;
                }
            }

            return (saldoTotal, totalTrabalhado);
        }

        // --- MÉTODOS AUXILIARES ---

        /// <summary>
        /// Define a carga horária esperada baseada no tipo de período.
        /// </summary>
        private TimeSpan GetExpectedHours(PeriodType period)
        {
            return period switch
            {
                PeriodType.Normal => TimeSpan.FromHours(8),
                PeriodType.MeioDiaFerias => TimeSpan.FromHours(4),
                // Folga, Ferias, Feriado e Pontes não geram expectativa de trabalho (0 horas)
                PeriodType.Folga => TimeSpan.Zero,
                PeriodType.Ferias => TimeSpan.Zero,
                PeriodType.Feriado => TimeSpan.Zero,
                PeriodType.Pontes => TimeSpan.Zero,
                _ => TimeSpan.FromHours(8)
            };
        }

        private TimeSpan CalcularSaldoPorOcorrencia(Anomalies anomalia)
        {
            TimeSpan valor = TimeSpan.FromHours((double)anomalia.Quantity);

            return anomalia.Type switch
            {
                AnomalyType.GozoDeFerias => TimeSpan.Zero,
                AnomalyType.FaltaJustificada => TimeSpan.Zero,
                AnomalyType.FaltaInjustificada => -_contractedHours,
                AnomalyType.FaltasDeGreve => -_contractedHours,
                AnomalyType.GozoHoraExtra => -valor,
                AnomalyType.HoraExtra100 => valor,
                AnomalyType.HoraExtra150 => valor,
                AnomalyType.HoraExtra200 => valor,
                _ => TimeSpan.Zero
            };
        }

        /// <summary>
        /// Calcula as horas efetivas de trabalho utilizando tracking de estados em vez de saltos fixos de índice.
        /// </summary>
        private TimeSpan CalcularTempoEfetivo(List<TimeClockEntry> entries)
        {
            if (entries == null || !entries.Any()) return TimeSpan.Zero;

            TimeSpan total = TimeSpan.Zero;
            var sorted = entries.OrderBy(e => e.EntryDateTime).ToList();

            DateTimeOffset? lastClockIn = null;

            foreach (var entry in sorted)
            {
                // Se for uma entrada em serviço ou fim de pausa, guarda o marco temporal de início
                if (entry.EntryType == EntryType.ClockIn || entry.EntryType == EntryType.EndBreak)
                {
                    lastClockIn = entry.EntryDateTime;
                }
                // Se for uma saída ou início de pausa, e houver um par de entrada aberto, acumula o tempo
                else if ((entry.EntryType == EntryType.ClockOut || entry.EntryType == EntryType.StartBreak) && lastClockIn != null)
                {
                    total += (entry.EntryDateTime.ToLocalTime() - lastClockIn.Value.ToLocalTime());
                    lastClockIn = null; // Fecha o bloco atual para o próximo ciclo
                }
            }

            return total;
        }

        private bool IsDiaDeDescanso(DateTime date, PortugalPublicHoliday calendar) =>
            date.DayOfWeek == DayOfWeek.Saturday ||
            date.DayOfWeek == DayOfWeek.Sunday ||
            calendar.IsPublicHoliday(date);
    }
}
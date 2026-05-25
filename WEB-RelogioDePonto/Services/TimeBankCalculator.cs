using System;
using System.Collections.Generic;
using System.Linq;
using PublicHoliday;
using WEB_RelogioDePonto.Models;

namespace WEB_RelogioDePonto.Services
{
    public class TimeBankCalculator
    {
        private readonly TimeSpan _contractedHours = TimeSpan.FromHours(8);
        private readonly TimeSpan _lunchBreak = TimeSpan.FromHours(1);

        public (TimeSpan saldo, TimeSpan totalTrabalhado) CalcularEmMemoria(
            List<TimeClockEntry> picagens,
            List<TimeOff> ausencias,
            DateTime start,
            DateTime end)
        {
            TimeSpan saldoTotal = TimeSpan.Zero;
            TimeSpan totalTrabalhado = TimeSpan.Zero;
            var portugalCalendar = new PortugalPublicHoliday();

            for (DateTime date = start.Date; date <= end.Date; date = date.AddDays(1))
            {
                var diaPicagens = picagens.Where(p => p.EntryDateTime.Date == date.Date).OrderBy(p => p.EntryDateTime).ToList();
                var diaAusencia = ausencias.FirstOrDefault(a => date >= a.StartDate.Date && date <= a.EndDate.Date);

                if (diaAusencia != null)
                {
                    saldoTotal += CalcularSaldoPorOcorrencia(diaAusencia);
                }
                else if (diaPicagens.Any())
                {
                    var tempo = CalcularTempoEfetivo(diaPicagens);
                    var tempoAjustado = tempo.TotalHours > 5 ? tempo - _lunchBreak : tempo;

                    totalTrabalhado += tempoAjustado;
                    saldoTotal += (tempoAjustado - _contractedHours);
                }
                else if (date.DayOfWeek != DayOfWeek.Saturday && date.DayOfWeek != DayOfWeek.Sunday && !portugalCalendar.IsPublicHoliday(date))
                {
                    saldoTotal -= _contractedHours; // Falta injustificada
                }
            }
            return (saldoTotal, totalTrabalhado);
        }

        private TimeSpan CalcularTempoEfetivo(List<TimeClockEntry> entries)
        {
            TimeSpan total = TimeSpan.Zero;
            var sorted = entries.OrderBy(e => e.EntryDateTime).ToList();

            // Emparelhamento robusto
            for (int i = 0; i < sorted.Count - 1; i++)
            {
                if (sorted[i].EntryType == EntryType.ClockIn && sorted[i + 1].EntryType == EntryType.ClockOut)
                {
                    total += (sorted[i + 1].EntryDateTime - sorted[i].EntryDateTime);
                    i++; // Pula a saída porque já a processamos
                }
            }
            return total;
        }

        private TimeSpan CalcularSaldoPorOcorrencia(TimeOff ocorrencia)
        {
            // Oculto a logica de tipos de ausencia...
            return ocorrencia.Type switch
            {
                TimeOffType.FaltaInjustificada => -_contractedHours,
                _ => TimeSpan.Zero
            };
        }
    }
}
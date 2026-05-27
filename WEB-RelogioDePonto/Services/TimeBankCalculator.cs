using System;
using System.Collections.Generic;
using System.Diagnostics;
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

        // --- CÁLCULO DE SALDO E TEMPO TRABALHADO ---
        public (TimeSpan saldo, TimeSpan totalTrabalhado) CalcularEmMemoria(
            List<TimeClockEntry> picagens,
            List<Anomalies> anomalias,
            DateTime start,
            DateTime end)
        {
            TimeSpan saldoTotal = TimeSpan.Zero;
            TimeSpan totalTrabalhado = TimeSpan.Zero;
            var portugalCalendar = new PortugalPublicHoliday();

            for (DateTime date = start.Date; date <= end.Date; date = date.AddDays(1))
            {
                var diaPicagens = picagens
                    .Where(p => p.EntryDateTime.ToLocalTime().Date == date.Date)
                    .OrderBy(p => p.EntryDateTime)
                    .ToList();

                var diaAnomalia = anomalias.FirstOrDefault(a =>
                    date.Date >= a.StartDate.Date && date.Date <= a.EndDate.Date);

                if (diaAnomalia != null)
                {
                    saldoTotal += CalcularSaldoPorOcorrencia(diaAnomalia);
                }
                else if (diaPicagens.Any())
                {
                    var tempoBruto = CalcularTempoEfetivo(diaPicagens);

                    TimeSpan tempoAjustado = (diaPicagens.Count <= 2 && tempoBruto.TotalHours > 5)
                        ? tempoBruto - _lunchBreak
                        : tempoBruto;

                    totalTrabalhado += tempoAjustado;
                    saldoTotal += (tempoAjustado - _contractedHours);
                }
                else if (!IsDiaDeDescanso(date, portugalCalendar))
                {
                    saldoTotal -= _contractedHours;
                }
            }

            return (saldoTotal, totalTrabalhado);
        }

        // --- MÉTODOS AUXILIARES ---
        // --- ANOMALIAS ---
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

        // --- CÁLCULO DE TEMPO TRABALHADO ---
        private TimeSpan CalcularTempoEfetivo(List<TimeClockEntry> entries)
        {
            TimeSpan total = TimeSpan.Zero;
            var sorted = entries.OrderBy(e => e.EntryDateTime).ToList();

            for (int i = 0; i < sorted.Count - 1; i++)
            {
                var atual = sorted[i];
                var proximo = sorted[i + 1];

                if (atual.EntryType == EntryType.ClockIn && proximo.EntryType == EntryType.ClockOut)
                {
                    total += (proximo.EntryDateTime.ToLocalTime() - atual.EntryDateTime.ToLocalTime());
                    i++; 
                }
            }
            return total;
        }

        // --- DIAS DE DESCANSO ---
        private bool IsDiaDeDescanso(DateTime date, PortugalPublicHoliday calendar) =>
            date.DayOfWeek == DayOfWeek.Saturday ||
            date.DayOfWeek == DayOfWeek.Sunday ||
            calendar.IsPublicHoliday(date);
    }
}
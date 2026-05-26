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
        private readonly TimeSpan _contractedHours = TimeSpan.FromHours(8);
        private readonly TimeSpan _lunchBreak = TimeSpan.FromHours(1);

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
                // Converte sempre para hora local para evitar erros de offset UTC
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

                    // Desconta almoço apenas se for picagem simples (1 entrada + 1 saída) e trabalhou mais de 5h
                    TimeSpan tempoAjustado = (diaPicagens.Count <= 2 && tempoBruto.TotalHours > 5)
                        ? tempoBruto - _lunchBreak
                        : tempoBruto;

                    totalTrabalhado += tempoAjustado;
                    saldoTotal += (tempoAjustado - _contractedHours);
                }
                else if (!IsDiaDeDescanso(date, portugalCalendar))
                {
                    // Se entra aqui sem picagem e sem anomalia → falta injustificada
                    Debug.WriteLine($"[TimeBankCalculator] FALTA DETETADA: {date:dd/MM/yyyy}");
                    saldoTotal -= _contractedHours;
                }
            }

            return (saldoTotal, totalTrabalhado);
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

        private TimeSpan CalcularTempoEfetivo(List<TimeClockEntry> entries)
        {
            TimeSpan total = TimeSpan.Zero;
            // Ordena por data/hora garantidamente
            var sorted = entries.OrderBy(e => e.EntryDateTime).ToList();

            for (int i = 0; i < sorted.Count - 1; i++)
            {
                var atual = sorted[i];
                var proximo = sorted[i + 1];

                // Se for um par de entrada/saída "limpo", calcula a diferença
                if (atual.EntryType == EntryType.ClockIn && proximo.EntryType == EntryType.ClockOut)
                {
                    total += (proximo.EntryDateTime.ToLocalTime() - atual.EntryDateTime.ToLocalTime());
                    i++; // Pula o próximo pois já processamos o par
                }
                // Se encontrarmos pausas, o tempo entre elas não deve contar, 
                // ou o próprio sistema de relógio já faz o desconto. 
                // Com este código, focamo-nos apenas no que é tempo de trabalho real.
            }
            return total;
        }

        private bool IsDiaDeDescanso(DateTime date, PortugalPublicHoliday calendar) =>
            date.DayOfWeek == DayOfWeek.Saturday ||
            date.DayOfWeek == DayOfWeek.Sunday ||
            calendar.IsPublicHoliday(date);
    }
}
using System;
using WEB_RelogioDePonto.Models;

namespace WEB_RelogioDePonto.Services
{
    public class AttendanceComplianceService
    {
        private readonly TimeZoneInfo _ptZone;

        public AttendanceComplianceService()
        {
            // Garante o fuso horário correto independentemente de o servidor estar no Azure, Linux ou Windows
            try { _ptZone = TimeZoneInfo.FindSystemTimeZoneById("Europe/Lisbon"); }
            catch { _ptZone = TimeZoneInfo.FindSystemTimeZoneById("GMT Standard Time"); }
        }

        /// <summary>
        /// Valida a conformidade de uma picagem face ao turno atribuído.
        /// </summary>
        public (bool isCompliant, int deviationMinutes, AnomalyType? anomaly) CheckCompliance(DateTimeOffset entryTime, BaseShift? shift, EntryType type)
        {
            // Se não há turno ou se é dia de folga planeada, está em conformidade
            if (shift == null || shift.IsDayOff) return (true, 0, null);

            var localTimeInPt = TimeZoneInfo.ConvertTime(entryTime, _ptZone);
            var actualTime = localTimeInPt.TimeOfDay;

            if (type == EntryType.ClockIn)
            {
                // diff: Positivo = Atrasado, Negativo = Cedo
                var diff = (actualTime - shift.StartTime).TotalMinutes;
                bool isLate = diff > shift.GracePeriod.TotalMinutes;

                return (
                    isCompliant: !isLate,
                    deviationMinutes: (int)diff,
                    anomaly: isLate ? AnomalyType.EntradaTardia : null
                );
            }
            else if (type == EntryType.ClockOut)
            {
                // diff: Negativo = Saiu Cedo, Positivo = Saiu Mais Tarde
                var diff = (actualTime - shift.EndTime).TotalMinutes;
                bool isEarlyOut = diff < 0;

                return (
                    isCompliant: !isEarlyOut,
                    deviationMinutes: (int)diff,
                    anomaly: isEarlyOut ? AnomalyType.SaidaAntecipada : null
                );
            }

            // Pausas (StartBreak/EndBreak) não validam conformidade de turno por padrão
            return (true, 0, null);
        }
    }
}
using System;
using WEB_RelogioDePonto.Models;

namespace WEB_RelogioDePonto.Services
{
    public class AttendanceComplianceService
    {
        private readonly TimeZoneInfo _ptZone;

        public AttendanceComplianceService()
        {
            // Inicializa o fuso horário de Portugal de forma segura
            try { _ptZone = TimeZoneInfo.FindSystemTimeZoneById("Europe/Lisbon"); }
            catch { _ptZone = TimeZoneInfo.FindSystemTimeZoneById("GMT Standard Time"); }
        }

        public (bool isLate, int deviationMinutes) CheckCompliance(DateTimeOffset entryTime, BaseShift? shift, EntryType type)
        {
            // Se não houver turno definido para o dia, não há como validar compliance
            if (shift == null) return (false, 0);

            // CRUCIAL: Converte o UtcNow recebido para a hora oficial de Portugal
            // Isto garante que o TimeOfDay bate certo com o StartTime/EndTime do turno (ex: 09:00, 18:00)
            var localTimeInPt = TimeZoneInfo.ConvertTime(entryTime, _ptZone);
            var actualTime = localTimeInPt.TimeOfDay;

            if (type == EntryType.ClockIn)
            {
                var scheduledStart = shift.StartTime;
                var diff = (actualTime - scheduledStart).TotalMinutes;

                // Se entrou depois da hora agendada + período de tolerância
                if (diff > shift.GracePeriod.TotalMinutes)
                {
                    return (true, (int)diff);
                }
            }
            else if (type == EntryType.ClockOut)
            {
                var scheduledEnd = shift.EndTime;
                var diff = (scheduledEnd - actualTime).TotalMinutes;

                // Se saiu antes da hora agendada (saída antecipada)
                if (diff > 0)
                {
                    return (true, (int)diff);
                }
            }

            return (false, 0);
        }
    }
}
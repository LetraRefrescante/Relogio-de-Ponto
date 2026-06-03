using System;
using WEB_RelogioDePonto.Models;

namespace WEB_RelogioDePonto.Services
{
    public class AttendanceComplianceService
    {
        private readonly TimeZoneInfo _ptZone;

        public AttendanceComplianceService()
        {
            try { _ptZone = TimeZoneInfo.FindSystemTimeZoneById("Europe/Lisbon"); }
            catch { _ptZone = TimeZoneInfo.FindSystemTimeZoneById("GMT Standard Time"); }
        }

        public (bool isCompliant, int deviationMinutes, AnomalyType? anomaly) CheckCompliance(DateTimeOffset entryTime, BaseShift? shift, EntryType type)
        {
            if (shift == null || shift.IsDayOff) return (true, 0, null);

            var localTimeInPt = TimeZoneInfo.ConvertTime(entryTime, _ptZone);
            var actualTime = localTimeInPt.TimeOfDay;

            if (type == EntryType.ClockIn)
            {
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
                var diff = (actualTime - shift.EndTime).TotalMinutes;
                bool isEarlyOut = diff < 0;

                return (
                    isCompliant: !isEarlyOut,
                    deviationMinutes: (int)diff,
                    anomaly: isEarlyOut ? AnomalyType.SaidaAntecipada : null
                );
            }

            return (true, 0, null);
        }
    }
}
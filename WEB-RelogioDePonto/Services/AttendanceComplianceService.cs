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
        // --- VERIFICAÇÃO DE PONTUALIDADE ---
        public (bool isLate, int deviationMinutes) CheckCompliance(DateTimeOffset entryTime, BaseShift? shift, EntryType type)
        {
            if (shift == null) return (false, 0);

            var localTimeInPt = TimeZoneInfo.ConvertTime(entryTime, _ptZone);
            var actualTime = localTimeInPt.TimeOfDay;

            if (type == EntryType.ClockIn)
            {
                var scheduledStart = shift.StartTime;
                var diff = (actualTime - scheduledStart).TotalMinutes;

                if (diff > shift.GracePeriod.TotalMinutes)
                {
                    return (true, (int)diff);
                }
            }
            else if (type == EntryType.ClockOut)
            {
                var scheduledEnd = shift.EndTime;
                var diff = (scheduledEnd - actualTime).TotalMinutes;

                if (diff > 0)
                {
                    return (true, (int)diff);
                }
            }

            return (false, 0);
        }
    }
}
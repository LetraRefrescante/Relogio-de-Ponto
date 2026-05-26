using WEB_RelogioDePonto.Data;
using WEB_RelogioDePonto.Models;
using Microsoft.EntityFrameworkCore;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace WEB_RelogioDePonto.Services
{
    public class TimeOffService
    {
        private readonly ApplicationDbContext _context;

        public TimeOffService(ApplicationDbContext context) => _context = context;

        public async Task<List<TimeOff>> GetRequestsByOrganizationAsync(int orgId, bool isAdmin)
        {
            // .IgnoreQueryFilters() é CRUCIAL aqui para que o Admin (orgId de sistema ou zero)
            // consiga saltar a barreira do filtro global de Tenant e ver os dados dos colaboradores.
            var query = _context.TimeOffs
                .IgnoreQueryFilters()
                .Include(t => t.Employee)
                .AsQueryable();

            // Se NÃO for Admin (ou seja, for um Manager), filtramos estritamente pela organização dele
            if (!isAdmin)
            {
                query = query.Where(t => t.OrganizationId == orgId);
            }

            return await query.OrderByDescending(t => t.StartDate).ToListAsync();
        }

        public async Task<bool> UpdateStatusAsync(int requestId, int orgId, ApprovalStatus status, string managerNotes)
        {
            var request = await _context.TimeOffs
                .IgnoreQueryFilters()
                .FirstOrDefaultAsync(t => t.Id == requestId);

            if (request == null || request.OrganizationId != orgId) return false;

            request.Status = status;
            request.ManagerNotes = managerNotes;

            if (status == ApprovalStatus.Approved)
            {
                // O número 2 corresponde ao índice de "Férias" na tua View
                var feriasPeriodEnum = (PeriodType)2;

                for (var date = request.StartDate.Date; date <= request.EndDate.Date; date = date.AddDays(1))
                {
                    var calendarEntry = await _context.EmployeeCalendars
                        .IgnoreQueryFilters()
                        .FirstOrDefaultAsync(c => c.EmployeeId == request.EmployeeId && c.Date.Date == date);

                    if (calendarEntry != null)
                    {
                        calendarEntry.Period = feriasPeriodEnum;
                        calendarEntry.BaseShiftId = null;
                        calendarEntry.Description = $"Férias: {request.Reason}";
                    }
                    else
                    {
                        var newCalendarEntry = new EmployeeCalendar
                        {
                            OrganizationId = request.OrganizationId,
                            EmployeeId = request.EmployeeId,
                            Date = date,
                            BaseShiftId = null,
                            Period = feriasPeriodEnum,
                            Description = $"Férias: {request.Reason}"
                        };
                        _context.EmployeeCalendars.Add(newCalendarEntry);
                    }
                }
            }

            await _context.SaveChangesAsync();
            return true;
        }
    }
}
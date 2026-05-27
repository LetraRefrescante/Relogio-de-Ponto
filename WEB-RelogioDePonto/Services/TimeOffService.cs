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

        // --- OBTER PEDIDOS POR ORGANIZAÇÃO ---
        public async Task<List<TimeOff>> GetRequestsByOrganizationAsync(int orgId, bool isAdmin)
        {
            var query = _context.TimeOffs
                .IgnoreQueryFilters()
                .Include(t => t.Employee)
                .AsQueryable();

            if (!isAdmin)
            {
                query = query.Where(t => t.OrganizationId == orgId);
            }

            return await query.OrderByDescending(t => t.StartDate).ToListAsync();
        }

        // --- ATUALIZAR STATUS DO PEDIDO ---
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
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Linq;
using System.Threading.Tasks;
using WEB_RelogioDePonto.Data;

namespace WEB_RelogioDePonto.Controllers
{
    [Route("Admin/[controller]")]
    public class AuditLogsController : Controller
    {
        private readonly ApplicationDbContext _context;

        public AuditLogsController(ApplicationDbContext context)
        {
            _context = context;
        }

        // GET: Admin/AuditLogs
        [HttpGet]
        [Route("")]
        [Route("Index")]
        public async Task<IActionResult> Index(string searchString, string logType)
        {
            var query = _context.AuditLogs.AsNoTracking().AsQueryable();

            // 1. Filtro por Tipo de Evento
            if (!string.IsNullOrEmpty(logType))
            {
                query = query.Where(l => l.Type == logType);
            }

            // 2. Filtro por texto (Agora vai aceitar emails perfeitamente!)
            if (!string.IsNullOrEmpty(searchString))
            {
                query = query.Where(l => l.UserId!.Contains(searchString) || l.TableName.Contains(searchString));
            }

            // Executa a query trazendo os últimos 200 registos
            var logs = await query
                .OrderByDescending(l => l.DateTime)
                .Take(200)
                .ToListAsync();

            ViewBag.CurrentSearch = searchString;
            ViewBag.CurrentType = logType;

            return View("~/Views/Admin/AuditLogs/Index.cshtml", logs);
        }
    }
}
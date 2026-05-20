using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;
using WEB_RelogioDePonto.Data;
using WEB_RelogioDePonto.Models;

namespace WEB_RelogioDePonto.Controllers
{
    [Authorize]
    public class SelfServiceController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly UserManager<IdentityUser> _userManager;

        public SelfServiceController(ApplicationDbContext context, UserManager<IdentityUser> userManager)
        {
            _context = context;
            _userManager = userManager;
        }

        // MÉTODO CENTRAL: CARREGA O PAINEL DO COLABORADOR
        public async Task<IActionResult> Index()
        {
            var userId = _userManager.GetUserId(User);
            if (string.IsNullOrEmpty(userId)) return Challenge();

            var employee = await _context.Employees
                .Include(e => e.Organization)
                .FirstOrDefaultAsync(e => e.UserId == userId);

            if (employee == null)
            {
                TempData["Error"] = "Perfil de colaborador não configurado ou em falta.";
                return RedirectToAction("Index", "Home");
            }

            if (!employee.IsActive)
            {
                TempData["Error"] = "A sua conta de colaborador encontra-se inativa.";
                return RedirectToAction("Index", "Home");
            }

            // Obter locais ativos associados à organização do colaborador (Usando o teu WorkLocation)
            var locations = await _context.WorkLocations
                .Where(wl => wl.OrganizationId == employee.OrganizationId && wl.IsActive)
                .ToListAsync();
            ViewBag.AvailableLocations = locations;

            // Filtrar os registos do dia de hoje (UTC Date base)
            var todayEntries = await _context.TimeClockEntries
                .Include(t => t.WorkLocation)
                .Where(t => t.EmployeeId == employee.Id && t.EntryDateTime >= DateTimeOffset.UtcNow.Date)
                .OrderBy(t => t.EntryDateTime)
                .ToListAsync();

            ViewBag.TodayEntries = todayEntries.OrderByDescending(t => t.EntryDateTime).ToList();

            // Determinar o Estado Atual
            var lastEntry = await _context.TimeClockEntries
                .Where(t => t.EmployeeId == employee.Id)
                .OrderByDescending(t => t.EntryDateTime)
                .FirstOrDefaultAsync();

            ViewBag.CurrentState = lastEntry?.EntryType;

            // Calcular Métricas diárias
            CalculateDailyMetrics(todayEntries);

            return View(employee);
        }

        // POST: REGISTO DA PICAGEM DE PONTO
       [HttpPost]
[ValidateAntiForgeryToken]
public async Task<IActionResult> RegisterTimeEntry(int workLocationId, double latitude, double longitude, string entryTypeSubmit)
{
    var userId = _userManager.GetUserId(User);
    
    // Iniciar a Transação (Isto cria um "trinco" na base de dados para esta operação)
    using (var transaction = await _context.Database.BeginTransactionAsync())
    {
        try
        {
            // 1. Obter Employee dentro da transação
            var employee = await _context.Employees.FirstOrDefaultAsync(e => e.UserId == userId);
            if (employee == null || !employee.IsActive) 
                return RedirectToAction(nameof(Index));

            if (!Enum.TryParse(entryTypeSubmit, out EntryType requestedType))
                return RedirectToAction(nameof(Index));

            // 2. OBTER O ESTADO ATUAL (AGORA DENTRO DA TRANSAÇÃO)
            // Isto garante que nenhum outro pedido possa ler ou escrever enquanto estamos a validar
            var lastEntry = await _context.TimeClockEntries
                .Where(t => t.EmployeeId == employee.Id)
                .OrderByDescending(t => t.EntryDateTime)
                .FirstOrDefaultAsync();

            var currentState = lastEntry?.EntryType;

            // --- Validações de Máquina de Estados ---
            if (requestedType == EntryType.ClockIn && currentState != null && currentState != EntryType.ClockOut)
            {
                TempData["Error"] = "Serviço anterior ainda aberto.";
                return RedirectToAction(nameof(Index));
            }
            
            // ... (coloca aqui as tuas outras validações de estado) ...

            // 3. Validação Geográfica
            var location = await _context.WorkLocations.FirstOrDefaultAsync(l => l.Id == workLocationId);
            if (location == null) return RedirectToAction(nameof(Index));

            double distance = CalculateDistance(latitude, longitude, location.Latitude, location.Longitude);
            if (distance > location.AllowedRadiusMeters)
            {
                TempData["Error"] = "Fora de raio.";
                return RedirectToAction(nameof(Index));
            }

            // 4. Gravação
            var entry = new TimeClockEntry
            {
                OrganizationId = employee.OrganizationId,
                EmployeeId = employee.Id,
                WorkLocationId = location.Id,
                EntryType = requestedType,
                EntryDateTime = DateTimeOffset.UtcNow,
                Latitude = latitude,
                Longitude = longitude,
                DistanceMeters = distance,
                IsLocationValid = true,
                IpAddress = HttpContext.Connection.RemoteIpAddress?.ToString() ?? "0.0.0.0",
                UserAgent = Request.Headers["User-Agent"].ToString() ?? "Desconhecido",
                Source = Source.Web,
                CreatedAt = DateTimeOffset.UtcNow,
                CreatedByUserId = userId
            };

            _context.TimeClockEntries.Add(entry);
            
            // Gravar alterações
            await _context.SaveChangesAsync();

            // COMMIT: Confirma a transação
            await transaction.CommitAsync();

            TempData["Success"] = "Registo efetuado com sucesso!";
            return RedirectToAction(nameof(Index));
        }
        catch (Exception)
        {
            // Em caso de erro, a transação é automaticamente descartada (Rollback)
            // Isso evita lixo na base de dados
            TempData["Error"] = "Ocorreu um erro ao processar o registo. Tente novamente.";
            return RedirectToAction(nameof(Index));
        }
    }
}

        public async Task<IActionResult> MyTimeClock()
        {
            var userId = _userManager.GetUserId(User);
            if (string.IsNullOrEmpty(userId)) return Challenge();

            var entries = await _context.TimeClockEntries
                .Include(t => t.WorkLocation)
                .Where(t => t.Employee != null && t.Employee.UserId == userId)
                .OrderByDescending(t => t.EntryDateTime)
                .ToListAsync();

            return View(entries);
        }

        #region Cálculos e Métricas
        private double CalculateDistance(double lat1, double lon1, double lat2, double lon2)
        {
            double r = 6371000; // Metros
            double dLat = ToRadians(lat2 - lat1);
            double dLon = ToRadians(lon2 - lon1);

            double a = Math.Sin(dLat / 2) * Math.Sin(dLat / 2) +
                       Math.Cos(ToRadians(lat1)) * Math.Cos(ToRadians(lat2)) *
                       Math.Sin(dLon / 2) * Math.Sin(dLon / 2);

            double c = 2 * Math.Asin(Math.Sqrt(a));
            return r * c;
        }

        private double ToRadians(double angle) => (Math.PI / 180) * angle;

        private void CalculateDailyMetrics(List<TimeClockEntry> entries)
        {
            TimeSpan workedTotal = TimeSpan.Zero;
            TimeSpan breakTotal = TimeSpan.Zero;

            DateTimeOffset? firstIn = entries.FirstOrDefault(e => e.EntryType == EntryType.ClockIn)?.EntryDateTime;
            DateTimeOffset? lastOut = entries.LastOrDefault(e => e.EntryType == EntryType.ClockOut)?.EntryDateTime;

            for (int i = 0; i < entries.Count; i++)
            {
                var current = entries[i];
                if (i + 1 < entries.Count)
                {
                    var next = entries[i + 1];
                    var diff = next.EntryDateTime - current.EntryDateTime;

                    if (current.EntryType == EntryType.ClockIn || current.EntryType == EntryType.EndBreak)
                    {
                        if (next.EntryType == EntryType.StartBreak || next.EntryType == EntryType.ClockOut)
                            workedTotal += diff;
                    }
                    if (current.EntryType == EntryType.StartBreak && next.EntryType == EntryType.EndBreak)
                    {
                        breakTotal += diff;
                    }
                }
                else
                {
                    if (current.EntryType == EntryType.ClockIn || current.EntryType == EntryType.EndBreak)
                        workedTotal += (DateTimeOffset.UtcNow - current.EntryDateTime);
                    if (current.EntryType == EntryType.StartBreak)
                        breakTotal += (DateTimeOffset.UtcNow - current.EntryDateTime);
                }
            }

            ViewBag.TotalWorkedTime = $"{(int)workedTotal.TotalHours:00}:{workedTotal.Minutes:00}";
            ViewBag.TotalBreakTime = $"{(int)breakTotal.TotalHours:00}:{breakTotal.Minutes:00}";
            ViewBag.FirstClockIn = firstIn.HasValue ? firstIn.Value.ToLocalTime().ToString("HH:mm") : "--:--";
            ViewBag.LastClockOut = lastOut.HasValue ? lastOut.Value.ToLocalTime().ToString("HH:mm") : "--:--";
        }
        #endregion
    }
}
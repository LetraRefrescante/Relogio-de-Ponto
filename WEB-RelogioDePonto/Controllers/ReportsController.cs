using ClosedXML.Excel;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using PublicHoliday;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using System.Text;
using WEB_RelogioDePonto.Data;
using WEB_RelogioDePonto.Models;
using WEB_RelogioDePonto.Services;
using WEB_RelogioDePonto.ViewModels;

namespace WEB_RelogioDePonto.Controllers
{
    [Route("Reports")]
    public class ReportsController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly Microsoft.AspNetCore.Identity.UserManager<IdentityUser> _userManager;
        private readonly TimeBankCalculator _calculator;

        public ReportsController(
            ApplicationDbContext context,
            Microsoft.AspNetCore.Identity.UserManager<IdentityUser> userManager,
            TimeBankCalculator calculator)
        {
            _context = context;
            _userManager = userManager;
            _calculator = calculator;
        }

        // Fuso Horário de Portugal (Evita bugs ao alojar no Azure/AWS onde o servidor é UTC)
        private static DateTime ConverteParaHoraPortugal(DateTimeOffset dateTimeOffset)
        {
            var tzId = OperatingSystem.IsWindows() ? "Romance Standard Time" : "Europe/Lisbon";
            var portugalTz = TimeZoneInfo.FindSystemTimeZoneById(tzId);

            // Converte o momento exato do DateTimeOffset para o fuso horário de Portugal
            return TimeZoneInfo.ConvertTime(dateTimeOffset, portugalTz).DateTime;
        }

        // --- OBTER ORGANIZATION ID ---
        private async Task<int?> GetLoggedUserOrganizationId()
        {
            var userId = _userManager.GetUserId(User);

            if (userId == null)
                return null;

            var employee = await _context.Employees
                .IgnoreQueryFilters()
                .AsNoTracking()
                .FirstOrDefaultAsync(e => e.UserId == userId);

            return employee?.OrganizationId;
        }

        // --- INDEX (ADMIN / MANAGER) ---
        [Authorize(Roles = "Admin,Manager")]
        [HttpGet("")]
        [HttpGet("Index")]
        public async Task<IActionResult> Index(ReportFilterViewModel model, string? reportType)
        {
            bool isAdmin = User.IsInRole("Admin");

            int? managerOrgId = !isAdmin
                ? await GetLoggedUserOrganizationId()
                : null;

            if (!isAdmin && managerOrgId == null)
            {
                ViewBag.Warning = "A sua conta de gestor não está associada a nenhuma organização.";
                return View("~/Views/Reports/Index.cshtml", model);
            }

            // Normalização das Datas Padrão
            if (model.StartDate == DateTime.MinValue)
                model.StartDate = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1);

            if (model.EndDate == DateTime.MinValue)
                model.EndDate = DateTime.Today;

            if (!isAdmin)
                model.SelectedOrganizationId = managerOrgId;

            int? activeOrgId = isAdmin ? model.SelectedOrganizationId : managerOrgId;

            // --- CASCATA INTELIGENTE: Limpeza de Filtros Fantasma ---
            if (activeOrgId.HasValue)
            {
                if (model.SelectedDepartmentId.HasValue)
                {
                    var deptValido = await _context.Employees
                        .IgnoreQueryFilters()
                        .AnyAsync(e => e.OrganizationId == activeOrgId.Value && e.DepartmentId == model.SelectedDepartmentId.Value);

                    if (!deptValido) model.SelectedDepartmentId = null;
                }

                if (model.SelectedEmployeeId.HasValue)
                {
                    var empValido = await _context.Employees
                        .AnyAsync(e => e.OrganizationId == activeOrgId.Value && e.Id == model.SelectedEmployeeId.Value);

                    if (!empValido) model.SelectedEmployeeId = null;
                }
            }

            if (model.SelectedDepartmentId.HasValue && model.SelectedEmployeeId.HasValue)
            {
                var empNoDepto = await _context.Employees
                    .AnyAsync(e => e.Id == model.SelectedEmployeeId.Value && e.DepartmentId == model.SelectedDepartmentId.Value);

                if (!empNoDepto) model.SelectedEmployeeId = null;
            }

            // --- PROCESSAR DADOS DO RELATÓRIO ---
            if (!string.IsNullOrWhiteSpace(reportType))
            {
                model = await ProcessarDadosRelatorio(
                    model,
                    reportType,
                    isAdmin,
                    managerOrgId);

                ViewBag.ActiveReport = reportType;
            }

            // --- POPULAR OS DROPDOWNS ---
            await PopulateDropdowns(model, isAdmin, managerOrgId);

            return View("~/Views/Reports/Index.cshtml", model);
        }

        // --- EXPORT (ADMIN / MANAGER) ---
        [Authorize(Roles = "Admin,Manager")]
        [HttpGet("Export")]
        public async Task<IActionResult> Export(
            ReportFilterViewModel model,
            string reportType,
            string format)
        {
            bool isAdmin = User.IsInRole("Admin");

            int? managerOrgId = !isAdmin
                ? await GetLoggedUserOrganizationId()
                : null;

            if (!isAdmin && managerOrgId == null)
                return Unauthorized();

            model = await ProcessarDadosRelatorio(
                model,
                reportType,
                isAdmin,
                managerOrgId);

            string fileName = $"Relatorio_{reportType}_{DateTime.Now:yyyyMMdd_HHmm}";

            return format.ToLower() switch
            {
                "csv" => ExportToCsv(model, reportType, fileName),
                "excel" => ExportToExcel(model, reportType, fileName),
                "pdf" => ExportToPdf(model, reportType, fileName),
                _ => BadRequest("Formato inválido.")
            };
        }

        // --- LISTAGEM (COLABORADOR) ---
        [Authorize(Roles = "Employee")]
        [HttpGet("MyReports")]
        public async Task<IActionResult> MyReports(
            ReportFilterViewModel model,
            string? reportType)
        {
            var userId = _userManager.GetUserId(User);

            if (userId == null)
                return Unauthorized();

            var employee = await _context.Employees
                .IgnoreQueryFilters()
                .AsNoTracking()
                .FirstOrDefaultAsync(e => e.UserId == userId);

            if (employee == null)
            {
                ViewBag.Warning = "O seu utilizador não está associado a nenhuma ficha de colaborador.";
                return View("~/Views/Reports/MyReports.cshtml", model);
            }

            if (model.StartDate == DateTime.MinValue)
                model.StartDate = new DateTime(DateTime.Now.Year, DateTime.Now.Month, 1);

            if (model.EndDate == DateTime.MinValue)
                model.EndDate = DateTime.Now;

            model.SelectedEmployeeId = employee.Id;
            model.SelectedOrganizationId = employee.OrganizationId;
            model.SelectedDepartmentId = employee.DepartmentId;
            model.SelectedWorkLocationId = null;

            if (!string.IsNullOrWhiteSpace(reportType))
            {
                model = await ProcessarDadosRelatorio(
                    model,
                    reportType,
                    false,
                    employee.OrganizationId);

                ViewBag.ActiveReport = reportType;
            }

            return View("~/Views/Reports/MyReports.cshtml", model);
        }

        // --- EXPORT (COLABORADOR) ---
        [Authorize(Roles = "Employee")]
        [HttpGet("ExportMyReport")]
        public async Task<IActionResult> ExportMyReport(
            ReportFilterViewModel model,
            string reportType,
            string format)
        {
            var userId = _userManager.GetUserId(User);

            if (userId == null)
                return Unauthorized();

            var employee = await _context.Employees
                .IgnoreQueryFilters()
                .AsNoTracking()
                .FirstOrDefaultAsync(e => e.UserId == userId);

            if (employee == null)
                return BadRequest("Colaborador inválido.");

            model.SelectedEmployeeId = employee.Id;
            model.SelectedOrganizationId = employee.OrganizationId;

            model = await ProcessarDadosRelatorio(
                model,
                reportType,
                false,
                employee.OrganizationId);

            string fileName = $"MeuRelatorio_{reportType}_{DateTime.Now:yyyyMMdd_HHmm}";

            return format.ToLower() switch
            {
                "csv" => ExportToCsv(model, reportType, fileName),
                "excel" => ExportToExcel(model, reportType, fileName),
                "pdf" => ExportToPdf(model, reportType, fileName),
                _ => BadRequest("Formato inválido.")
            };
        }

        // --- DEFINIÇÃO DA CHAVE COMPOSTA ---
        public record EmpDateKey(int EmployeeId, DateTime Date);

        // --- PROCESSAMENTO CENTRAL ---
        private async Task<ReportFilterViewModel> ProcessarDadosRelatorio(
            ReportFilterViewModel model,
            string reportType,
            bool isAdmin,
            int? managerOrgId)
        {
            // 1. EXCLUIR ADMINS E MANAGERS DOS RELATÓRIOS DIRETAMENTE VIA BANCO (Otimizado)
            var excludedRoleIdsQuery = _context.Roles
                .Where(r => r.Name == "Admin" || r.Name == "Manager")
                .Select(r => r.Id);

            var excludedUserIdsQuery = _context.UserRoles
                .Where(ur => excludedRoleIdsQuery.Contains(ur.RoleId))
                .Select(ur => ur.UserId);

            // 2. FILTRAGEM BASE DE COLABORADORES
            var empQuery = _context.Employees
                .Include(e => e.Department)
                .IgnoreQueryFilters()
                .AsNoTracking()
                .Where(e => e.UserId != null && !excludedUserIdsQuery.Contains(e.UserId));

            int? activeOrgId = null;
            if (!isAdmin)
            {
                activeOrgId = managerOrgId!.Value;
                empQuery = empQuery.Where(e => e.OrganizationId == activeOrgId.Value);
            }
            else if (model.SelectedOrganizationId.HasValue)
            {
                activeOrgId = model.SelectedOrganizationId.Value;
                empQuery = empQuery.Where(e => e.OrganizationId == activeOrgId.Value);
            }

            if (model.SelectedDepartmentId.HasValue)
                empQuery = empQuery.Where(e => e.DepartmentId == model.SelectedDepartmentId.Value);

            if (model.SelectedEmployeeId.HasValue)
                empQuery = empQuery.Where(e => e.Id == model.SelectedEmployeeId.Value);

            // FILTRAGEM INTELIGENTE POR OBRA NA BASE DE DADOS (Subquery SQL)
            if (model.SelectedWorkLocationId.HasValue && model.SelectedWorkLocationId.Value > 0)
            {
                var empsComPicagemNaObraQuery = _context.TimeClockEntries
                    .Where(t => t.WorkLocationId == model.SelectedWorkLocationId.Value &&
                                t.EntryDateTime >= model.StartDate.Date &&
                                t.EntryDateTime < model.EndDate.Date.AddDays(1))
                    .Select(t => t.EmployeeId)
                    .Distinct();

                empQuery = empQuery.Where(e => empsComPicagemNaObraQuery.Contains(e.Id));
            }

            // Guardamos a query de IDs dos empregados elegíveis para usar como subquery abaixo
            var employeeIdsQuery = empQuery.Select(e => e.Id);

            // 3. BUSCA DE DADOS OTIMIZADA USANDO SUBQUERIES (Evita o limite de 2100 parâmetros do SQL)
            var todosCalendarios = await _context.EmployeeCalendars
                .IgnoreQueryFilters()
                .AsNoTracking()
                .Where(c => c.Date >= model.StartDate.Date && c.Date <= model.EndDate.Date && employeeIdsQuery.Contains(c.EmployeeId))
                .ToListAsync();

            var entriesQuery = _context.TimeClockEntries
                .IgnoreQueryFilters()
                .AsNoTracking()
                .Where(t => employeeIdsQuery.Contains(t.EmployeeId) &&
                            t.EntryDateTime >= model.StartDate.Date &&
                            t.EntryDateTime < model.EndDate.Date.AddDays(1));

            var allEntries = await entriesQuery.ToListAsync();
            var employees = await empQuery.ToListAsync();

            // 4. BUSCA DE ANOMALIAS OTIMIZADA
            var allAnomalies = await _context.Anomalies
                .IgnoreQueryFilters()
                .AsNoTracking()
                .Where(a => a.StartDate.Date <= model.EndDate.Date &&
                            a.EndDate.Date >= model.StartDate.Date &&
                            a.EmployeeId.HasValue && employeeIdsQuery.Contains(a.EmployeeId.Value))
                .ToListAsync();

            // 5. RECURSOS DE APOIO
            var locations = await _context.WorkLocations.IgnoreQueryFilters().AsNoTracking().ToListAsync();
            var portugalCalendar = new PortugalPublicHoliday();

            // 6. CRIAÇÃO DE LOOKUPS (Mapeamentos ultrarápidos em memória O(1))
            var entriesByEmpDate = allEntries.ToLookup(e => new EmpDateKey(e.EmployeeId, e.EntryDateTime.Date));
            var entriesByEmp = allEntries.ToLookup(e => e.EmployeeId);
            var anomaliesByEmp = allAnomalies.ToLookup(a => a.EmployeeId);
            var calendarsByEmpDate = todosCalendarios.ToLookup(c => new EmpDateKey(c.EmployeeId, c.Date.Date));
            var calendarsByEmp = todosCalendarios.ToLookup(c => c.EmployeeId);

            // 7. INICIALIZAÇÃO DO MODELO
            model.DailyReportData = new List<DailyReportRow>();
            model.MonthlyReportData = new List<MonthlyReportSummary>();
            model.BreakReportData = new List<BreakReportRow>();
            model.IrregularityReportData = new List<IrregularityReportRow>();

            // 8. ORQUESTRAÇÃO DE PROCESSAMENTO
            switch (reportType.ToLower())
            {
                case "daily":
                case "hours":
                case "worklocation":
                    ProcessarDailyReport(model, employees, entriesByEmpDate, anomaliesByEmp, calendarsByEmpDate, locations, portugalCalendar, reportType);
                    break;
                case "monthly":
                    ProcessarMonthlyReport(model, employees, entriesByEmp, anomaliesByEmp, calendarsByEmp);
                    break;
                case "breaks":
                    ProcessarBreakReport(model, employees, entriesByEmpDate, GetDateRange(model.StartDate, model.EndDate));
                    break;
                case "irregularities":
                    ProcessarIrregularityReport(model, employees, entriesByEmpDate, anomaliesByEmp, calendarsByEmpDate, GetDateRange(model.StartDate, model.EndDate), portugalCalendar);
                    break;
            }

            return model;
        }

        // --- MÉTODOS AUXILIARES ---

        private void ProcessarDailyReport(
    ReportFilterViewModel model,
    List<Employee> employees,
    ILookup<EmpDateKey, TimeClockEntry> entriesByEmpDate,
    ILookup<int?, Anomalies> anomaliesByEmp,
    ILookup<EmpDateKey, EmployeeCalendar> calendarsByEmpDate,
    List<WorkLocation> locations,
    PortugalPublicHoliday portugalCalendar,
    string reportType)
        {
            foreach (var date in GetDateRange(model.StartDate, model.EndDate))
            {
                foreach (var emp in employees)
                {
                    var entriesDay = entriesByEmpDate[new EmpDateKey(emp.Id, date.Date)].OrderBy(p => p.EntryDateTime).ToList();
                    var anomalyDay = anomaliesByEmp[emp.Id].FirstOrDefault(a => date.Date >= a.StartDate.Date && date.Date <= a.EndDate.Date);
                    var calendariosDoDia = calendarsByEmpDate[new EmpDateKey(emp.Id, date.Date)].ToList();

                    var (saldo, trabalhado) = _calculator.CalcularEmMemoria(
                        entriesDay,
                        anomalyDay != null ? new List<Anomalies> { anomalyDay } : new List<Anomalies>(),
                        calendariosDoDia,
                        date,
                        date);

                    if (reportType == "hours" && !entriesDay.Any() && anomalyDay == null) continue;

                    model.DailyReportData.Add(new DailyReportRow
                    {
                        Data = date,
                        EmployeeNumber = emp.EmployeeNumber ?? "N/A",
                        EmployeeName = emp.FullName,
                        DepartmentName = emp.Department?.Name ?? "Sem Departamento",
                        WorkLocationName = locations.FirstOrDefault(l => l.Id == entriesDay.FirstOrDefault()?.WorkLocationId)?.Name ?? "Geral",
                        PrimeiraEntrada = entriesDay.FirstOrDefault(p => p.EntryType == EntryType.ClockIn) != null
                            ? ConverteParaHoraPortugal(entriesDay.First(p => p.EntryType == EntryType.ClockIn).EntryDateTime).ToString("HH:mm") : "--:--",
                        UltimaSaida = entriesDay.LastOrDefault(p => p.EntryType == EntryType.ClockOut) != null
                            ? ConverteParaHoraPortugal(entriesDay.Last(p => p.EntryType == EntryType.ClockOut).EntryDateTime).ToString("HH:mm") : "--:--",
                        HorasTrabalhadas = $"{(int)trabalhado.TotalHours:00}:{trabalhado.Minutes:D2}",
                        SaldoDoDia = $"{(saldo < TimeSpan.Zero ? "-" : "+")}{(int)Math.Abs(saldo.TotalHours):00}:{Math.Abs(saldo.Minutes):D2}",
                        IsNegative = saldo < TimeSpan.Zero,

                        Ocorrencia = anomalyDay != null ? anomalyDay.Type.ToString() :
                                     (entriesDay.Count % 2 != 0) ? "Marcação Incompleta" : // <--- Se for ímpar, avisa logo!
                                     (date.DayOfWeek == DayOfWeek.Saturday || date.DayOfWeek == DayOfWeek.Sunday) ? "Fim de Semana" :
                                     portugalCalendar.IsPublicHoliday(date) ? "Feriado" :
                                     (calendariosDoDia.FirstOrDefault()?.Period.ToString().ToLower().Contains("feria") ?? false) ? "Férias" :
                                     (calendariosDoDia.FirstOrDefault()?.Period.ToString().ToLower().Contains("folga") ?? false) ? "Folga" :
                                     !entriesDay.Any() ? "Falta Injustificada" : "Normal"
                    });
                }
            }

            if (reportType == "worklocation")
                model.DailyReportData = model.DailyReportData.OrderBy(x => x.WorkLocationName).ThenBy(x => x.Data).ToList();
        }

        private void ProcessarMonthlyReport(
            ReportFilterViewModel model,
            List<Employee> employees,
            ILookup<int, TimeClockEntry> entriesByEmp,
            ILookup<int?, Anomalies> anomaliesByEmp,
            ILookup<int, EmployeeCalendar> calendarsByEmp)
        {
            foreach (var emp in employees)
            {
                var empEntries = entriesByEmp[emp.Id].ToList();
                var (saldo, trabalhado) = _calculator.CalcularEmMemoria(
                    empEntries,
                    anomaliesByEmp[emp.Id].ToList(),
                    calendarsByEmp[emp.Id].ToList(),
                    model.StartDate,
                    model.EndDate);

                model.MonthlyReportData.Add(new MonthlyReportSummary
                {
                    EmployeeNumber = emp.EmployeeNumber ?? "N/A",
                    EmployeeName = emp.FullName,
                    DepartmentName = emp.Department?.Name ?? "Sem Departamento",
                    // Correção fuso horário inteligente para o agrupamento por dia
                    DiasTrabalhados = empEntries.Select(x => ConverteParaHoraPortugal(x.EntryDateTime).Date).Distinct().Count(),
                    DiasAusente = anomaliesByEmp[emp.Id].Count(),
                    TotalHorasTrabalhadas = $"{(int)trabalhado.TotalHours:00}:{trabalhado.Minutes:D2}",
                    SaldoAcumulado = $"{(saldo < TimeSpan.Zero ? "-" : "+")}{(int)Math.Abs(saldo.TotalHours):00}:{Math.Abs(saldo.Minutes):D2}",
                    IsNegative = saldo < TimeSpan.Zero
                });
            }
        }

        private void ProcessarBreakReport(
            ReportFilterViewModel model,
            List<Employee> employees,
            ILookup<EmpDateKey, TimeClockEntry> entriesByEmpDate,
            IEnumerable<DateTime> dateRange)
        {
            foreach (var date in dateRange)
            {
                foreach (var emp in employees)
                {
                    var entriesDay = entriesByEmpDate[new EmpDateKey(emp.Id, date.Date)].OrderBy(p => p.EntryDateTime).ToList();
                    for (int i = 0; i < entriesDay.Count - 1; i++)
                    {
                        if (entriesDay[i].EntryType == EntryType.StartBreak && entriesDay[i + 1].EntryType == EntryType.EndBreak)
                        {
                            var tempo = entriesDay[i + 1].EntryDateTime - entriesDay[i].EntryDateTime;
                            model.BreakReportData.Add(new BreakReportRow
                            {
                                Data = date,
                                EmployeeName = emp.FullName,
                                InicioPausa = ConverteParaHoraPortugal(entriesDay[i].EntryDateTime).ToString("HH:mm"),
                                FimPausa = ConverteParaHoraPortugal(entriesDay[i + 1].EntryDateTime).ToString("HH:mm"),
                                TempoTotalPausa = $"{(int)tempo.TotalHours:00}:{tempo.Minutes:D2}"
                            });
                        }
                    }
                }
            }
        }

        private void ProcessarIrregularityReport(
            ReportFilterViewModel model,
            List<Employee> employees,
            ILookup<EmpDateKey, TimeClockEntry> entriesByEmpDate,
            ILookup<int?, Anomalies> anomaliesByEmp,
            ILookup<EmpDateKey, EmployeeCalendar> calendarsByEmpDate,
            IEnumerable<DateTime> dateRange,
            PortugalPublicHoliday portugalCalendar)
        {
            foreach (var date in dateRange)
            {
                foreach (var emp in employees)
                {
                    var entriesDay = entriesByEmpDate[new EmpDateKey(emp.Id, date.Date)].ToList();
                    var anomalyDay = anomaliesByEmp[emp.Id].FirstOrDefault(a => date.Date >= a.StartDate.Date && date.Date <= a.EndDate.Date);
                    var calendariosDoDia = calendarsByEmpDate[new EmpDateKey(emp.Id, date.Date)].ToList();

                    bool temRegistoCalendario = calendariosDoDia.Any(c =>
                        c.Period.ToString().ToLower().Contains("feria") ||
                        c.Period.ToString().ToLower().Contains("folga"));

                    if (entriesDay.Count > 0 && entriesDay.Count % 2 != 0)
                        model.IrregularityReportData.Add(new IrregularityReportRow
                        {
                            Data = date,
                            EmployeeName = emp.FullName,
                            TipoIrregularidade = "Falta de Marcação",
                            Detalhes = $"Foram detetadas {entriesDay.Count} marcações."
                        });

                    bool isDiaUtil = date.DayOfWeek != DayOfWeek.Saturday &&
                                     date.DayOfWeek != DayOfWeek.Sunday &&
                                     !portugalCalendar.IsPublicHoliday(date);

                    if (!entriesDay.Any() && anomalyDay == null && isDiaUtil && !temRegistoCalendario)
                        model.IrregularityReportData.Add(new IrregularityReportRow
                        {
                            Data = date,
                            EmployeeName = emp.FullName,
                            TipoIrregularidade = "Falta Injustificada",
                            Detalhes = "Nenhuma marcação ou anomalia registada."
                        });
                }
            }
        }

        // --- EXPORTAR PARA CSV ---
        private IActionResult ExportToCsv(ReportFilterViewModel data, string type, string fileName)
        {
            var builder = new StringBuilder();
            builder.AppendLine("sep=;");

            switch (type.ToLower())
            {
                case "daily":
                case "hours":
                case "worklocation":
                    builder.AppendLine("Data;Nº Mec.;Colaborador;Departamento;Local;Entrada;Saída;Horas;Saldo;Ocorrência");
                    foreach (var row in data.DailyReportData)
                        builder.AppendLine($"{row.Data:dd/MM/yyyy};{row.EmployeeNumber};{row.EmployeeName};{row.DepartmentName};{row.WorkLocationName};{row.PrimeiraEntrada};{row.UltimaSaida};{row.HorasTrabalhadas};{row.SaldoDoDia};{row.Ocorrencia}");
                    break;

                case "irregularities":
                    builder.AppendLine("Data;Colaborador;Tipo;Detalhes");
                    foreach (var row in data.IrregularityReportData)
                        builder.AppendLine($"{row.Data:dd/MM/yyyy};{row.EmployeeName};{row.TipoIrregularidade};{row.Detalhes}");
                    break;

                case "breaks":
                    builder.AppendLine("Data;Colaborador;Início Pausa;Fim Pausa;Tempo Total");
                    foreach (var row in data.BreakReportData)
                        builder.AppendLine($"{row.Data:dd/MM/yyyy};{row.EmployeeName};{row.InicioPausa};{row.FimPausa};{row.TempoTotalPausa}");
                    break;
            }

            return File(Encoding.UTF8.GetBytes(builder.ToString()), "text/csv", $"{fileName}.csv");
        }

        // --- EXPORTAR PARA EXCEL ---
        private IActionResult ExportToExcel(ReportFilterViewModel data, string type, string fileName)
        {
            using var workbook = new XLWorkbook();
            var ws = workbook.Worksheets.Add("Relatório");
            int row = 1;

            if (type == "daily" || type == "hours" || type == "worklocation")
            {
                var headers = new[] { "Data", "Nº Mec.", "Colaborador", "Departamento", "Local", "Entrada", "Saída", "Horas", "Saldo", "Ocorrência" };
                for (int i = 0; i < headers.Length; i++) ws.Cell(row, i + 1).Value = headers[i];
                row++;

                foreach (var r in data.DailyReportData)
                {
                    ws.Cell(row, 1).Value = r.Data.ToString("dd/MM/yyyy");
                    ws.Cell(row, 2).Value = r.EmployeeNumber;
                    ws.Cell(row, 3).Value = r.EmployeeName;
                    ws.Cell(row, 4).Value = r.DepartmentName;
                    ws.Cell(row, 5).Value = r.WorkLocationName;
                    ws.Cell(row, 6).Value = r.PrimeiraEntrada;
                    ws.Cell(row, 7).Value = r.UltimaSaida;
                    ws.Cell(row, 8).Value = r.HorasTrabalhadas;
                    ws.Cell(row, 9).Value = r.SaldoDoDia;
                    ws.Cell(row, 10).Value = r.Ocorrencia;
                    ws.Cell(row, 9).Style.Font.FontColor = r.IsNegative ? XLColor.Red : XLColor.DarkGreen;
                    row++;
                }
            }
            else if (type == "irregularities")
            {
                var headers = new[] { "Data", "Colaborador", "Tipo Irregularidade", "Detalhes" };
                for (int i = 0; i < headers.Length; i++) ws.Cell(row, i + 1).Value = headers[i];
                row++;

                foreach (var r in data.IrregularityReportData)
                {
                    ws.Cell(row, 1).Value = r.Data.ToString("dd/MM/yyyy");
                    ws.Cell(row, 2).Value = r.EmployeeName;
                    ws.Cell(row, 3).Value = r.TipoIrregularidade;
                    ws.Cell(row, 4).Value = r.Detalhes;
                    row++;
                }
            }
            else if (type == "breaks")
            {
                var headers = new[] { "Data", "Colaborador", "Início Pausa", "Fim Pausa", "Tempo Total" };
                for (int i = 0; i < headers.Length; i++) ws.Cell(row, i + 1).Value = headers[i];
                row++;

                foreach (var r in data.BreakReportData)
                {
                    ws.Cell(row, 1).Value = r.Data.ToString("dd/MM/yyyy");
                    ws.Cell(row, 2).Value = r.EmployeeName;
                    ws.Cell(row, 3).Value = r.InicioPausa;
                    ws.Cell(row, 4).Value = r.FimPausa;
                    ws.Cell(row, 5).Value = r.TempoTotalPausa;
                    row++;
                }
            }

            var headerRow = ws.Row(1);
            headerRow.Style.Font.Bold = true;
            headerRow.Style.Font.FontColor = XLColor.White;
            headerRow.Style.Fill.BackgroundColor = XLColor.DarkBlue;
            headerRow.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
            ws.Columns().AdjustToContents();

            using var stream = new MemoryStream();
            workbook.SaveAs(stream);
            return File(stream.ToArray(), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", $"{fileName}.xlsx");
        }

        // Nota: O método PopulateDropdowns e GetDateRange devem ser colados logo abaixo, conforme corrigido anteriormente.
        // --- EXPORTAR PARA PDF ---
        private IActionResult ExportToPdf(ReportFilterViewModel data, string type, string fileName)
        {
            // NOTA: Recomenda-se mover a linha abaixo para o teu Program.cs, 
            // para que seja executada apenas uma vez no arranque da aplicação.
            QuestPDF.Settings.License = LicenseType.Community;

            var pdfBytes = Document.Create(container =>
            {
                container.Page(page =>
                {
                    page.Size(PageSizes.A4.Landscape());
                    page.Margin(20);
                    page.Header().Text("Central de Relatórios").SemiBold().FontSize(18).FontColor(Colors.Blue.Darken2);

                    page.Content().Table(table =>
                    {
                        if (type == "daily" || type == "hours" || type == "worklocation")
                        {
                            table.ColumnsDefinition(columns => { for (int i = 0; i < 8; i++) columns.RelativeColumn(); });
                            table.Header(header => {
                                header.Cell().Text("Data").Bold();
                                header.Cell().Text("Nº Mec.").Bold();
                                header.Cell().Text("Colaborador").Bold();
                                header.Cell().Text("Departamento").Bold();
                                header.Cell().Text("Entrada").Bold();
                                header.Cell().Text("Saída").Bold();
                                header.Cell().Text("Horas").Bold();
                                header.Cell().Text("Saldo").Bold();
                            });
                            foreach (var r in data.DailyReportData)
                            {
                                table.Cell().Text(r.Data.ToString("dd/MM/yyyy"));
                                table.Cell().Text(r.EmployeeNumber);
                                table.Cell().Text(r.EmployeeName);
                                table.Cell().Text(r.DepartmentName);
                                table.Cell().Text(r.PrimeiraEntrada);
                                table.Cell().Text(r.UltimaSaida);
                                table.Cell().Text(r.HorasTrabalhadas);
                                table.Cell().Text(r.SaldoDoDia).FontColor(r.IsNegative ? Colors.Red.Medium : Colors.Green.Medium);
                            }
                        }
                        else if (type == "irregularities")
                        {
                            table.ColumnsDefinition(columns => {
                                columns.RelativeColumn();
                                columns.RelativeColumn(2);
                                columns.RelativeColumn();
                                columns.RelativeColumn(2);
                            });
                            table.Header(header => {
                                header.Cell().Text("Data").Bold();
                                header.Cell().Text("Colaborador").Bold();
                                header.Cell().Text("Tipo Irregularidade").Bold();
                                header.Cell().Text("Detalhes").Bold();
                            });
                            foreach (var r in data.IrregularityReportData)
                            {
                                table.Cell().Text(r.Data.ToString("dd/MM/yyyy"));
                                table.Cell().Text(r.EmployeeName);
                                table.Cell().Text(r.TipoIrregularidade);
                                table.Cell().Text(r.Detalhes);
                            }
                        }
                        else if (type == "breaks")
                        {
                            table.ColumnsDefinition(columns => {
                                columns.RelativeColumn();
                                columns.RelativeColumn(2);
                                columns.RelativeColumn();
                                columns.RelativeColumn();
                                columns.RelativeColumn();
                            });
                            table.Header(header => {
                                header.Cell().Text("Data").Bold();
                                header.Cell().Text("Colaborador").Bold();
                                header.Cell().Text("Início").Bold();
                                header.Cell().Text("Fim").Bold();
                                header.Cell().Text("Tempo Total").Bold();
                            });
                            foreach (var r in data.BreakReportData)
                            {
                                table.Cell().Text(r.Data.ToString("dd/MM/yyyy"));
                                table.Cell().Text(r.EmployeeName);
                                table.Cell().Text(r.InicioPausa);
                                table.Cell().Text(r.FimPausa);
                                table.Cell().Text(r.TempoTotalPausa);
                            }
                        }
                    });

                    page.Footer().AlignCenter().Text(x => {
                        x.Span("Gerado em ");
                        x.Span(DateTime.Now.ToString("dd/MM/yyyy HH:mm"));
                    });
                });
            }).GeneratePdf();

            return File(pdfBytes, "application/pdf", $"{fileName}.pdf");
        }

        // --- DROPDOWNS ---
        private async Task PopulateDropdowns(ReportFilterViewModel model, bool isAdmin, int? managerOrgId)
        {
            int? activeOrgId = isAdmin ? model.SelectedOrganizationId : managerOrgId;

            // 1. ORGANIZAÇÕES
            var orgsQuery = _context.Organizations.AsNoTracking();
            if (!isAdmin && managerOrgId.HasValue)
                orgsQuery = orgsQuery.Where(x => x.Id == managerOrgId.Value);

            var organizations = await orgsQuery.ToListAsync();
            model.Organizations = organizations
                .Select(o => new SelectListItem
                {
                    Value = o.Id.ToString(),
                    Text = o.Name,
                    Selected = model.SelectedOrganizationId == o.Id
                }).ToList();

            // 2. DEPARTAMENTOS (Corrigido: Vai direto à tabela de Departamentos)
            model.Departments = new List<SelectListItem>();
            if (activeOrgId.HasValue && activeOrgId.Value > 0)
            {
                // NOTA: Se usares Soft Delete / Multi-tenancy, avalia se deves remover o IgnoreQueryFilters() abaixo
                var departments = await _context.Departments
                    .IgnoreQueryFilters()
                    .AsNoTracking()
                    .Where(d => d.OrganizationId == activeOrgId.Value)
                    .OrderBy(d => d.Name)
                    .ToListAsync();

                model.Departments = departments
                    .Select(d => new SelectListItem
                    {
                        Value = d.Id.ToString(),
                        Text = d.Name,
                        Selected = model.SelectedDepartmentId == d.Id
                    }).ToList();
            }

            // 3. OBRAS / LOCAIS
            model.WorkLocations = new List<SelectListItem>();
            if (activeOrgId.HasValue && activeOrgId.Value > 0)
            {
                var workLocations = await _context.WorkLocations
                    .IgnoreQueryFilters()
                    .AsNoTracking()
                    .Where(w => w.OrganizationId == activeOrgId.Value)
                    .OrderBy(w => w.Name)
                    .ToListAsync();

                model.WorkLocations = workLocations
                    .Select(w => new SelectListItem
                    {
                        Value = w.Id.ToString(),
                        Text = w.Name,
                        Selected = model.SelectedWorkLocationId == w.Id
                    }).ToList();
            }

            // 4. COLABORADORES (Corrigido: Filtro de Role feito diretamente na Base de Dados via LINQ)
            model.Employees = new List<SelectListItem>();
            if (activeOrgId.HasValue && activeOrgId.Value > 0)
            {
                // Procura o ID da Role "Employee" de forma limpa
                var employeeRoleId = await _context.Roles
                    .Where(r => r.Name == "Employee")
                    .Select(r => r.Id)
                    .FirstOrDefaultAsync();

                if (!string.IsNullOrEmpty(employeeRoleId))
                {
                    // Cria uma subquery para obter os UserIds que pertencem à Role (executada na BD)
                    var employeeUserIdsQuery = _context.UserRoles
                        .Where(ur => ur.RoleId == employeeRoleId)
                        .Select(ur => ur.UserId);

                    var empQuery = _context.Employees
                        .IgnoreQueryFilters()
                        .AsNoTracking()
                        .Where(e => e.OrganizationId == activeOrgId.Value && employeeUserIdsQuery.Contains(e.UserId!));

                    if (model.SelectedDepartmentId.HasValue && model.SelectedDepartmentId.Value > 0)
                        empQuery = empQuery.Where(e => e.DepartmentId == model.SelectedDepartmentId.Value);

                    if (model.SelectedWorkLocationId.HasValue && model.SelectedWorkLocationId.Value > 0)
                    {
                        var employeeIdsInLocation = _context.EmployeeWorkLocations
                            .IgnoreQueryFilters()
                            .Where(x => x.WorkLocationId == model.SelectedWorkLocationId.Value)
                            .Select(x => x.EmployeeId);

                        empQuery = empQuery.Where(e => employeeIdsInLocation.Contains(e.Id));
                    }

                    var employees = await empQuery
                        .Select(e => new { e.Id, e.FullName, e.EmployeeNumber })
                        .OrderBy(e => e.FullName)
                        .ToListAsync();

                    model.Employees = employees
                        .Select(e => new SelectListItem
                        {
                            Value = e.Id.ToString(),
                            Text = string.IsNullOrEmpty(e.EmployeeNumber) ? e.FullName : $"{e.EmployeeNumber} - {e.FullName}",
                            Selected = model.SelectedEmployeeId == e.Id
                        }).ToList();
                }
            }
        }

        // --- RANGE DE DATAS ---
        private IEnumerable<DateTime> GetDateRange(DateTime start, DateTime end)
        {
            for (var day = start.Date; day <= end.Date; day = day.AddDays(1))
                yield return day;
        }
    }
}
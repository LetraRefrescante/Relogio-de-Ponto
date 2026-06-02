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
        private readonly UserManager<IdentityUser> _userManager;
        private readonly TimeBankCalculator _calculator;

        public ReportsController(
            ApplicationDbContext context,
            UserManager<IdentityUser> userManager,
            TimeBankCalculator calculator)
        {
            _context = context;
            _userManager = userManager;
            _calculator = calculator;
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

            // Normalização das Datas Padrão (Evita problemas com horas e minutos do DateTime.Now)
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
                // Se o departamento selecionado não pertence à organização ativa, faz Reset
                if (model.SelectedDepartmentId.HasValue)
                {
                    var deptValido = await _context.Employees
                        .IgnoreQueryFilters()
                        .AnyAsync(e => e.OrganizationId == activeOrgId.Value && e.DepartmentId == model.SelectedDepartmentId.Value);

                    if (!deptValido) model.SelectedDepartmentId = null;
                }

                // Se o colaborador selecionado não pertence à organização ativa, faz Reset
                if (model.SelectedEmployeeId.HasValue)
                {
                    var empValido = await _context.Employees
                        .AnyAsync(e => e.OrganizationId == activeOrgId.Value && e.Id == model.SelectedEmployeeId.Value);

                    if (!empValido) model.SelectedEmployeeId = null;
                }
            }

            // Se o departamento mudou, garante que o colaborador ainda pertence a esse departamento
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

            string fileName =
                $"Relatorio_{reportType}_{DateTime.Now:yyyyMMdd_HHmm}";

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
                ViewBag.Warning =
                    "O seu utilizador não está associado a nenhuma ficha de colaborador.";

                return View("~/Views/Reports/MyReports.cshtml", model);
            }

            if (model.StartDate == DateTime.MinValue)
                model.StartDate =
                    new DateTime(DateTime.Now.Year, DateTime.Now.Month, 1);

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

            string fileName =
                $"MeuRelatorio_{reportType}_{DateTime.Now:yyyyMMdd_HHmm}";

            return format.ToLower() switch
            {
                "csv" => ExportToCsv(model, reportType, fileName),

                "excel" => ExportToExcel(model, reportType, fileName),

                "pdf" => ExportToPdf(model, reportType, fileName),

                _ => BadRequest("Formato inválido.")
            };
        }

        // --- PROCESSAMENTO CENTRAL ---
        private async Task<ReportFilterViewModel> ProcessarDadosRelatorio(
        ReportFilterViewModel model,
        string reportType,
        bool isAdmin,
        int? managerOrgId)
        {
            // ==========================================
            // 1. FILTRAGEM BASE DE COLABORADORES
            // ==========================================
            var empQuery = _context.Employees
                .Include(e => e.Department)
                .IgnoreQueryFilters()
                .AsNoTracking()
                .Where(e => e.UserId != null);

            // Determinar o ID da Organização ativa para blindar a pesquisa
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

            // Filtro por Departamento (Garante que pertence à organização ativa se houver)
            if (model.SelectedDepartmentId.HasValue)
            {
                empQuery = empQuery.Where(e => e.DepartmentId == model.SelectedDepartmentId.Value);
            }

            // Filtro por Colaborador específico
            if (model.SelectedEmployeeId.HasValue)
            {
                empQuery = empQuery.Where(e => e.Id == model.SelectedEmployeeId.Value);
            }

            // Filtro por Obra/Local (Apenas se NÃO tiver selecionado um colaborador específico diretamente)
            if (model.SelectedWorkLocationId.HasValue && model.SelectedWorkLocationId.Value > 0 && !model.SelectedEmployeeId.HasValue)
            {
                var employeeIdsInLocation = await _context.EmployeeWorkLocations
                    .IgnoreQueryFilters()
                    .Where(x => x.WorkLocationId == model.SelectedWorkLocationId.Value)
                    .Select(x => x.EmployeeId)
                    .ToListAsync();

                empQuery = empQuery.Where(e => employeeIdsInLocation.Contains(e.Id));
            }

            var employees = await empQuery.ToListAsync();
            var employeeIds = employees.Select(e => e.Id).ToList();

            // ==========================================
            // 2. BUSCA DE DADOS (Listas completas)
            // ==========================================
            var todosCalendarios = await _context.EmployeeCalendars
                .AsNoTracking()
                .Where(c => c.Date >= model.StartDate && c.Date <= model.EndDate && employeeIds.Contains(c.EmployeeId))
                .ToListAsync();

            var entriesQuery = _context.TimeClockEntries
                .IgnoreQueryFilters()
                .AsNoTracking()
                .Where(t => employeeIds.Contains(t.EmployeeId) &&
                            t.EntryDateTime >= model.StartDate.Date &&
                            t.EntryDateTime < model.EndDate.Date.AddDays(1));


            if (model.SelectedWorkLocationId.HasValue && model.SelectedWorkLocationId.Value > 0)
            {
                entriesQuery = entriesQuery.Where(t => t.WorkLocationId == model.SelectedWorkLocationId.Value);
            }

            var allEntries = await entriesQuery.ToListAsync();

            if (model.SelectedWorkLocationId.HasValue && model.SelectedWorkLocationId.Value > 0)
            {
                var empsComPicagemNaObra = allEntries.Select(x => x.EmployeeId).Distinct().ToList();
                if (empsComPicagemNaObra.Any())
                {
                    employees = employees.Where(e => empsComPicagemNaObra.Contains(e.Id)).ToList();
                    employeeIds = employees.Select(e => e.Id).ToList();
                }
            }

            var allAnomalies = await _context.Anomalies
                .IgnoreQueryFilters()
                .AsNoTracking()
                .Where(a => a.StartDate.Date <= model.EndDate.Date &&
                            a.EndDate.Date >= model.StartDate.Date &&
                            employeeIds.Contains(a.EmployeeId ?? 0))
                .ToListAsync();

            var locations = await _context.WorkLocations.IgnoreQueryFilters().AsNoTracking().ToListAsync();
            var portugalCalendar = new PortugalPublicHoliday();

            // 3. OTIMIZAÇÃO: Criação de Lookups (Performance O(1))
            var entriesByEmpDate = allEntries.ToLookup(e => new { e.EmployeeId, Date = e.EntryDateTime.ToLocalTime().Date });
            var entriesByEmp = allEntries.ToLookup(e => e.EmployeeId);
            var anomaliesByEmp = allAnomalies.ToLookup(a => a.EmployeeId);
            var calendarsByEmpDate = todosCalendarios.ToLookup(c => new { c.EmployeeId, c.Date.Date });
            var calendarsByEmp = todosCalendarios.ToLookup(c => c.EmployeeId);

            // Inicialização do Modelo
            model.DailyReportData = new List<DailyReportRow>();
            model.MonthlyReportData = new List<MonthlyReportSummary>();
            model.BreakReportData = new List<BreakReportRow>();
            model.IrregularityReportData = new List<IrregularityReportRow>();

            // =========================================================================
            // LOOPS DE PROCESSAMENTO
            // =========================================================================

            // --- DIÁRIOS / HORAS / LOCAL ---
            if (reportType == "daily" || reportType == "hours" || reportType == "worklocation")
            {
                foreach (var date in GetDateRange(model.StartDate, model.EndDate))
                {
                    foreach (var emp in employees)
                    {
                        var entriesDay = entriesByEmpDate[new { EmployeeId = emp.Id, Date = date.Date }].OrderBy(p => p.EntryDateTime).ToList();
                        var anomalyDay = anomaliesByEmp[emp.Id].FirstOrDefault(a => date.Date >= a.StartDate.Date && date.Date <= a.EndDate.Date);
                        var calendariosDoDia = calendarsByEmpDate[new { EmployeeId = emp.Id, Date = date.Date }].ToList();

                        var (saldo, trabalhado) = _calculator.CalcularEmMemoria(entriesDay, anomalyDay != null ? new List<Anomalies> { anomalyDay } : new List<Anomalies>(), calendariosDoDia, date, date);

                        var locationId = entriesDay.FirstOrDefault()?.WorkLocationId;
                        var locationName = locations.FirstOrDefault(l => l.Id == locationId)?.Name ?? "Geral";

                        if (reportType == "hours" && !entriesDay.Any() && anomalyDay == null) continue;

                        model.DailyReportData.Add(new DailyReportRow
                        {
                            Data = date,
                            EmployeeNumber = emp.EmployeeNumber ?? "N/A",
                            EmployeeName = emp.FullName,
                            DepartmentName = emp.Department?.Name ?? "Sem Departamento",
                            WorkLocationName = locationName,
                            PrimeiraEntrada = entriesDay.FirstOrDefault(p => p.EntryType == EntryType.ClockIn)?.EntryDateTime.ToLocalTime().ToString("HH:mm") ?? "--:--",
                            UltimaSaida = entriesDay.LastOrDefault(p => p.EntryType == EntryType.ClockOut)?.EntryDateTime.ToLocalTime().ToString("HH:mm") ?? "--:--",
                            HorasTrabalhadas = $"{(int)trabalhado.TotalHours:00}:{trabalhado.Minutes:D2}",
                            SaldoDoDia = $"{(saldo < TimeSpan.Zero ? "-" : "+")}{(int)Math.Abs(saldo.TotalHours):00}:{Math.Abs(saldo.Minutes):D2}",
                            IsNegative = saldo < TimeSpan.Zero,
                            Ocorrencia = anomalyDay != null ? anomalyDay.Type.ToString() :
                                         (date.DayOfWeek == DayOfWeek.Saturday || date.DayOfWeek == DayOfWeek.Sunday) ? "Fim de Semana" :
                                         portugalCalendar.IsPublicHoliday(date) ? "Feriado" :
                                         (calendariosDoDia.FirstOrDefault()?.Period.ToString().ToLower().Contains("feria") ?? false) ? "Férias" :
                                         (calendariosDoDia.FirstOrDefault()?.Period.ToString().ToLower().Contains("folga") ?? false) ? "Folga" :
                                         !entriesDay.Any() ? "Falta Injustificada" : "Normal"
                        });
                    }
                }
                if (reportType == "worklocation") model.DailyReportData = model.DailyReportData.OrderBy(x => x.WorkLocationName).ThenBy(x => x.Data).ToList();
            }

            // --- MENSAL ---
            else if (reportType == "monthly")
            {
                foreach (var emp in employees)
                {
                    var empEntries = entriesByEmp[emp.Id].ToList();
                    var empAnomalies = anomaliesByEmp[emp.Id].ToList();
                    var calendariosDoEmp = calendarsByEmp[emp.Id].ToList();

                    var (saldo, trabalhado) = _calculator.CalcularEmMemoria(empEntries, empAnomalies, calendariosDoEmp, model.StartDate, model.EndDate);

                    model.MonthlyReportData.Add(new MonthlyReportSummary
                    {
                        EmployeeNumber = emp.EmployeeNumber ?? "N/A",
                        EmployeeName = emp.FullName,
                        DepartmentName = emp.Department?.Name ?? "Sem Departamento",
                        DiasTrabalhados = empEntries.Select(x => x.EntryDateTime.ToLocalTime().Date).Distinct().Count(),
                        DiasAusente = empAnomalies.Count,
                        TotalHorasTrabalhadas = $"{(int)trabalhado.TotalHours:00}:{trabalhado.Minutes:D2}",
                        SaldoAcumulado = $"{(saldo < TimeSpan.Zero ? "-" : "+")}{(int)Math.Abs(saldo.TotalHours):00}:{Math.Abs(saldo.Minutes):D2}",
                        IsNegative = saldo < TimeSpan.Zero
                    });
                }
            }

            // --- PAUSAS ---
            else if (reportType == "breaks")
            {
                foreach (var date in GetDateRange(model.StartDate, model.EndDate))
                {
                    foreach (var emp in employees)
                    {
                        var entriesDay = entriesByEmpDate[new { EmployeeId = emp.Id, Date = date.Date }].OrderBy(p => p.EntryDateTime).ToList();
                        for (int i = 0; i < entriesDay.Count - 1; i++)
                        {
                            if (entriesDay[i].EntryType == EntryType.StartBreak && entriesDay[i + 1].EntryType == EntryType.EndBreak)
                            {
                                var tempo = entriesDay[i + 1].EntryDateTime - entriesDay[i].EntryDateTime;
                                model.BreakReportData.Add(new BreakReportRow { Data = date, EmployeeName = emp.FullName, InicioPausa = entriesDay[i].EntryDateTime.ToLocalTime().ToString("HH:mm"), FimPausa = entriesDay[i + 1].EntryDateTime.ToLocalTime().ToString("HH:mm"), TempoTotalPausa = $"{(int)tempo.TotalHours:00}:{tempo.Minutes:D2}" });
                            }
                        }
                    }
                }
            }

            // --- IRREGULARIDADES ---
            else if (reportType == "irregularities")
            {
                foreach (var date in GetDateRange(model.StartDate, model.EndDate))
                {
                    foreach (var emp in employees)
                    {
                        var entriesDay = entriesByEmpDate[new { EmployeeId = emp.Id, Date = date.Date }].ToList();
                        var anomalyDay = anomaliesByEmp[emp.Id].FirstOrDefault(a => date.Date >= a.StartDate.Date && date.Date <= a.EndDate.Date);

                        if (entriesDay.Count % 2 != 0)
                            model.IrregularityReportData.Add(new IrregularityReportRow { Data = date, EmployeeName = emp.FullName, TipoIrregularidade = "Falta de Marcação", Detalhes = $"Foram detetadas {entriesDay.Count} marcações." });

                        if (!entriesDay.Any() && anomalyDay == null && date.DayOfWeek != DayOfWeek.Saturday && date.DayOfWeek != DayOfWeek.Sunday && !portugalCalendar.IsPublicHoliday(date))
                            model.IrregularityReportData.Add(new IrregularityReportRow { Data = date, EmployeeName = emp.FullName, TipoIrregularidade = "Falta Injustificada", Detalhes = "Nenhuma marcação ou anomalia registada." });
                    }
                }
            }

            return model;
        }

        // --- EXPORTAR PARA CSV ---

        private IActionResult ExportToCsv(
            ReportFilterViewModel data,
            string type,
            string fileName)
        {
            var builder = new StringBuilder();

            builder.AppendLine("sep=;");

            if (type == "daily" ||
                type == "hours" ||
                type == "worklocation")
            {
                builder.AppendLine(
                    "Data;Nº Mec.;Colaborador;Departamento;Local;Entrada;Saída;Horas;Saldo;Ocorrência");

                foreach (var row in data.DailyReportData)
                {
                    builder.AppendLine(
                        $"{row.Data:dd/MM/yyyy};{row.EmployeeNumber};{row.EmployeeName};{row.DepartmentName};{row.WorkLocationName};{row.PrimeiraEntrada};{row.UltimaSaida};{row.HorasTrabalhadas};{row.SaldoDoDia};{row.Ocorrencia}");
                }
            }

            return File(
                Encoding.UTF8.GetBytes(builder.ToString()),
                "text/csv",
                $"{fileName}.csv");
        }

        // --- EXPORTAR PARA EXCEL ---

        private IActionResult ExportToExcel(
            ReportFilterViewModel data,
            string type,
            string fileName)
        {
            using var workbook = new XLWorkbook();

            var ws = workbook.Worksheets.Add("Relatório");

            int row = 1;

            if (type == "daily" ||
                type == "hours" ||
                type == "worklocation")
            {
                var headers = new[]
                {
                    "Data",
                    "Nº Mec.",
                    "Colaborador",
                    "Departamento",
                    "Local",
                    "Entrada",
                    "Saída",
                    "Horas",
                    "Saldo",
                    "Ocorrência"
                };

                for (int i = 0; i < headers.Length; i++)
                {
                    ws.Cell(row, i + 1).Value = headers[i];
                }

                row++;

                foreach (var r in data.DailyReportData)
                {
                    ws.Cell(row, 1).Value =
                        r.Data.ToString("dd/MM/yyyy");

                    ws.Cell(row, 2).Value = r.EmployeeNumber;
                    ws.Cell(row, 3).Value = r.EmployeeName;
                    ws.Cell(row, 4).Value = r.DepartmentName;
                    ws.Cell(row, 5).Value = r.WorkLocationName;
                    ws.Cell(row, 6).Value = r.PrimeiraEntrada;
                    ws.Cell(row, 7).Value = r.UltimaSaida;
                    ws.Cell(row, 8).Value = r.HorasTrabalhadas;
                    ws.Cell(row, 9).Value = r.SaldoDoDia;
                    ws.Cell(row, 10).Value = r.Ocorrencia;

                    ws.Cell(row, 9)
                        .Style
                        .Font
                        .FontColor =
                        r.IsNegative
                            ? XLColor.Red
                            : XLColor.DarkGreen;

                    row++;
                }
            }

            var headerRow = ws.Row(1);

            headerRow.Style.Font.Bold = true;
            headerRow.Style.Font.FontColor = XLColor.White;
            headerRow.Style.Fill.BackgroundColor = XLColor.DarkBlue;
            headerRow.Style.Alignment.Horizontal =
                XLAlignmentHorizontalValues.Center;

            ws.Columns().AdjustToContents();

            using var stream = new MemoryStream();

            workbook.SaveAs(stream);

            return File(
                stream.ToArray(),
                "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
                $"{fileName}.xlsx");
        }

        // --- EXPORTAR PARA PDF ---

        private IActionResult ExportToPdf(
            ReportFilterViewModel data,
            string type,
            string fileName)
        {
            QuestPDF.Settings.License =
                LicenseType.Community;

            var pdfBytes = Document.Create(container =>
            {
                container.Page(page =>
                {
                    page.Size(PageSizes.A4.Landscape());
                    page.Margin(20);

                    page.Header()
                        .Text("Central de Relatórios")
                        .SemiBold()
                        .FontSize(18)
                        .FontColor(Colors.Blue.Darken2);

                    page.Content().Table(table =>
                    {
                        table.ColumnsDefinition(columns =>
                        {
                            columns.RelativeColumn();
                            columns.RelativeColumn();
                            columns.RelativeColumn(2);
                            columns.RelativeColumn();
                            columns.RelativeColumn();
                            columns.RelativeColumn();
                            columns.RelativeColumn();
                            columns.RelativeColumn();
                        });

                        table.Header(header =>
                        {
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
                            table.Cell()
                                .Text(r.Data.ToString("dd/MM/yyyy"));

                            table.Cell().Text(r.EmployeeNumber);
                            table.Cell().Text(r.EmployeeName);
                            table.Cell().Text(r.DepartmentName);
                            table.Cell().Text(r.PrimeiraEntrada);
                            table.Cell().Text(r.UltimaSaida);
                            table.Cell().Text(r.HorasTrabalhadas);

                            table.Cell()
                                .Text(r.SaldoDoDia)
                                .FontColor(
                                    r.IsNegative
                                        ? Colors.Red.Medium
                                        : Colors.Green.Medium);
                        }
                    });

                    page.Footer()
                        .AlignCenter()
                        .Text(x =>
                        {
                            x.Span("Gerado em ");
                            x.Span(
                                DateTime.Now.ToString(
                                    "dd/MM/yyyy HH:mm"));
                        });
                });
            }).GeneratePdf();

            return File(
                pdfBytes,
                "application/pdf",
                $"{fileName}.pdf");
        }

        // --- DROPDOWNS ---
        private async Task PopulateDropdowns(ReportFilterViewModel model, bool isAdmin, int? managerOrgId)
        {
            // Determinar a Organização Ativa (Admin vê tudo, Manager vê apenas a sua)
            int? activeOrgId = isAdmin ? model.SelectedOrganizationId : managerOrgId;

            // 1. POPULAR ORGANIZAÇÕES
            var orgsQuery = _context.Organizations.AsNoTracking();
            if (!isAdmin && managerOrgId.HasValue)
            {
                orgsQuery = orgsQuery.Where(x => x.Id == managerOrgId.Value);
            }
            var organizations = await orgsQuery.ToListAsync();

            model.Organizations = organizations
                .Select(o => new SelectListItem
                {
                    Value = o.Id.ToString(),
                    Text = o.Name,
                    Selected = model.SelectedOrganizationId == o.Id
                }).ToList();

            // 2. POPULAR DEPARTAMENTOS 
            // Inicializamos vazio para garantir que, se não houver org, o select não contenha dados misturados
            model.Departments = new List<SelectListItem>();

            // SÓ populamos se tivermos uma organização válida selecionada
            if (activeOrgId.HasValue && activeOrgId.Value > 0)
            {
                var deptQuery = _context.Employees
                    .IgnoreQueryFilters()
                    .AsNoTracking()
                    .Where(e => e.OrganizationId == activeOrgId.Value && e.DepartmentId.HasValue)
                    .Select(e => new { e.DepartmentId, e.Department!.Name })
                    .Distinct();

                var departments = await deptQuery.ToListAsync();

                model.Departments = departments
                    .Select(d => new SelectListItem
                    {
                        Value = d.DepartmentId.ToString(),
                        Text = d.Name,
                        Selected = model.SelectedDepartmentId == d.DepartmentId
                    }).ToList();
            }

            // 3. POPULAR OBRAS / LOCAIS
            // Tal como nos departamentos, começa vazio e só carrega os da organização ativa
            model.WorkLocations = new List<SelectListItem>();

            if (activeOrgId.HasValue && activeOrgId.Value > 0)
            {
                var wlQuery = _context.WorkLocations
                    .IgnoreQueryFilters()
                    .AsNoTracking()
                    .Where(w => w.OrganizationId == activeOrgId.Value);

                var workLocations = await wlQuery.ToListAsync();

                model.WorkLocations = workLocations
                    .Select(w => new SelectListItem
                    {
                        Value = w.Id.ToString(),
                        Text = w.Name,
                        Selected = model.SelectedWorkLocationId == w.Id
                    }).ToList();
            }

            // 4. POPULAR COLABORADORES
            model.Employees = new List<SelectListItem>();

            if (activeOrgId.HasValue && activeOrgId.Value > 0)
            {
                // 1. Obter todos os IDs de utilizadores que têm a role "Employee"
                var employeeUserIds = await _userManager.GetUsersInRoleAsync("Employee");
                var employeeUserIdsList = employeeUserIds.Select(u => u.Id).ToList();

                // 2. Iniciar a consulta aos Empregados
                var empQuery = _context.Employees
                    .IgnoreQueryFilters()
                    .AsNoTracking()
                    .Where(e => e.OrganizationId == activeOrgId.Value)
                    .Where(e => employeeUserIdsList.Contains(e.UserId!));

                // CASCATA 1: Filtro de Departamento
                if (model.SelectedDepartmentId.HasValue && model.SelectedDepartmentId.Value > 0)
                {
                    empQuery = empQuery.Where(e => e.DepartmentId == model.SelectedDepartmentId.Value);
                }

                // CASCATA 2: Filtro de Obra/Local
                if (model.SelectedWorkLocationId.HasValue && model.SelectedWorkLocationId.Value > 0)
                {
                    var employeeIdsInLocation = await _context.EmployeeWorkLocations
                        .IgnoreQueryFilters()
                        .Where(x => x.WorkLocationId == model.SelectedWorkLocationId.Value)
                        .Select(x => x.EmployeeId)
                        .ToListAsync();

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

        // --- RANGE DE DATAS ---
        private IEnumerable<DateTime> GetDateRange(
            DateTime start,
            DateTime end)
        {
            for (var day = start.Date;
                 day <= end.Date;
                 day = day.AddDays(1))
            {
                yield return day;
            }
        }
    }
}
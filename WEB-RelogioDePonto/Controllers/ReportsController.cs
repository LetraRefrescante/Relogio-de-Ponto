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
        public async Task<IActionResult> Index(
            ReportFilterViewModel model,
            string? reportType)
        {
            bool isAdmin = User.IsInRole("Admin");

            int? managerOrgId = !isAdmin
                ? await GetLoggedUserOrganizationId()
                : null;

            if (!isAdmin && managerOrgId == null)
            {
                ViewBag.Warning =
                    "A sua conta de gestor não está associada a nenhuma organização.";

                return View("~/Views/Reports/Index.cshtml", model);
            }

            if (model.StartDate == DateTime.MinValue)
                model.StartDate =
                    new DateTime(DateTime.Now.Year, DateTime.Now.Month, 1);

            if (model.EndDate == DateTime.MinValue)
                model.EndDate = DateTime.Now;

            if (!isAdmin)
                model.SelectedOrganizationId = managerOrgId;

            if (!string.IsNullOrWhiteSpace(reportType))
            {
                model = await ProcessarDadosRelatorio(
                    model,
                    reportType,
                    isAdmin,
                    managerOrgId);

                ViewBag.ActiveReport = reportType;
            }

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
            var empQuery = _context.Employees
                .Include(e => e.Department)
                .IgnoreQueryFilters()
                .AsNoTracking()
                .Where(e => e.UserId != null);

            if (!isAdmin)
            {
                empQuery = empQuery
                    .Where(e => e.OrganizationId == managerOrgId!.Value);
            }
            else if (model.SelectedOrganizationId.HasValue)
            {
                empQuery = empQuery
                    .Where(e =>
                        e.OrganizationId ==
                        model.SelectedOrganizationId.Value);
            }

            if (model.SelectedDepartmentId.HasValue)
            {
                empQuery = empQuery
                    .Where(e =>
                        e.DepartmentId ==
                        model.SelectedDepartmentId.Value);
            }

            if (model.SelectedEmployeeId.HasValue)
            {
                empQuery = empQuery
                    .Where(e =>
                        e.Id ==
                        model.SelectedEmployeeId.Value);
            }

            if (model.SelectedWorkLocationId.HasValue &&
                model.SelectedWorkLocationId.Value > 0)
            {
                var employeeIdsInLocation =
                    await _context.EmployeeWorkLocations
                        .IgnoreQueryFilters()
                        .Where(x =>
                            x.WorkLocationId ==
                            model.SelectedWorkLocationId.Value)
                        .Select(x => x.EmployeeId)
                        .ToListAsync();

                empQuery = empQuery
                    .Where(e => employeeIdsInLocation.Contains(e.Id));
            }

            var employees = await empQuery.ToListAsync();

            var employeeIds = employees.Select(e => e.Id).ToList();

            var allEntries = await _context.TimeClockEntries
                .IgnoreQueryFilters()
                .AsNoTracking()
                .Where(t =>
                    employeeIds.Contains(t.EmployeeId) &&
                    t.EntryDateTime >= model.StartDate &&
                    t.EntryDateTime < model.EndDate.AddDays(1))
                .ToListAsync();

            var allAnomalies = await _context.Anomalies
                .IgnoreQueryFilters()
                .AsNoTracking()
                .Where(a =>
                    a.StartDate.Date <= model.EndDate.Date &&
                    a.EndDate.Date >= model.StartDate.Date &&
                    employeeIds.Contains(a.EmployeeId ?? 0))
                .ToListAsync();

            var locations = await _context.WorkLocations
                .IgnoreQueryFilters()
                .AsNoTracking()
                .ToListAsync();

            var portugalCalendar = new PortugalPublicHoliday();

            model.DailyReportData = new();
            model.MonthlyReportData = new();
            model.BreakReportData = new();
            model.IrregularityReportData = new();

            // --- DATA PARA RELATÓRIOS DIÁRIOS, HORAS E POR LOCAL DE TRABALHO ---

            if (reportType == "daily" ||
                reportType == "hours" ||
                reportType == "worklocation")
            {
                foreach (var date in GetDateRange(
                    model.StartDate,
                    model.EndDate))
                {
                    foreach (var emp in employees)
                    {
                        var entriesDay = allEntries
                            .Where(p =>
                                p.EmployeeId == emp.Id &&
                                p.EntryDateTime
                                    .ToLocalTime()
                                    .Date == date.Date)
                            .OrderBy(p => p.EntryDateTime)
                            .ToList();

                        var anomalyDay = allAnomalies
                            .FirstOrDefault(a =>
                                a.EmployeeId == emp.Id &&
                                date.Date >= a.StartDate.Date &&
                                date.Date <= a.EndDate.Date);

                        var anomalyList = anomalyDay != null
                            ? new List<Anomalies> { anomalyDay }
                            : new List<Anomalies>();

                        var (saldo, trabalhado) =
                            _calculator.CalcularEmMemoria(
                                entriesDay,
                                anomalyList,
                                date,
                                date);

                        var firstIn = entriesDay
                            .FirstOrDefault(p =>
                                p.EntryType == EntryType.ClockIn);

                        var lastOut = entriesDay
                            .LastOrDefault(p =>
                                p.EntryType == EntryType.ClockOut);

                        var locationId =
                            entriesDay.FirstOrDefault()?.WorkLocationId;

                        var locationName =
                            locations.FirstOrDefault(l => l.Id == locationId)
                                ?.Name ?? "Geral";

                        string ocorrencia =
                            anomalyDay != null
                                ? anomalyDay.Type.ToString()
                                : (date.DayOfWeek == DayOfWeek.Saturday ||
                                   date.DayOfWeek == DayOfWeek.Sunday)
                                    ? "Fim de Semana"
                                    : portugalCalendar.IsPublicHoliday(date)
                                        ? "Feriado"
                                        : !entriesDay.Any()
                                            ? "Falta Injustificada"
                                            : "Normal";

                        if (reportType == "hours" &&
                            !entriesDay.Any() &&
                            anomalyDay == null)
                        {
                            continue;
                        }

                        model.DailyReportData.Add(new DailyReportRow
                        {
                            Data = date,
                            EmployeeNumber =
                                emp.EmployeeNumber ?? "N/A",

                            EmployeeName = emp.FullName,

                            DepartmentName =
                                emp.Department?.Name ?? "Sem Departamento",

                            WorkLocationName = locationName,

                            PrimeiraEntrada =
                                firstIn != null
                                    ? firstIn.EntryDateTime
                                        .ToLocalTime()
                                        .ToString("HH:mm")
                                    : "--:--",

                            UltimaSaida =
                                lastOut != null
                                    ? lastOut.EntryDateTime
                                        .ToLocalTime()
                                        .ToString("HH:mm")
                                    : "--:--",

                            HorasTrabalhadas =
                                $"{(int)trabalhado.TotalHours:00}:{trabalhado.Minutes:D2}",

                            SaldoDoDia =
                                $"{(saldo < TimeSpan.Zero ? "-" : "+")}{(int)Math.Abs(saldo.TotalHours):00}:{Math.Abs(saldo.Minutes):D2}",

                            IsNegative = saldo < TimeSpan.Zero,

                            Ocorrencia = ocorrencia
                        });
                    }
                }

                if (reportType == "worklocation")
                {
                    model.DailyReportData =
                        model.DailyReportData
                            .OrderBy(x => x.WorkLocationName)
                            .ThenBy(x => x.Data)
                            .ToList();
                }
            }

            // --- RELATÓRIO MENSAL ---

            else if (reportType == "monthly")
            {
                foreach (var emp in employees)
                {
                    var empEntries =
                        allEntries.Where(x => x.EmployeeId == emp.Id).ToList();

                    var empAnomalies =
                        allAnomalies.Where(x => x.EmployeeId == emp.Id).ToList();

                    var (saldo, trabalhado) =
                        _calculator.CalcularEmMemoria(
                            empEntries,
                            empAnomalies,
                            model.StartDate,
                            model.EndDate);

                    model.MonthlyReportData.Add(
                        new MonthlyReportSummary
                        {
                            EmployeeNumber =
                                emp.EmployeeNumber ?? "N/A",

                            EmployeeName = emp.FullName,

                            DepartmentName =
                                emp.Department?.Name ?? "Sem Departamento",

                            DiasTrabalhados =
                                empEntries
                                    .Select(x =>
                                        x.EntryDateTime.ToLocalTime().Date)
                                    .Distinct()
                                    .Count(),

                            DiasAusente = empAnomalies.Count,

                            TotalHorasTrabalhadas =
                                $"{(int)trabalhado.TotalHours:00}:{trabalhado.Minutes:D2}",

                            SaldoAcumulado =
                                $"{(saldo < TimeSpan.Zero ? "-" : "+")}{(int)Math.Abs(saldo.TotalHours):00}:{Math.Abs(saldo.Minutes):D2}",

                            IsNegative = saldo < TimeSpan.Zero
                        });
                }
            }

            // --- BREAKS ---

            else if (reportType == "breaks")
            {
                foreach (var date in GetDateRange(
                    model.StartDate,
                    model.EndDate))
                {
                    foreach (var emp in employees)
                    {
                        var entriesDay = allEntries
                            .Where(p =>
                                p.EmployeeId == emp.Id &&
                                p.EntryDateTime
                                    .ToLocalTime()
                                    .Date == date.Date)
                            .OrderBy(p => p.EntryDateTime)
                            .ToList();

                        for (int i = 0; i < entriesDay.Count - 1; i++)
                        {
                            if (entriesDay[i].EntryType ==
                                EntryType.StartBreak &&
                                entriesDay[i + 1].EntryType ==
                                EntryType.EndBreak)
                            {
                                var tempo =
                                    entriesDay[i + 1].EntryDateTime -
                                    entriesDay[i].EntryDateTime;

                                model.BreakReportData.Add(
                                    new BreakReportRow
                                    {
                                        Data = date,

                                        EmployeeName = emp.FullName,

                                        InicioPausa =
                                            entriesDay[i]
                                                .EntryDateTime
                                                .ToLocalTime()
                                                .ToString("HH:mm"),

                                        FimPausa =
                                            entriesDay[i + 1]
                                                .EntryDateTime
                                                .ToLocalTime()
                                                .ToString("HH:mm"),

                                        TempoTotalPausa =
                                            $"{(int)tempo.TotalHours:00}:{tempo.Minutes:D2}"
                                    });
                            }
                        }
                    }
                }
            }


            // ANOMALIAS E FALTAS

            else if (reportType == "irregularities")
            {
                foreach (var date in GetDateRange(
                    model.StartDate,
                    model.EndDate))
                {
                    foreach (var emp in employees)
                    {
                        var entriesDay = allEntries
                            .Where(p =>
                                p.EmployeeId == emp.Id &&
                                p.EntryDateTime
                                    .ToLocalTime()
                                    .Date == date.Date)
                            .OrderBy(p => p.EntryDateTime)
                            .ToList();

                        var anomalyDay = allAnomalies
                            .FirstOrDefault(a =>
                                a.EmployeeId == emp.Id &&
                                date.Date >= a.StartDate.Date &&
                                date.Date <= a.EndDate.Date);

                        if (entriesDay.Count % 2 != 0)
                        {
                            model.IrregularityReportData.Add(
                                new IrregularityReportRow
                                {
                                    Data = date,

                                    EmployeeName = emp.FullName,

                                    TipoIrregularidade =
                                        "Falta de Marcação",

                                    Detalhes =
                                        $"Foram detetadas {entriesDay.Count} marcações."
                                });
                        }

                        if (!entriesDay.Any() &&
                            anomalyDay == null &&
                            date.DayOfWeek != DayOfWeek.Saturday &&
                            date.DayOfWeek != DayOfWeek.Sunday &&
                            !portugalCalendar.IsPublicHoliday(date))
                        {
                            model.IrregularityReportData.Add(
                                new IrregularityReportRow
                                {
                                    Data = date,

                                    EmployeeName = emp.FullName,

                                    TipoIrregularidade =
                                        "Falta Injustificada",

                                    Detalhes =
                                        "Nenhuma marcação ou anomalia registada."
                                });
                        }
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

        private async Task PopulateDropdowns(
            ReportFilterViewModel model,
            bool isAdmin,
            int? managerOrgId)
        {
            var orgsQuery = _context.Organizations.AsNoTracking();

            if (!isAdmin)
            {
                orgsQuery =
                    orgsQuery.Where(x => x.Id == managerOrgId!.Value);
            }

            var organizations = await orgsQuery.ToListAsync();

            model.Organizations = organizations
                .Select(o => new SelectListItem
                {
                    Value = o.Id.ToString(),
                    Text = o.Name,
                    Selected =
                        model.SelectedOrganizationId == o.Id
                })
                .ToList();

            int? activeOrgId =
                isAdmin
                    ? model.SelectedOrganizationId
                    : managerOrgId;

            var deptQuery = _context.Employees
                .IgnoreQueryFilters()
                .AsNoTracking()
                .Where(e => e.DepartmentId.HasValue);

            if (activeOrgId.HasValue)
            {
                deptQuery =
                    deptQuery.Where(e =>
                        e.OrganizationId == activeOrgId.Value);
            }

            var departments = await deptQuery
                .Select(e => new
                {
                    e.DepartmentId,
                    e.Department!.Name
                })
                .Distinct()
                .ToListAsync();

            model.Departments = departments
                .Select(d => new SelectListItem
                {
                    Value = d.DepartmentId.ToString(),
                    Text = d.Name,
                    Selected =
                        model.SelectedDepartmentId ==
                        d.DepartmentId
                })
                .ToList();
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
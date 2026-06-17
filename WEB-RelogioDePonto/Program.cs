using System.Globalization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using WEB_RelogioDePonto.Data;
using WEB_RelogioDePonto.Services;
using QuestPDF;
using static QuestPDF.Settings;

var builder = WebApplication.CreateBuilder(args);
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection");

builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseSqlServer(connectionString));

builder.Services.AddDefaultIdentity<IdentityUser>(options => {
    options.SignIn.RequireConfirmedAccount = false;
    options.Password.RequireDigit = true;
    options.Password.RequiredLength = 6;
})
.AddRoles<IdentityRole>()
.AddEntityFrameworkStores<ApplicationDbContext>();

builder.Services.AddControllersWithViews()
    .AddMvcOptions(options =>
    {
        options.ModelBinderProviders.Insert(0, new InvariantDecimalModelBinderProvider());

        options.ModelBindingMessageProvider.SetValueMustNotBeNullAccessor(
            _ => "Este campo é de preenchimento obrigatório.");
        options.ModelBindingMessageProvider.SetAttemptedValueIsInvalidAccessor(
            (value, field) => $"O valor '{value}' não é válido.");
        options.ModelBindingMessageProvider.SetValueIsInvalidAccessor(
            value => $"O valor '{value}' é inválido.");
        options.ModelBindingMessageProvider.SetUnknownValueIsInvalidAccessor(
            _ => "O valor introduzido é inválido.");
        options.ModelBindingMessageProvider.SetValueMustBeANumberAccessor(
            field => "O campo deve ser um número válido.");
    });

builder.Services.AddRazorPages();

builder.Services.ConfigureApplicationCookie(options =>
{
    options.LoginPath = "/Identity/Account/Login";
    options.AccessDeniedPath = "/Identity/Account/AccessDenied";
});

builder.Services.AddHttpContextAccessor();

builder.Services.AddScoped<TimeBankCalculator>();
builder.Services.AddScoped<AttendanceComplianceService>();
builder.Services.AddScoped<TimeOffService>();
builder.Services.AddScoped<AnomalyScannerService>();
builder.Services.AddScoped<PushService>();
builder.Services.AddHostedService<PushReminderJob>();

License = QuestPDF.Infrastructure.LicenseType.Community;

var supportedCultures = new[] { "pt-PT" };
var localizationOptions = new RequestLocalizationOptions()
    .SetDefaultCulture(supportedCultures[0])
    .AddSupportedCultures(supportedCultures)
    .AddSupportedUICultures(supportedCultures);

localizationOptions.ApplyCurrentCultureToResponseHeaders = true;

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var services = scope.ServiceProvider;
    await SeedData.Initialize(services);
}

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseStaticFiles();

app.UseRequestLocalization(localizationOptions);

app.UseRouting();

app.UseAuthentication();
app.UseAuthorization();

app.MapRazorPages();
app.MapControllers();
app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

app.Run();
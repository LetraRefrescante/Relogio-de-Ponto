using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using WEB_RelogioDePonto.Data;

var builder = WebApplication.CreateBuilder(args);

// 1. Configurar a Base de Dados
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection");
builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseSqlServer(connectionString));

// 2. Configurar o Identity (Mantenha AddRoles para os perfis Admin/Manager funcionarem)
builder.Services.AddDefaultIdentity<IdentityUser>(options => {
    options.SignIn.RequireConfirmedAccount = false;
    options.Password.RequireDigit = true;
    options.Password.RequiredLength = 6;
})
.AddRoles<IdentityRole>()
.AddEntityFrameworkStores<ApplicationDbContext>();

// 3. Adicionar serviços de MVC e Razor Pages
builder.Services.AddControllersWithViews();
builder.Services.AddRazorPages();

// 4. Configuração de Cookies (Login/Acesso Negado)
builder.Services.ConfigureApplicationCookie(options =>
{
    options.LoginPath = "/Identity/Account/Login";
    options.AccessDeniedPath = "/Identity/Account/AccessDenied";
});

builder.Services.AddHttpContextAccessor();

var app = builder.Build();

// 5. Executar o SeedData (Criação de Roles e User Admin)
using (var scope = app.Services.CreateScope())
{
    var services = scope.ServiceProvider;
    await SeedData.Initialize(services);
}

// 6. Configuração do Pipeline de pedidos (Middleware)
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseStaticFiles();

app.UseRouting(); // ATENÇÃO: Routing deve vir antes de Auth

app.UseAuthentication();
app.UseAuthorization();

// 7. MAPEAMENTO DE ROTAS (A ordem importa aqui)
app.MapRazorPages();

// Isto permite que o ASP.NET use os atributos [HttpGet("...")] que colocamos nos Controllers
app.MapControllers();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

app.Run();
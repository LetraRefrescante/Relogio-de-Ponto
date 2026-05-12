using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using WEB_RelogioDePonto.Models;
using System.Security.Claims;
using Microsoft.AspNetCore.Identity; // Adicionado para IdentityUserToken

namespace WEB_RelogioDePonto.Data
{
    public class ApplicationDbContext : IdentityDbContext
    {
        private readonly int _userOrganizationId;
        private readonly bool _isAdmin;

        public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options, IHttpContextAccessor httpContextAccessor)
            : base(options)
        {
            var user = httpContextAccessor.HttpContext?.User;
            _isAdmin = user?.Identity?.IsAuthenticated == true && user.IsInRole("Admin");

            if (user?.Identity?.IsAuthenticated == true && !_isAdmin)
            {
                var userId = user.FindFirst(ClaimTypes.NameIdentifier)?.Value;
                if (!string.IsNullOrEmpty(userId))
                {
                    _userOrganizationId = this.Set<Employee>()
                        .IgnoreQueryFilters()
                        .AsNoTracking()
                        .Where(e => e.UserId == userId)
                        .Select(e => e.OrganizationId)
                        .FirstOrDefault();
                }
            }
        }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            modelBuilder.Entity<IdentityUserToken<string>>(entity => {
                entity.Property(m => m.Name).HasMaxLength(128);
                entity.Property(m => m.LoginProvider).HasMaxLength(128);
            });
            modelBuilder.Entity<IdentityUserLogin<string>>(entity => {
                entity.Property(m => m.LoginProvider).HasMaxLength(128);
                entity.Property(m => m.ProviderKey).HasMaxLength(128);
            });

            // FILTROS GLOBAIS
            modelBuilder.Entity<Employee>().HasQueryFilter(e => _isAdmin || e.OrganizationId == _userOrganizationId);
            modelBuilder.Entity<WorkLocation>().HasQueryFilter(w => _isAdmin || w.OrganizationId == _userOrganizationId);
            modelBuilder.Entity<TimeClockEntry>().HasQueryFilter(t => _isAdmin || t.OrganizationId == _userOrganizationId);
            modelBuilder.Entity<EmployeeWorkLocation>().HasQueryFilter(ew => _isAdmin || ew.OrganizationId == _userOrganizationId);

            // CONFIGURAÇÕES DE RELACIONAMENTOS
            modelBuilder.Entity<Employee>(entity => {
                entity.HasOne(e => e.Organization).WithMany().HasForeignKey(e => e.OrganizationId).OnDelete(DeleteBehavior.NoAction);
                entity.HasOne(e => e.User).WithMany().HasForeignKey(e => e.UserId).OnDelete(DeleteBehavior.NoAction);
            });

            modelBuilder.Entity<WorkLocation>(entity => {
                entity.HasOne(e => e.Organization).WithMany().HasForeignKey(e => e.OrganizationId).OnDelete(DeleteBehavior.NoAction);
            });

            modelBuilder.Entity<EmployeeWorkLocation>(entity => {
                entity.HasOne(e => e.Employee).WithMany().HasForeignKey(e => e.EmployeeId).OnDelete(DeleteBehavior.NoAction);
                entity.HasOne(e => e.WorkLocation).WithMany().HasForeignKey(e => e.WorkLocationId).OnDelete(DeleteBehavior.NoAction);

                // Força a propriedade OrganizationId
                entity.Property(e => e.OrganizationId).IsRequired();
            });

            modelBuilder.Entity<TimeClockEntry>(entity => {
                entity.HasOne(e => e.Organization).WithMany().HasForeignKey(e => e.OrganizationId).OnDelete(DeleteBehavior.NoAction);
                entity.HasOne(e => e.Employee).WithMany().HasForeignKey(e => e.EmployeeId).OnDelete(DeleteBehavior.NoAction);
                entity.HasOne(e => e.WorkLocation).WithMany().HasForeignKey(e => e.WorkLocationId).OnDelete(DeleteBehavior.NoAction);
                entity.HasOne(e => e.CreatedByUser).WithMany().HasForeignKey(e => e.CreatedByUserId).OnDelete(DeleteBehavior.NoAction);
            });
        }

        public DbSet<Organization> Organizations { get; set; }
        public DbSet<Employee> Employees { get; set; }
        public DbSet<WorkLocation> WorkLocations { get; set; }
        public DbSet<EmployeeWorkLocation> EmployeeWorkLocations { get; set; }
        public DbSet<TimeClockEntry> TimeClockEntries { get; set; }
    }
}
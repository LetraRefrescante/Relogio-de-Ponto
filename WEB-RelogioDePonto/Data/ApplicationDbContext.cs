using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;
using WEB_RelogioDePonto.Models;
using Microsoft.AspNetCore.Http;
using System.Linq;

namespace WEB_RelogioDePonto.Data
{
    public class ApplicationDbContext : IdentityDbContext
    {
        private readonly int? _userOrganizationId;
        private readonly bool _isAdmin;

        public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options, IHttpContextAccessor httpContextAccessor)
            : base(options)
        {
            if (httpContextAccessor?.HttpContext != null)
            {
                var user = httpContextAccessor.HttpContext.User;

                if (user?.Identity?.IsAuthenticated == true)
                {
                    _isAdmin = user.IsInRole("Admin");

                    var orgClaim = user.FindFirst("OrganizationId")?.Value;
                    if (int.TryParse(orgClaim, out int orgId))
                    {
                        _userOrganizationId = orgId;
                    }
                }
            }
        }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            // CONFIGURAÇÕES DE IDENTIDADE
            modelBuilder.Entity<IdentityUserToken<string>>(entity => {
                entity.Property(m => m.Name).HasMaxLength(128);
                entity.Property(m => m.LoginProvider).HasMaxLength(128);
            });
            modelBuilder.Entity<IdentityUserLogin<string>>(entity => {
                entity.Property(m => m.ProviderKey).HasMaxLength(128);
            });

            // FILTROS GLOBAIS
            modelBuilder.Entity<Employee>().HasQueryFilter(e =>
                _isAdmin || (_userOrganizationId != null && e.OrganizationId == _userOrganizationId));

            modelBuilder.Entity<WorkLocation>().HasQueryFilter(w =>
                _isAdmin || (_userOrganizationId != null && w.OrganizationId == _userOrganizationId));

            modelBuilder.Entity<TimeClockEntry>().HasQueryFilter(t =>
                _isAdmin || (_userOrganizationId != null && t.OrganizationId == _userOrganizationId));

            modelBuilder.Entity<EmployeeWorkLocation>().HasQueryFilter(ew =>
                _isAdmin || (_userOrganizationId != null && ew.OrganizationId == _userOrganizationId));

            // RELACIONAMENTOS
            modelBuilder.Entity<Employee>(entity => {
                entity.HasOne(e => e.Organization).WithMany().HasForeignKey(e => e.OrganizationId).OnDelete(DeleteBehavior.NoAction);
            });

            modelBuilder.Entity<WorkLocation>(entity => {
                entity.HasOne(e => e.Organization).WithMany().HasForeignKey(e => e.OrganizationId).OnDelete(DeleteBehavior.NoAction);
            });

            modelBuilder.Entity<EmployeeWorkLocation>(entity => {
                entity.HasOne(e => e.Employee).WithMany().HasForeignKey(e => e.EmployeeId).OnDelete(DeleteBehavior.NoAction);
                entity.HasOne(e => e.WorkLocation).WithMany().HasForeignKey(e => e.WorkLocationId).OnDelete(DeleteBehavior.NoAction);
            });

            modelBuilder.Entity<TimeClockEntry>(entity => {
                entity.HasOne(e => e.WorkLocation).WithMany().HasForeignKey(e => e.WorkLocationId).OnDelete(DeleteBehavior.NoAction);
            });
        }

        public DbSet<Organization> Organizations { get; set; }
        public DbSet<Employee> Employees { get; set; }
        public DbSet<WorkLocation> WorkLocations { get; set; }
        public DbSet<EmployeeWorkLocation> EmployeeWorkLocations { get; set; }
        public DbSet<TimeClockEntry> TimeClockEntries { get; set; }
        public DbSet<AttendanceReview> AttendanceReviews { get; set; }
    }
}
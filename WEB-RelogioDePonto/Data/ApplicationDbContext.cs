using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using WEB_RelogioDePonto.Models;
using System.Security.Claims;

namespace WEB_RelogioDePonto.Data
{
    public class ApplicationDbContext : IdentityDbContext
    {
        private readonly int _userOrganizationId;
        private readonly bool _isAdmin;

        public ApplicationDbContext(
            DbContextOptions<ApplicationDbContext> options,
            IHttpContextAccessor httpContextAccessor)
            : base(options)
        {
            var user = httpContextAccessor.HttpContext?.User;
            var orgClaim = user?.FindFirst("OrganizationId")?.Value;

            if (int.TryParse(orgClaim, out int orgId))
            {
                _userOrganizationId = orgId;
            }

            _isAdmin = user?.IsInRole("Admin") ?? false;
        }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            // FILTROS GLOBAIS
            modelBuilder.Entity<Employee>().HasQueryFilter(e => _userOrganizationId == 0 || e.OrganizationId == _userOrganizationId);
            modelBuilder.Entity<WorkLocation>().HasQueryFilter(w => _userOrganizationId == 0 || w.OrganizationId == _userOrganizationId);
            modelBuilder.Entity<TimeClockEntry>().HasQueryFilter(t => _userOrganizationId == 0 || t.OrganizationId == _userOrganizationId);
            modelBuilder.Entity<EmployeeWorkLocation>().HasQueryFilter(ew => _userOrganizationId == 0 || ew.OrganizationId == _userOrganizationId);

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
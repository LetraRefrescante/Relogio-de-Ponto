using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using WEB_RelogioDePonto.Models;
using System.Linq;

namespace WEB_RelogioDePonto.Data
{
    public class ApplicationDbContext : IdentityDbContext<IdentityUser>
    {
        private readonly int? _userOrganizationId;
        private readonly bool _isAdmin;

        public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options, IHttpContextAccessor httpContextAccessor)
            : base(options)
        {
            var user = httpContextAccessor?.HttpContext?.User;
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

        public DbSet<Organization> Organizations { get; set; }
        public DbSet<Employee> Employees { get; set; }
        public DbSet<WorkLocation> WorkLocations { get; set; }
        public DbSet<EmployeeWorkLocation> EmployeeWorkLocations { get; set; }
        public DbSet<TimeClockEntry> TimeClockEntries { get; set; }
        public DbSet<AttendanceReview> AttendanceReviews { get; set; }
        public DbSet<TimeOff> TimeOffs { get; set; }
        public DbSet<Anomalies> Anomalies { get; set; } // Tabela de Anomalias
        public DbSet<Department> Departments { get; set; }
        public DbSet<BaseShift> BaseShifts { get; set; }
        public DbSet<EmployeeCalendar> EmployeeCalendars { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            // --- FILTROS GLOBAIS (Multi-Tenant) ---
            modelBuilder.Entity<Employee>().HasQueryFilter(e => _isAdmin || (_userOrganizationId != null && e.OrganizationId == _userOrganizationId));
            modelBuilder.Entity<WorkLocation>().HasQueryFilter(w => _isAdmin || (_userOrganizationId != null && w.OrganizationId == _userOrganizationId));
            modelBuilder.Entity<TimeClockEntry>().HasQueryFilter(t => _isAdmin || (_userOrganizationId != null && t.OrganizationId == _userOrganizationId));
            modelBuilder.Entity<Department>().HasQueryFilter(d => _isAdmin || (_userOrganizationId != null && d.OrganizationId == _userOrganizationId));
            modelBuilder.Entity<AttendanceReview>().HasQueryFilter(ar => _isAdmin || (_userOrganizationId != null && ar.OrganizationId == _userOrganizationId));
            modelBuilder.Entity<EmployeeWorkLocation>().HasQueryFilter(ew => _isAdmin || (_userOrganizationId != null && ew.OrganizationId == _userOrganizationId));
            modelBuilder.Entity<BaseShift>().HasQueryFilter(b => _isAdmin || (_userOrganizationId != null && b.OrganizationId == _userOrganizationId));
            modelBuilder.Entity<EmployeeCalendar>().HasQueryFilter(ec => _isAdmin || (_userOrganizationId != null && ec.OrganizationId == _userOrganizationId));
            modelBuilder.Entity<TimeOff>().HasQueryFilter(t => _isAdmin || (_userOrganizationId != null && t.OrganizationId == _userOrganizationId));
            modelBuilder.Entity<Anomalies>().HasQueryFilter(a => _isAdmin || (_userOrganizationId != null && a.OrganizationId == _userOrganizationId));

            // --- RELACIONAMENTOS ---

            modelBuilder.Entity<Employee>(entity => {
                entity.HasOne(e => e.Organization).WithMany(o => o.Employees).HasForeignKey(e => e.OrganizationId).OnDelete(DeleteBehavior.NoAction);
                entity.HasOne(e => e.Department).WithMany(d => d.Employees).HasForeignKey(e => e.DepartmentId).IsRequired(false).OnDelete(DeleteBehavior.SetNull);
            });

            modelBuilder.Entity<Department>(entity => {
                entity.HasOne(d => d.Organization).WithMany(o => o.Departments).HasForeignKey(d => d.OrganizationId).OnDelete(DeleteBehavior.NoAction);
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
                entity.HasOne(e => e.Employee).WithMany().HasForeignKey(e => e.EmployeeId).OnDelete(DeleteBehavior.NoAction);
                entity.HasOne(e => e.Organization).WithMany().HasForeignKey(e => e.OrganizationId).OnDelete(DeleteBehavior.NoAction);
            });

            modelBuilder.Entity<BaseShift>(entity => {
                entity.HasOne(b => b.Organization).WithMany().HasForeignKey(b => b.OrganizationId).OnDelete(DeleteBehavior.NoAction);
            });

            modelBuilder.Entity<Anomalies>(entity =>
            {
                entity.Property(a => a.Quantity).HasPrecision(18, 2);
                entity.HasOne(a => a.Employee)
                      .WithMany()
                      .HasForeignKey(a => a.EmployeeId)
                      .OnDelete(DeleteBehavior.NoAction);
            });

            modelBuilder.Entity<EmployeeCalendar>(entity => {
                entity.HasOne(ec => ec.Organization).WithMany().HasForeignKey(ec => ec.OrganizationId).OnDelete(DeleteBehavior.NoAction);
                entity.HasOne(ec => ec.Employee).WithMany().HasForeignKey(ec => ec.EmployeeId).OnDelete(DeleteBehavior.NoAction);
                entity.HasOne(ec => ec.BaseShift).WithMany().HasForeignKey(ec => ec.BaseShiftId).OnDelete(DeleteBehavior.NoAction);
                entity.HasOne(ec => ec.WorkLocation).WithMany().HasForeignKey(ec => ec.WorkLocationId).IsRequired(false).OnDelete(DeleteBehavior.SetNull);
            });
        }
    }
}
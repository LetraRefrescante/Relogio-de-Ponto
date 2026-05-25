using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using WEB_RelogioDePonto.Models;
using Microsoft.AspNetCore.Http;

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

            // --- FILTROS GLOBAIS ---
            modelBuilder.Entity<Employee>().HasQueryFilter(e => _isAdmin || (_userOrganizationId != null && e.OrganizationId == _userOrganizationId));
            modelBuilder.Entity<WorkLocation>().HasQueryFilter(w => _isAdmin || (_userOrganizationId != null && w.OrganizationId == _userOrganizationId));
            modelBuilder.Entity<TimeClockEntry>().HasQueryFilter(t => _isAdmin || (_userOrganizationId != null && t.OrganizationId == _userOrganizationId));
            modelBuilder.Entity<Department>().HasQueryFilter(d => _isAdmin || (_userOrganizationId != null && d.OrganizationId == _userOrganizationId));
            modelBuilder.Entity<AttendanceReview>().HasQueryFilter(ar => _isAdmin || (_userOrganizationId != null && ar.OrganizationId == _userOrganizationId));

            // CORREÇÃO: Adicionado o filtro aqui para eliminar o aviso do Global Query Filter
            modelBuilder.Entity<EmployeeWorkLocation>().HasQueryFilter(ew => _isAdmin || (_userOrganizationId != null && ew.OrganizationId == _userOrganizationId));

            // --- RELACIONAMENTOS EXPLICITOS E COMPLETOS (Resolve as colunas '1') ---

            // 1. Employee <-> Organization (Avisa o EF que a ligação é feita através da lista 'Employees' na Organização)
            modelBuilder.Entity<Employee>(entity => {
                entity.HasOne(e => e.Organization)
                      .WithMany(o => o.Employees)
                      .HasForeignKey(e => e.OrganizationId)
                      .OnDelete(DeleteBehavior.NoAction);

                // 2. Employee <-> Department (Avisa o EF que a ligação é feita através da lista 'Employees' no Departamento)
                entity.HasOne(e => e.Department)
                      .WithMany(d => d.Employees)
                      .HasForeignKey(e => e.DepartmentId)
                      .IsRequired(false) // Permite valores nulos
                      .OnDelete(DeleteBehavior.SetNull);
            });

            // 3. Department <-> Organization (Avisa o EF que a ligação é feita através da lista 'Departments' na Organização)
            modelBuilder.Entity<Department>(entity => {
                entity.HasOne(d => d.Organization)
                      .WithMany(o => o.Departments)
                      .HasForeignKey(d => d.OrganizationId)
                      .OnDelete(DeleteBehavior.NoAction);
            });

            // 4. Configurações Restantes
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
        }

        public DbSet<Organization> Organizations { get; set; }
        public DbSet<Employee> Employees { get; set; }
        public DbSet<WorkLocation> WorkLocations { get; set; }
        public DbSet<EmployeeWorkLocation> EmployeeWorkLocations { get; set; }
        public DbSet<TimeClockEntry> TimeClockEntries { get; set; }
        public DbSet<AttendanceReview> AttendanceReviews { get; set; }
        public DbSet<TimeOff> TimeOffs { get; set; }
        public DbSet<Department> Departments { get; set; }
    }
}
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using WEB_RelogioDePonto.Models;
using System.Security.Claims;
using Microsoft.AspNetCore.Http;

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

            var orgClaim = user?.FindFirst("OrganizationId")?.Value;
            int.TryParse(orgClaim, out _userOrganizationId);

            _isAdmin = user?.Identity?.IsAuthenticated == true && user.IsInRole("Admin");
        }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            // FILTROS GLOBAIS
            modelBuilder.Entity<Employee>().HasQueryFilter(e => _isAdmin || e.OrganizationId == _userOrganizationId);
            modelBuilder.Entity<WorkLocation>().HasQueryFilter(w => _isAdmin || w.OrganizationId == _userOrganizationId);
            modelBuilder.Entity<TimeClockEntry>().HasQueryFilter(t => _isAdmin || t.OrganizationId == _userOrganizationId);
            modelBuilder.Entity<EmployeeWorkLocation>().HasQueryFilter(ew => _isAdmin || ew.OrganizationId == _userOrganizationId);

            // CONFIGURAÇÕES DE RELACIONAMENTOS

            modelBuilder.Entity<Employee>(entity => {
                entity.HasOne(e => e.Organization)
                      .WithMany()
                      .HasForeignKey(e => e.OrganizationId)
                      .OnDelete(DeleteBehavior.NoAction);

                entity.HasOne(e => e.User)
                      .WithMany()
                      .HasForeignKey(e => e.UserId)
                      .OnDelete(DeleteBehavior.NoAction);
            });

            modelBuilder.Entity<WorkLocation>(entity => {
                entity.HasOne(e => e.Organization)
                      .WithMany()
                      .HasForeignKey(e => e.OrganizationId)
                      .OnDelete(DeleteBehavior.NoAction);
            });

            modelBuilder.Entity<EmployeeWorkLocation>(entity => {
                entity.HasOne(e => e.Employee)
                      .WithMany()
                      .HasForeignKey(e => e.EmployeeId)
                      .OnDelete(DeleteBehavior.NoAction);

                entity.HasOne(e => e.WorkLocation)
                      .WithMany()
                      .HasForeignKey(e => e.WorkLocationId)
                      .OnDelete(DeleteBehavior.NoAction);

                entity.Property(e => e.OrganizationId).IsRequired();
            });

            modelBuilder.Entity<TimeClockEntry>(entity => {
                entity.HasOne(e => e.Organization)
                      .WithMany()
                      .HasForeignKey(e => e.OrganizationId)
                      .OnDelete(DeleteBehavior.NoAction);

                entity.HasOne(e => e.Employee)
                      .WithMany()
                      .HasForeignKey(e => e.EmployeeId)
                      .OnDelete(DeleteBehavior.NoAction);

                entity.HasOne(e => e.WorkLocation)
                      .WithMany()
                      .HasForeignKey(e => e.WorkLocationId)
                      .OnDelete(DeleteBehavior.NoAction);

                entity.HasOne(e => e.CreatedByUser)
                      .WithMany()
                      .HasForeignKey(e => e.CreatedByUserId)
                      .OnDelete(DeleteBehavior.NoAction);
            });
        }

        // Tabelas do Sistema
        public DbSet<Organization> Organizations { get; set; }
        public DbSet<Employee> Employees { get; set; }
        public DbSet<WorkLocation> WorkLocations { get; set; }
        public DbSet<EmployeeWorkLocation> EmployeeWorkLocations { get; set; }
        public DbSet<TimeClockEntry> TimeClockEntries { get; set; }
    }
}
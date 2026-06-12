using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using System.Collections.Generic;
using System.Linq;
using System.Security.Claims;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using WEB_RelogioDePonto.Models;

namespace WEB_RelogioDePonto.Data
{
    public class ApplicationDbContext : IdentityDbContext<IdentityUser>
    {
        private readonly IHttpContextAccessor _httpContextAccessor;
        private readonly int? _userOrganizationId;
        private readonly bool _isAdmin;

        public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options, IHttpContextAccessor httpContextAccessor)
            : base(options)
        {
            _httpContextAccessor = httpContextAccessor;

            var user = httpContextAccessor?.HttpContext?.User;
            if (user?.Identity?.IsAuthenticated == true)
            {
                _isAdmin = user.IsInRole("Admin");

                // 1. Tenta recuperar o ID da Organização através das Claims normais
                var orgClaim = user.FindFirst("OrganizationId")?.Value;
                if (int.TryParse(orgClaim, out int orgId))
                {
                    _userOrganizationId = orgId;
                }
                // 2. CORREÇÃO: Se não for Admin e a Claim falhou, procura diretamente na BD pelo UserId da Claim
                else if (!_isAdmin)
                {
                    // Busca o ID do utilizador autenticado (geralmente gerado pelo Identity)
                    var currentUserId = user.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;

                    if (!string.IsNullOrEmpty(currentUserId) && Employees != null)
                    {
                        // Buscamos o funcionário cujo UserId coincide com o utilizador logado
                        var emp = Employees.IgnoreQueryFilters().FirstOrDefault(e => e.UserId == currentUserId);
                        if (emp != null)
                        {
                            _userOrganizationId = emp.OrganizationId;
                        }
                    }
                }
            }
        }

        // --- Tabelas do Sistema ---
        public DbSet<Organization> Organizations { get; set; }
        public DbSet<Employee> Employees { get; set; }
        public DbSet<WorkLocation> WorkLocations { get; set; }
        public DbSet<EmployeeWorkLocation> EmployeeWorkLocations { get; set; }
        public DbSet<TimeClockEntry> TimeClockEntries { get; set; }
        public DbSet<AttendanceReview> AttendanceReviews { get; set; }
        public DbSet<TimeOff> TimeOffs { get; set; }
        public DbSet<Anomalies> Anomalies { get; set; }
        public DbSet<Department> Departments { get; set; }
        public DbSet<BaseShift> BaseShifts { get; set; }
        public DbSet<EmployeeCalendar> EmployeeCalendars { get; set; }
        public DbSet<AuditLog> AuditLogs { get; set; }
        public DbSet<PushSubscription> PushSubscriptions { get; set; }
        public DbSet<NotificacaoPonto> NotificacoesPonto { get; set; }

        public override async Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
        {
            var auditEntries = OnBeforeSaveChanges();
            var result = await base.SaveChangesAsync(cancellationToken);
            await OnAfterSaveChanges(auditEntries);
            return result;
        }

        private List<AuditEntryHelper> OnBeforeSaveChanges()
        {
            ChangeTracker.DetectChanges();
            var auditEntries = new List<AuditEntryHelper>();

            var userId = _httpContextAccessor.HttpContext?.User?.FindFirst(System.Security.Claims.ClaimTypes.Email)?.Value
                         ?? _httpContextAccessor.HttpContext?.User?.Identity?.Name
                         ?? "Sistema";

            foreach (var entry in ChangeTracker.Entries())
            {
                if (entry.Entity is AuditLog ||
                    entry.Entity.GetType().Namespace?.StartsWith("Microsoft.AspNetCore.Identity") == true ||
                    entry.State == EntityState.Detached ||
                    entry.State == EntityState.Unchanged)
                    continue;

                var auditEntry = new AuditEntryHelper(entry)
                {
                    TableName = entry.Metadata.GetTableName() ?? entry.Metadata.Name,
                    UserId = userId
                };

                if (entry.State == EntityState.Added) auditEntry.Type = "Create";
                if (entry.State == EntityState.Deleted) auditEntry.Type = "Delete";
                if (entry.State == EntityState.Modified) auditEntry.Type = "Update";

                foreach (var property in entry.Properties)
                {
                    string propertyName = property.Metadata.Name;

                    if (property.Metadata.IsPrimaryKey())
                    {
                        continue;
                    }

                    switch (entry.State)
                    {
                        case EntityState.Added:
                            auditEntry.NewValues[propertyName] = property.CurrentValue;
                            break;

                        case EntityState.Deleted:
                            auditEntry.OldValues[propertyName] = property.OriginalValue;
                            break;

                        case EntityState.Modified:
                            if (property.IsModified)
                            {
                                if (Equals(property.OriginalValue, property.CurrentValue))
                                    continue;

                                auditEntry.ChangedColumns.Add(propertyName);
                                auditEntry.OldValues[propertyName] = property.OriginalValue;
                                auditEntry.NewValues[propertyName] = property.CurrentValue;
                            }
                            break;
                    }
                }
                if (auditEntry.Type == "Update" && auditEntry.ChangedColumns.Count == 0)
                {
                    continue;
                }

                auditEntries.Add(auditEntry);
            }

            foreach (var auditEntry in auditEntries.Where(e => !e.HasTemporaryProperties))
            {
                AuditLogs.Add(auditEntry.ToAuditLog());
            }

            return auditEntries.Where(e => e.HasTemporaryProperties).ToList();
        }

        private Task OnAfterSaveChanges(List<AuditEntryHelper> auditEntries)
        {
            if (auditEntries == null || auditEntries.Count == 0)
                return Task.CompletedTask;

            foreach (var auditEntry in auditEntries)
            {
                foreach (var prop in auditEntry.TemporaryProperties)
                {
                    auditEntry.NewValues[prop.Metadata.Name] = prop.CurrentValue;
                }
                AuditLogs.Add(auditEntry.ToAuditLog());
            }

            return base.SaveChangesAsync();
        }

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
            modelBuilder.Entity<PushSubscription>().HasQueryFilter(s => _isAdmin || (_userOrganizationId != null && s.OrganizationId == _userOrganizationId));

            // ADICIONADO: Filtro Global Multi-Tenant para a tabela de logs de Push através do relacionamento com Employee
            modelBuilder.Entity<NotificacaoPonto>().HasQueryFilter(n => _isAdmin || (_userOrganizationId != null && n.Employee != null && n.Employee.OrganizationId == _userOrganizationId));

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

            modelBuilder.Entity<PushSubscription>(entity => {
                entity.HasOne(s => s.User)
                      .WithMany()
                      .HasForeignKey(s => s.UserId)
                      .OnDelete(DeleteBehavior.Cascade);

                entity.HasOne(s => s.Organization)
                      .WithMany()
                      .HasForeignKey(s => s.OrganizationId)
                      .OnDelete(DeleteBehavior.NoAction);

                entity.HasIndex(s => s.Endpoint)
                      .IsUnique();
            });

            // ADICIONADO: Configuração do Índice Único Composto (UX_NotificacoesPonto)
            modelBuilder.Entity<NotificacaoPonto>(entity => {
                entity.HasIndex(n => new { n.EmployeeId, n.Data, n.Tipo })
                      .IsUnique()
                      .HasDatabaseName("UX_NotificacoesPonto");

                entity.HasOne(n => n.Employee)
                      .WithMany()
                      .HasForeignKey(n => n.EmployeeId)
                      .OnDelete(DeleteBehavior.Cascade);
            });
        }
    }

    internal class AuditEntryHelper
    {
        public AuditEntryHelper(Microsoft.EntityFrameworkCore.ChangeTracking.EntityEntry entry)
        {
            Entry = entry;
            TemporaryProperties = entry.Properties.Where(p => p.IsTemporary).ToList();
        }

        public Microsoft.EntityFrameworkCore.ChangeTracking.EntityEntry Entry { get; }
        public string UserId { get; set; } = string.Empty;
        public string TableName { get; set; } = string.Empty;
        public string Type { get; set; } = string.Empty;
        public Dictionary<string, object?> OldValues { get; } = new();
        public Dictionary<string, object?> NewValues { get; } = new();
        public List<string> ChangedColumns { get; } = new();
        public List<Microsoft.EntityFrameworkCore.ChangeTracking.PropertyEntry> TemporaryProperties { get; }
        public bool HasTemporaryProperties => TemporaryProperties.Any();

        public AuditLog ToAuditLog()
        {
            return new AuditLog
            {
                UserId = this.UserId,
                Type = this.Type,
                TableName = this.TableName,
                DateTime = System.DateTime.UtcNow,
                OldValues = OldValues.Count == 0 ? null : JsonSerializer.Serialize(OldValues),
                NewValues = NewValues.Count == 0 ? null : JsonSerializer.Serialize(NewValues),
                AffectedColumns = ChangedColumns.Count == 0 ? null : JsonSerializer.Serialize(ChangedColumns)
            };
        }
    }
}
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using WEB_RelogioDePonto.Models;

namespace WEB_RelogioDePonto.Data
{
    public class ApplicationDbContext : IdentityDbContext
    {
        public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
            : base(options)
        {
        }
        // Tables aqui
        public DbSet<TimeClockEntry> TimeClockEntries { get; set; }
    }
}
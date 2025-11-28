using Microsoft.EntityFrameworkCore;
using ButtonFootball.Models;

namespace ButtonFootball.Data
{
    public class ChampionshipContext : DbContext
    {
        public ChampionshipContext(DbContextOptions<ChampionshipContext> options)
            : base(options)
        {
        }

        public DbSet<Team> Teams { get; set; }
        public DbSet<Match> Matches { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            // Seed data will be added here or in a separate seeder
        }
    }
}

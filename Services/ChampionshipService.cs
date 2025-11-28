using Microsoft.EntityFrameworkCore;
using ButtonFootball.Data;
using ButtonFootball.Models;

namespace ButtonFootball.Services
{
    public class ChampionshipService
    {
        private readonly ChampionshipContext _context;

        public ChampionshipService(ChampionshipContext context)
        {
            _context = context;
        }

        public async Task<List<Team>> GetStandingsAsync(int group)
        {
            // 1. Fetch teams
            var teams = await _context.Teams
                .AsNoTracking()
                .Where(t => t.Group == group)
                .ToListAsync();

            // 2. Fetch all matches
            var matches = await _context.Matches
                .AsNoTracking()
                .Where(m => m.HomeScore.HasValue && m.AwayScore.HasValue)
                .ToListAsync();

            // 3. Calculate stats in memory
            foreach (var team in teams)
            {
                // Reset stats just in case (though they come from DB, we ignore DB values)
                team.Points = 0;
                team.Wins = 0;
                team.Draws = 0;
                team.Losses = 0;
                team.GoalsFor = 0;
                team.GoalsAgainst = 0;

                // Find matches for this team
                var teamMatches = matches.Where(m => m.HomeTeamId == team.Id || m.AwayTeamId == team.Id);

                foreach (var match in teamMatches)
                {
                    int gf = 0;
                    int ga = 0;

                    if (match.HomeTeamId == team.Id)
                    {
                        gf = match.HomeScore!.Value;
                        ga = match.AwayScore!.Value;
                    }
                    else
                    {
                        gf = match.AwayScore!.Value;
                        ga = match.HomeScore!.Value;
                    }

                    team.GoalsFor += gf;
                    team.GoalsAgainst += ga;
                    // GoalDifference is calculated property in Team.cs? 
                    // Let's check Team.cs. If it's a property with getter only, we don't set it. 
                    // If it's auto-prop, we set it.
                    // Assuming we need to set it if it's not computed.
                    // But usually GoalDifference => GoalsFor - GoalsAgainst.
                    
                    if (gf > ga)
                    {
                        team.Wins++;
                        team.Points += 3;
                    }
                    else if (gf == ga)
                    {
                        team.Draws++;
                        team.Points += 1;
                    }
                    else
                    {
                        team.Losses++;
                    }
                }
            }

            // 4. Sort and return
            return teams
                .OrderByDescending(t => t.Points)
                .ThenByDescending(t => t.Wins)
                .ThenByDescending(t => t.GoalDifference)
                .ThenByDescending(t => t.GoalsFor)
                .ToList();
        }

        public async Task<List<Match>> GetMatchesAsync()
        {
            return await _context.Matches
                .AsNoTracking()
                .Include(m => m.HomeTeam)
                .Include(m => m.AwayTeam)
                .OrderBy(m => m.Date)
                .ToListAsync();
        }

        public async Task UpdateMatchScoreAsync(int matchId, int homeScore, int awayScore)
        {
            var match = await _context.Matches.FirstOrDefaultAsync(m => m.Id == matchId);

            if (match == null) return;

            // Update match only
            match.HomeScore = homeScore;
            match.AwayScore = awayScore;
            
            Console.WriteLine($"Updating match {matchId}: {homeScore} x {awayScore}");

            await _context.SaveChangesAsync();
        }
        
        public async Task EnsureDatabaseCreatedAsync()
        {
            await _context.Database.EnsureCreatedAsync();
            // Always seed if database is empty
            if (!await _context.Teams.AnyAsync())
            {
                await SeedDataAsync();
            }
        }
        
        public async Task ResetDatabaseAsync()
        {
             await _context.Database.EnsureDeletedAsync();
             await _context.Database.EnsureCreatedAsync();
             await SeedDataAsync();
        }

        public async Task ClearAllScoresAsync()
        {
            // Clear match scores
            var matches = await _context.Matches.ToListAsync();
            foreach (var match in matches)
            {
                match.HomeScore = null;
                match.AwayScore = null;
            }

            // Reset team stats (even though we calculate dynamically, it's good to keep DB clean)
            var teams = await _context.Teams.ToListAsync();
            foreach (var team in teams)
            {
                team.Points = 0;
                team.Wins = 0;
                team.Draws = 0;
                team.Losses = 0;
                team.GoalsFor = 0;
                team.GoalsAgainst = 0;
            }

            await _context.SaveChangesAsync();
        }

        public async Task UpdatePlayoffBracketAsync()
        {
            // Get standings
            var group1 = await GetStandingsAsync(1);
            var group2 = await GetStandingsAsync(2);

            if (group1.Count < 2 || group2.Count < 2) return;

            var first1 = group1[0];
            var second1 = group1[1];
            var first2 = group2[0];
            var second2 = group2[1];

            // Update Semifinal 1: 1st Group 1 vs 2nd Group 2
            var semi1 = await _context.Matches
                .FirstOrDefaultAsync(m => m.Date == new DateTime(2025, 12, 04) && m.Phase == "Semifinal");
            
            if (semi1 != null)
            {
                semi1.HomeTeamId = first1.Id;
                semi1.AwayTeamId = second2.Id;
            }

            // Update Semifinal 2: 1st Group 2 vs 2nd Group 1
            var semi2 = await _context.Matches
                .Where(m => m.Date == new DateTime(2025, 12, 04) && m.Phase == "Semifinal")
                .Skip(1)
                .FirstOrDefaultAsync();
            
            if (semi2 != null)
            {
                semi2.HomeTeamId = first2.Id;
                semi2.AwayTeamId = second1.Id;
            }

            // Check if semifinals are finished to update final
            if (semi1 != null && semi2 != null && semi1.IsFinished && semi2.IsFinished)
            {
                int winner1 = semi1.HomeScore > semi1.AwayScore ? semi1.HomeTeamId : semi1.AwayTeamId;
                int winner2 = semi2.HomeScore > semi2.AwayScore ? semi2.HomeTeamId : semi2.AwayTeamId;

                var final = await _context.Matches
                    .FirstOrDefaultAsync(m => m.Date == new DateTime(2025, 12, 05) && m.Phase == "Final");
                
                if (final != null)
                {
                    final.HomeTeamId = winner1;
                    final.AwayTeamId = winner2;
                }
            }

            await _context.SaveChangesAsync();
        }

        public async Task UpdatePlayoffBracketFemininoAsync()
        {
            // Get standings for women's groups
            var group3 = await GetStandingsAsync(3);
            var group4 = await GetStandingsAsync(4);

            if (group3.Count < 2 || group4.Count < 2) return;

            var first3 = group3[0];
            var second3 = group3[1];
            var first4 = group4[0];
            var second4 = group4[1];

            // Update Semifinal 1: 1st Group 3 vs 2nd Group 4
            var semi1 = await _context.Matches
                .FirstOrDefaultAsync(m => m.Date == new DateTime(2025, 12, 04) && m.Phase == "Semifinal-F");
            
            if (semi1 != null)
            {
                semi1.HomeTeamId = first3.Id;
                semi1.AwayTeamId = second4.Id;
            }

            // Update Semifinal 2: 1st Group 4 vs 2nd Group 3
            var semi2 = await _context.Matches
                .Where(m => m.Date == new DateTime(2025, 12, 04) && m.Phase == "Semifinal-F")
                .Skip(1)
                .FirstOrDefaultAsync();
            
            if (semi2 != null)
            {
                semi2.HomeTeamId = first4.Id;
                semi2.AwayTeamId = second3.Id;
            }

            // Check if semifinals are finished to update final
            if (semi1 != null && semi2 != null && semi1.IsFinished && semi2.IsFinished)
            {
                int winner1 = semi1.HomeScore > semi1.AwayScore ? semi1.HomeTeamId : semi1.AwayTeamId;
                int winner2 = semi2.HomeScore > semi2.AwayScore ? semi2.HomeTeamId : semi2.AwayTeamId;

                var final = await _context.Matches
                    .FirstOrDefaultAsync(m => m.Date == new DateTime(2025, 12, 05) && m.Phase == "Final-F");
                
                if (final != null)
                {
                    final.HomeTeamId = winner1;
                    final.AwayTeamId = winner2;
                }
            }

            await _context.SaveChangesAsync();
        }

        private async Task SeedDataAsync()
        {
            if (await _context.Teams.AnyAsync()) return;

            var teams = new List<Team>
            {
                // Group 1 - Masculino
                new Team { Name = "Antonio Nicácio", Group = 1 },
                new Team { Name = "João Pedro Aguiar Silva", Group = 1 },
                new Team { Name = "Pedro Miguel Moraes Durço trivelinha", Group = 1 },
                new Team { Name = "Jonatas Freire", Group = 1 },
                new Team { Name = "Alvaro Candido de Oliveira Neto", Group = 1 },

                // Group 2 - Masculino
                new Team { Name = "Danilo Resende Ramos", Group = 2 },
                new Team { Name = "Lucas Teixeira Gomes", Group = 2 },
                new Team { Name = "Rodolfo Márcio Reis Santos", Group = 2 },
                new Team { Name = "Velber Gonçalves Fernandes", Group = 2 },
                new Team { Name = "Fred Truocchio", Group = 2 },

                // Group 3 - Feminino
                new Team { Name = "Marielle Reis", Group = 3 },
                new Team { Name = "Eliziane Andrade", Group = 3 },
                new Team { Name = "Fernanda Nicacio", Group = 3 },
                new Team { Name = "Eliene Duarte", Group = 3 },

                // Group 4 - Feminino
                new Team { Name = "Isabela Carrara", Group = 4 },
                new Team { Name = "Isabela Salustiano", Group = 4 },
                new Team { Name = "Hellen Silva", Group = 4 },
                new Team { Name = "Kayla Martins", Group = 4 }
            };

            _context.Teams.AddRange(teams);
            await _context.SaveChangesAsync();

            // Fetch IDs to create matches
            var t = await _context.Teams.ToDictionaryAsync(x => x.Name, x => x.Id);

            var matches = new List<Match>
            {
                // 27/11/2025
                new Match { Date = new DateTime(2025, 11, 27), HomeTeamId = t["Antonio Nicácio"], AwayTeamId = t["João Pedro Aguiar Silva"] },
                new Match { Date = new DateTime(2025, 11, 27), HomeTeamId = t["Pedro Miguel Moraes Durço trivelinha"], AwayTeamId = t["Jonatas Freire"] },
                new Match { Date = new DateTime(2025, 11, 27), HomeTeamId = t["Danilo Resende Ramos"], AwayTeamId = t["Lucas Teixeira Gomes"] },
                new Match { Date = new DateTime(2025, 11, 27), HomeTeamId = t["Rodolfo Márcio Reis Santos"], AwayTeamId = t["Velber Gonçalves Fernandes"] },

                // 28/11/2025
                new Match { Date = new DateTime(2025, 11, 28), HomeTeamId = t["Antonio Nicácio"], AwayTeamId = t["Pedro Miguel Moraes Durço trivelinha"] },
                new Match { Date = new DateTime(2025, 11, 28), HomeTeamId = t["Alvaro Candido de Oliveira Neto"], AwayTeamId = t["Jonatas Freire"] },
                new Match { Date = new DateTime(2025, 11, 28), HomeTeamId = t["Danilo Resende Ramos"], AwayTeamId = t["Rodolfo Márcio Reis Santos"] },
                new Match { Date = new DateTime(2025, 11, 28), HomeTeamId = t["Lucas Teixeira Gomes"], AwayTeamId = t["Fred Truocchio"] },

                // 01/12/2025
                new Match { Date = new DateTime(2025, 12, 01), HomeTeamId = t["João Pedro Aguiar Silva"], AwayTeamId = t["Alvaro Candido de Oliveira Neto"] },
                new Match { Date = new DateTime(2025, 12, 01), HomeTeamId = t["Antonio Nicácio"], AwayTeamId = t["Jonatas Freire"] },
                new Match { Date = new DateTime(2025, 12, 01), HomeTeamId = t["Danilo Resende Ramos"], AwayTeamId = t["Velber Gonçalves Fernandes"] },
                new Match { Date = new DateTime(2025, 12, 01), HomeTeamId = t["Rodolfo Márcio Reis Santos"], AwayTeamId = t["Lucas Teixeira Gomes"] },

                // 02/12/2025
                new Match { Date = new DateTime(2025, 12, 02), HomeTeamId = t["Pedro Miguel Moraes Durço trivelinha"], AwayTeamId = t["Alvaro Candido de Oliveira Neto"] },
                new Match { Date = new DateTime(2025, 12, 02), HomeTeamId = t["João Pedro Aguiar Silva"], AwayTeamId = t["Jonatas Freire"] },
                new Match { Date = new DateTime(2025, 12, 02), HomeTeamId = t["Lucas Teixeira Gomes"], AwayTeamId = t["Velber Gonçalves Fernandes"] },
                new Match { Date = new DateTime(2025, 12, 02), HomeTeamId = t["Danilo Resende Ramos"], AwayTeamId = t["Fred Truocchio"] },

                // 03/12/2025
                new Match { Date = new DateTime(2025, 12, 03), HomeTeamId = t["Antonio Nicácio"], AwayTeamId = t["Alvaro Candido de Oliveira Neto"] },
                new Match { Date = new DateTime(2025, 12, 03), HomeTeamId = t["João Pedro Aguiar Silva"], AwayTeamId = t["Pedro Miguel Moraes Durço trivelinha"] },
                new Match { Date = new DateTime(2025, 12, 03), HomeTeamId = t["Rodolfo Márcio Reis Santos"], AwayTeamId = t["Fred Truocchio"] },
                new Match { Date = new DateTime(2025, 12, 03), HomeTeamId = t["Velber Gonçalves Fernandes"], AwayTeamId = t["Fred Truocchio"] },
                
                // Masculino - Finals (Placeholders)
                 new Match { Date = new DateTime(2025, 12, 04), Phase = "Semifinal", HomeTeamId = t["Antonio Nicácio"], AwayTeamId = t["Danilo Resende Ramos"] }, // Placeholder
                 new Match { Date = new DateTime(2025, 12, 04), Phase = "Semifinal", HomeTeamId = t["Danilo Resende Ramos"], AwayTeamId = t["Antonio Nicácio"] }, // Placeholder
                 new Match { Date = new DateTime(2025, 12, 05), Phase = "Final", HomeTeamId = t["Antonio Nicácio"], AwayTeamId = t["Danilo Resende Ramos"] }, // Placeholder

                // FEMININO - 28/11/2025
                new Match { Date = new DateTime(2025, 11, 28), HomeTeamId = t["Marielle Reis"], AwayTeamId = t["Eliziane Andrade"] },
                new Match { Date = new DateTime(2025, 11, 28), HomeTeamId = t["Isabela Carrara"], AwayTeamId = t["Isabela Salustiano"] },
                new Match { Date = new DateTime(2025, 11, 28), HomeTeamId = t["Hellen Silva"], AwayTeamId = t["Kayla Martins"] },

                // 01/12/2025
                new Match { Date = new DateTime(2025, 12, 01), HomeTeamId = t["Marielle Reis"], AwayTeamId = t["Fernanda Nicacio"] },
                new Match { Date = new DateTime(2025, 12, 01), HomeTeamId = t["Eliziane Andrade"], AwayTeamId = t["Eliene Duarte"] },
                new Match { Date = new DateTime(2025, 12, 01), HomeTeamId = t["Isabela Carrara"], AwayTeamId = t["Hellen Silva"] },

                // 02/12/2025
                new Match { Date = new DateTime(2025, 12, 02), HomeTeamId = t["Marielle Reis"], AwayTeamId = t["Eliene Duarte"] },
                new Match { Date = new DateTime(2025, 12, 02), HomeTeamId = t["Eliziane Andrade"], AwayTeamId = t["Fernanda Nicacio"] },
                new Match { Date = new DateTime(2025, 12, 02), HomeTeamId = t["Isabela Salustiano"], AwayTeamId = t["Kayla Martins"] },

                // 03/12/2025
                new Match { Date = new DateTime(2025, 12, 03), HomeTeamId = t["Fernanda Nicacio"], AwayTeamId = t["Eliene Duarte"] },
                new Match { Date = new DateTime(2025, 12, 03), HomeTeamId = t["Isabela Carrara"], AwayTeamId = t["Kayla Martins"] },
                new Match { Date = new DateTime(2025, 12, 03), HomeTeamId = t["Isabela Salustiano"], AwayTeamId = t["Hellen Silva"] },

                // Feminino - Finals (Placeholders)  
                new Match { Date = new DateTime(2025, 12, 04), Phase = "Semifinal-F", HomeTeamId = t["Marielle Reis"], AwayTeamId = t["Isabela Carrara"] }, // Placeholder
                new Match { Date = new DateTime(2025, 12, 04), Phase = "Semifinal-F", HomeTeamId = t["Isabela Carrara"], AwayTeamId = t["Marielle Reis"] }, // Placeholder
                new Match { Date = new DateTime(2025, 12, 05), Phase = "Final-F", HomeTeamId = t["Marielle Reis"], AwayTeamId = t["Isabela Carrara"] } // Placeholder
            };

            _context.Matches.AddRange(matches);
            await _context.SaveChangesAsync();
        }
    }
}

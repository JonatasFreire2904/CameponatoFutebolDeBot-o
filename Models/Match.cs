using System;
using System.ComponentModel.DataAnnotations;

namespace ButtonFootball.Models
{
    public class Match
    {
        public int Id { get; set; }
        public DateTime Date { get; set; }
        public int HomeTeamId { get; set; }
        public Team? HomeTeam { get; set; }
        public int AwayTeamId { get; set; }
        public Team? AwayTeam { get; set; }
        
        public int? HomeScore { get; set; }
        public int? AwayScore { get; set; }
        
        public string Phase { get; set; } = "Group"; // Group, Semifinal, Final
        public bool IsFinished => HomeScore.HasValue && AwayScore.HasValue;
    }
}

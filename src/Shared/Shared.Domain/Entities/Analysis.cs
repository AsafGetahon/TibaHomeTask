using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Shared.Domain.Entities
{
    public class Analysis
    {
        public Guid Id { get; set; }
        public Guid FavoriteId { get; set; }
        public string? License { get; set; }
        public string TopicsJson { get; set; } = "[]";
        public string? PrimaryLanguage { get; set; }
        public int ReadmeLength { get; set; }
        public int OpenIssues { get; set; }
        public int Forks { get; set; }
        public int StarsSnapshot { get; set; }
        public int ActivityDays { get; set; }
        public string DefaultBranch { get; set; } = "main";
        public double HealthScore { get; set; }
        public DateTime CreatedAt { get; set; }
        public Favorite Favorite { get; set; } = null!;
    }
}

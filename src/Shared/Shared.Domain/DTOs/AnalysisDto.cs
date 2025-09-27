using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Shared.Domain.DTOs
{
    public class AnalysisDto
    {
        public string? License { get; set; }
        public List<string> Topics { get; set; } = new();
        public string? PrimaryLanguage { get; set; }
        public int ReadmeLength { get; set; }
        public int OpenIssues { get; set; }
        public int Forks { get; set; }
        public int StarsSnapshot { get; set; }
        public int ActivityDays { get; set; }
        public string DefaultBranch { get; set; } = "main";
        public double HealthScore { get; set; }
    }
}

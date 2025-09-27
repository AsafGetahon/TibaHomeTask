using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Shared.Domain.DTOs
{
    public class FavoriteDto
    {
        public Guid Id { get; set; }
        public long RepoId { get; set; }
        public string Name { get; set; } = string.Empty;
        public string Owner { get; set; } = string.Empty;
        public int Stars { get; set; }
        public DateTime UpdatedAt { get; set; }
        public AnalysisDto? Analysis { get; set; }
    }
}

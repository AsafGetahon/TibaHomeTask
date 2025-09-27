using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Shared.Messaging.Messages
{
    public record AnalysisReadyMessage
    {
        public Guid FavoriteId { get; init; }
        public Guid UserId { get; init; }
        public long RepoId { get; init; }
        public double HealthScore { get; init; }
        public DateTime Timestamp { get; init; } = DateTime.UtcNow;
    }
}

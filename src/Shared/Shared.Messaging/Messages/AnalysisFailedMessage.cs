using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Shared.Messaging.Messages
{
    public record AnalysisFailedMessage
    {
        public Guid FavoriteId { get; init; }
        public string Reason { get; init; } = string.Empty;
        public DateTime Timestamp { get; init; } = DateTime.UtcNow;
    }
}

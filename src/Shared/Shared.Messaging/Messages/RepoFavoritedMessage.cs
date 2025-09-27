using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Shared.Messaging.Messages
{
    public record RepoFavoritedMessage
    {
        public Guid FavoriteId { get; init; }
        public Guid UserId { get; init; }
        public long RepoId { get; init; }
        public string Name { get; init; } = string.Empty;
        public string Owner { get; init; } = string.Empty;
        public DateTime Timestamp { get; init; } = DateTime.UtcNow;
    }
}

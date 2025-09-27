using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Shared.Domain.DTOs
{
    public class CreateFavoriteRequest
    {
        [Required]
        public long RepoId { get; set; }

        [Required]
        public string Name { get; set; } = string.Empty;

        [Required]
        public string Owner { get; set; } = string.Empty;

        public int Stars { get; set; }
        public DateTime UpdatedAt { get; set; }
    }
}

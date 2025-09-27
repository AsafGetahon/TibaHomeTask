using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Claims;
using System.Text;
using System.Threading.Tasks;

namespace Shared.Infrastructure.Auth
{
    public interface IJwtService
    {
        string GenerateToken(Guid userId, string email);
        ClaimsPrincipal? ValidateToken(string token);
    }
}

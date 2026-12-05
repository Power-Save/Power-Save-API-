using PowerSave.Domain.Entities;

namespace PowerSave.Application.Interfaces;

public interface ITokenService
{
    string GenerateToken(ApplicationUser user, IEnumerable<string>? roles = null);
    int ExpirationSeconds { get; }
}


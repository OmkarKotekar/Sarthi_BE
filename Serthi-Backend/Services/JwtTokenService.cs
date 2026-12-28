using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace Sarthi.Services;

public sealed class JwtSettings
{
    public string Key { get; set; } = string.Empty;
    public string Issuer { get; set; } = string.Empty;
    public string Audience { get; set; } = string.Empty;
    public int AccessTokenExpirationMinutes { get; set; } = 60;
    public int RefreshTokenExpirationDays { get; set; } = 30;
}

public sealed class JwtTokenService
{
    private readonly JwtSettings _settings;

    public JwtTokenService(IOptions<JwtSettings> options)
    {
        _settings = options.Value;

        if (string.IsNullOrWhiteSpace(_settings.Key) || Encoding.UTF8.GetByteCount(_settings.Key) < 32)
        {
            throw new InvalidOperationException("JWT signing key must be at least 32 bytes long.");
        }

        if (_settings.AccessTokenExpirationMinutes <= 0)
        {
            throw new InvalidOperationException("JWT access-token expiration must be greater than zero.");
        }

        if (_settings.RefreshTokenExpirationDays <= 0)
        {
            throw new InvalidOperationException("JWT refresh-token expiration must be greater than zero.");
        }
    }

    public string GenerateAccessToken(
        Guid userId,
        string name,
        string email,
        string mobile,
        string planType = "FREE")
    {
        var claims = new List<Claim>
        {
            //new(JwtRegisteredClaimNames.Sub, userId.ToString()),
            //new(JwtRegisteredClaimNames.Email, email),
            new(ClaimTypes.Name, name),
            //new(ClaimTypes.MobilePhone, mobile),
            new(ClaimTypes.Role, planType),
            new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString())
        };

        var credentials = new SigningCredentials(
            new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_settings.Key)),
            SecurityAlgorithms.HmacSha256);

        var token = new JwtSecurityToken(
            issuer: _settings.Issuer,
            audience: _settings.Audience,
            claims: claims,
            expires: DateTime.UtcNow.AddMinutes(_settings.AccessTokenExpirationMinutes),
            signingCredentials: credentials);

        return new JwtSecurityTokenHandler().WriteToken(token);
    }
}

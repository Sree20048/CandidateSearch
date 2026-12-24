using System.ComponentModel.DataAnnotations;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using CandidateSearch.API.Data;
using CandidateSearch.API.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Npgsql;

namespace CandidateSearch.API.Controllers;

[ApiController]
[Route("api/auth")]
public sealed class AuthController(
    AppDbContext dbContext,
    IPasswordHasher<User> passwordHasher,
    IConfiguration configuration) : ControllerBase
{
    private static readonly TimeSpan TokenLifetime = TimeSpan.FromHours(1);

    [HttpPost("register")]
    public async Task<IActionResult> Register(RegisterRequest request, CancellationToken cancellationToken)
    {
        var email = request.Email.Trim().ToLowerInvariant();
        if (await dbContext.Users.AnyAsync(user => user.Email == email, cancellationToken))
        {
            return Conflict(new ProblemDetails
            {
                Status = StatusCodes.Status409Conflict,
                Title = "Email already registered."
            });
        }

        var defaultTenantId = configuration.GetValue<int>("Tenancy:DefaultTenantId", 1);
        var tenantExists = await dbContext.Tenants.AnyAsync(
            tenant => tenant.Id == defaultTenantId && tenant.IsActive,
            cancellationToken);
        if (!tenantExists)
        {
            throw new InvalidOperationException("The configured default tenant does not exist or is inactive.");
        }

        var user = new User
        {
            TenantId = defaultTenantId,
            Email = email
        };
        user.PasswordHash = passwordHasher.HashPassword(user, request.Password);

        var candidate = new Candidate
        {
            UserId = user.Id,
            TenantId = defaultTenantId,
            CreatedAt = DateTime.UtcNow
        };

        dbContext.Users.Add(user);
        dbContext.Candidates.Add(candidate);

        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (
            exception.InnerException is PostgresException
            {
                SqlState: PostgresErrorCodes.UniqueViolation,
                ConstraintName: "IX_users_Email"
            })
        {
            return Conflict(new ProblemDetails
            {
                Status = StatusCodes.Status409Conflict,
                Title = "Email already registered."
            });
        }

        return StatusCode(StatusCodes.Status201Created, new
        {
            candidateId = candidate.Id,
            email = user.Email
        });
    }

    [HttpPost("login")]
    public async Task<IActionResult> Login(LoginRequest request, CancellationToken cancellationToken)
    {
        var email = request.Email.Trim().ToLowerInvariant();
        var user = await dbContext.Users
            .Include(account => account.Candidate)
            .SingleOrDefaultAsync(account => account.Email == email, cancellationToken);

        if (user is null ||
            user.Candidate is null ||
            passwordHasher.VerifyHashedPassword(user, user.PasswordHash, request.Password)
                == PasswordVerificationResult.Failed)
        {
            return Unauthorized();
        }

        var issuedAt = DateTime.UtcNow;
        var expiresAt = issuedAt.Add(TokenLifetime);
        user.Candidate.LastLoginAt = issuedAt;
        await dbContext.SaveChangesAsync(cancellationToken);

        var token = CreateToken(user, user.Candidate, issuedAt, expiresAt);
        return Ok(new
        {
            token,
            expiresIn = (int)(expiresAt - issuedAt).TotalSeconds
        });
    }

    private string CreateToken(User user, Candidate candidate, DateTime issuedAt, DateTime expiresAt)
    {
        var key = Convert.FromBase64String(configuration["Jwt:Key"]!);
        var credentials = new SigningCredentials(
            new SymmetricSecurityKey(key),
            SecurityAlgorithms.HmacSha256);
        var claims = new[]
        {
            new Claim(JwtRegisteredClaimNames.Sub, candidate.Id.ToString()),
            new Claim("tenant_id", candidate.TenantId.ToString()),
            new Claim(JwtRegisteredClaimNames.Email, user.Email)
        };
        var jwt = new JwtSecurityToken(
            issuer: configuration["Jwt:Issuer"],
            audience: configuration["Jwt:Audience"],
            claims: claims,
            notBefore: issuedAt,
            expires: expiresAt,
            signingCredentials: credentials);

        return new JwtSecurityTokenHandler().WriteToken(jwt);
    }

    public sealed class RegisterRequest
    {
        [Required]
        [EmailAddress]
        [MaxLength(254)]
        public string Email { get; set; } = string.Empty;

        [Required]
        [MinLength(12)]
        [RegularExpression(
            @"^(?=.*[a-z])(?=.*[A-Z])(?=.*\d)(?=.*[^A-Za-z0-9]).+$",
            ErrorMessage = "Password must include uppercase and lowercase letters, a number, and a symbol.")]
        public string Password { get; set; } = string.Empty;
    }

    public sealed class LoginRequest
    {
        [Required]
        [EmailAddress]
        [MaxLength(254)]
        public string Email { get; set; } = string.Empty;

        [Required]
        public string Password { get; set; } = string.Empty;
    }
}

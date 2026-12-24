using System.Security.Claims;
using CandidateSearch.API.Data;
using CandidateSearch.API.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CandidateSearch.API.Controllers;

[ApiController]
[Authorize]
[Route("api/candidates")]
public sealed class CandidatesController(AppDbContext dbContext) : ControllerBase
{
    [HttpGet("search")]
    public async Task<IActionResult> Search(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] int? minAge = null,
        [FromQuery] int? maxAge = null,
        [FromQuery] string? gender = null,
        [FromQuery] string? location = null,
        [FromQuery] string? education = null,
        [FromQuery] DateOnly? createdFrom = null,
        [FromQuery] DateOnly? createdTo = null,
        [FromQuery] DateOnly? lastLoginFrom = null,
        [FromQuery] DateOnly? lastLoginTo = null,
        [FromQuery] string? sortBy = null,
        [FromQuery] string? sortOrder = null,
        CancellationToken cancellationToken = default)
    {
        var candidateIdValue = User.FindFirstValue(ClaimTypes.NameIdentifier);
        var tenantIdValue = User.FindFirstValue("tenant_id");
        if (!Guid.TryParse(candidateIdValue, out var candidateId) ||
            !int.TryParse(tenantIdValue, out var tenantId))
        {
            return Unauthorized();
        }

        if (page < 1 || pageSize is < 1 or > 100 ||
            (long)(page - 1) * pageSize > int.MaxValue)
        {
            return BadRequest(new ProblemDetails
            {
                Status = StatusCodes.Status400BadRequest,
                Title = "Page must be positive and pageSize must be between 1 and 100."
            });
        }

        if (minAge is < 0 or > 130 || maxAge is < 0 or > 130 ||
            (minAge.HasValue && maxAge.HasValue && minAge > maxAge))
        {
            return BadRequest(new ProblemDetails
            {
                Status = StatusCodes.Status400BadRequest,
                Title = "Age filters must be between 0 and 130, and minAge cannot exceed maxAge."
            });
        }

        if ((createdFrom.HasValue && createdTo.HasValue && createdFrom > createdTo) ||
            (lastLoginFrom.HasValue && lastLoginTo.HasValue && lastLoginFrom > lastLoginTo))
        {
            return BadRequest(new ProblemDetails
            {
                Status = StatusCodes.Status400BadRequest,
                Title = "A date range start cannot be later than its end."
            });
        }

        var educationValues = education?
            .Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();
        if (education is not null &&
            (education.Length > 500 || educationValues is not { Length: > 0 } || educationValues.Length > 20))
        {
            return BadRequest(new ProblemDetails
            {
                Status = StatusCodes.Status400BadRequest,
                Title = "Provide between 1 and 20 education values."
            });
        }

        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        IQueryable<Candidate> query = dbContext.Candidates
            .Where(candidate => candidate.TenantId == tenantId && candidate.Id != candidateId);

        if (minAge.HasValue)
        {
            var latestBirthDate = today.AddYears(-minAge.Value);
            query = query.Where(candidate =>
                candidate.DateOfBirth.HasValue && candidate.DateOfBirth.Value <= latestBirthDate);
        }

        if (maxAge.HasValue)
        {
            var earliestBirthDate = today.AddYears(-(maxAge.Value + 1)).AddDays(1);
            query = query.Where(candidate =>
                candidate.DateOfBirth.HasValue && candidate.DateOfBirth.Value >= earliestBirthDate);
        }

        if (!string.IsNullOrWhiteSpace(gender))
        {
            var genderFilter = gender.Trim();
            query = query.Where(candidate => candidate.Gender == genderFilter);
        }

        if (!string.IsNullOrWhiteSpace(location))
        {
            var locationFilter = location.Trim();
            query = query.Where(candidate => candidate.Location == locationFilter);
        }

        if (educationValues is { Length: > 0 })
        {
            query = query.Where(candidate => candidate.Education != null &&
                educationValues.Contains(candidate.Education));
        }

        if (createdFrom.HasValue)
        {
            var start = createdFrom.Value.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
            query = query.Where(candidate => candidate.CreatedAt >= start);
        }

        if (createdTo.HasValue)
        {
            if (createdTo.Value == DateOnly.MaxValue)
            {
                return BadRequest(new ProblemDetails
                {
                    Status = StatusCodes.Status400BadRequest,
                    Title = "createdTo is outside the supported date range."
                });
            }

            var endExclusive = createdTo.Value.AddDays(1).ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
            query = query.Where(candidate => candidate.CreatedAt < endExclusive);
        }

        if (lastLoginFrom.HasValue)
        {
            var start = lastLoginFrom.Value.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
            query = query.Where(candidate => candidate.LastLoginAt.HasValue &&
                candidate.LastLoginAt.Value >= start);
        }

        if (lastLoginTo.HasValue)
        {
            if (lastLoginTo.Value == DateOnly.MaxValue)
            {
                return BadRequest(new ProblemDetails
                {
                    Status = StatusCodes.Status400BadRequest,
                    Title = "lastLoginTo is outside the supported date range."
                });
            }

            var endExclusive = lastLoginTo.Value.AddDays(1).ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
            query = query.Where(candidate => candidate.LastLoginAt.HasValue &&
                candidate.LastLoginAt.Value < endExclusive);
        }

        var normalizedSortBy = string.IsNullOrWhiteSpace(sortBy) ? "createdAt" : sortBy.Trim();
        var descending = string.IsNullOrWhiteSpace(sortOrder) ||
            string.Equals(sortOrder.Trim(), "desc", StringComparison.OrdinalIgnoreCase);
        if (!descending && !string.Equals(sortOrder?.Trim(), "asc", StringComparison.OrdinalIgnoreCase))
        {
            return BadRequest(new ProblemDetails
            {
                Status = StatusCodes.Status400BadRequest,
                Title = "sortOrder must be either 'asc' or 'desc'."
            });
        }

        var orderedQuery = normalizedSortBy.ToLowerInvariant() switch
        {
            "createdat" => descending
                ? query.OrderByDescending(candidate => candidate.CreatedAt).ThenBy(candidate => candidate.Id)
                : query.OrderBy(candidate => candidate.CreatedAt).ThenBy(candidate => candidate.Id),
            "lastloginat" => descending
                ? query.OrderBy(candidate => candidate.LastLoginAt == null)
                    .ThenByDescending(candidate => candidate.LastLoginAt).ThenBy(candidate => candidate.Id)
                : query.OrderBy(candidate => candidate.LastLoginAt == null)
                    .ThenBy(candidate => candidate.LastLoginAt).ThenBy(candidate => candidate.Id),
            "age" => descending
                ? query.OrderBy(candidate => candidate.DateOfBirth == null)
                    .ThenBy(candidate => candidate.DateOfBirth).ThenBy(candidate => candidate.Id)
                : query.OrderBy(candidate => candidate.DateOfBirth == null)
                    .ThenByDescending(candidate => candidate.DateOfBirth).ThenBy(candidate => candidate.Id),
            _ => null
        };

        if (orderedQuery is null)
        {
            return BadRequest(new ProblemDetails
            {
                Status = StatusCodes.Status400BadRequest,
                Title = "sortBy must be createdAt, lastLoginAt, or age."
            });
        }

        var totalCount = await query.CountAsync(cancellationToken);
        var candidates = await orderedQuery
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        var items = candidates.Select(candidate => new
        {
            candidate.Id,
            candidate.Name,
            Age = candidate.DateOfBirth.HasValue
                ? (int?)CalculateAge(candidate.DateOfBirth.Value, today)
                : null,
            candidate.Gender,
            candidate.Education,
            candidate.Location,
            CreatedAt = DateOnly.FromDateTime(candidate.CreatedAt),
            LastLoginAt = candidate.LastLoginAt.HasValue
                ? DateOnly.FromDateTime(candidate.LastLoginAt.Value)
                : (DateOnly?)null
        });

        return Ok(new
        {
            page,
            pageSize,
            totalCount,
            items
        });
    }

    private static int CalculateAge(DateOnly dateOfBirth, DateOnly today)
    {
        var age = today.Year - dateOfBirth.Year;
        if (dateOfBirth > today.AddYears(-age))
        {
            age--;
        }

        return age;
    }
}

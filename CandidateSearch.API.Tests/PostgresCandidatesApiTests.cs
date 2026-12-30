using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using CandidateSearch.API.Data;
using CandidateSearch.API.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace CandidateSearch.API.Tests;

public sealed class PostgresCandidatesApiTests : IAsyncLifetime
{
    private readonly PostgresCandidateSearchApiFactory factory = new();
    private HttpClient client = null!;

    public async Task InitializeAsync()
    {
        await factory.CreateDatabaseAsync();
        client = factory.CreateClient();
    }

    public async Task DisposeAsync()
    {
        client.Dispose();
        await factory.DropDatabaseAsync();
    }

    [Fact]
    public async Task PostgreSQL_combined_search_respects_tenant_claim_and_pagination()
    {
        var credentials = new Credentials(
            $"{Guid.NewGuid():N}@postgres-test.example",
            "TestPassword123!");

        var registration = await client.PostAsJsonAsync("/api/auth/register", credentials);
        Assert.Equal(HttpStatusCode.Created, registration.StatusCode);

        var login = await client.PostAsJsonAsync("/api/auth/login", credentials);
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        using var loginDocument =
            await JsonDocument.ParseAsync(await login.Content.ReadAsStreamAsync());
        var token = loginDocument.RootElement.GetProperty("token").GetString()
            ?? throw new InvalidOperationException("Login response did not contain a token.");

        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var tenantOneUserId = Guid.NewGuid();
            var tenantTwoUserId = Guid.NewGuid();
            dbContext.Users.AddRange(
                new User
                {
                    Id = tenantOneUserId,
                    TenantId = 1,
                    Email = $"{Guid.NewGuid():N}@tenant-one.postgres-test",
                    PasswordHash = "test"
                },
                new User
                {
                    Id = tenantTwoUserId,
                    TenantId = 2,
                    Email = $"{Guid.NewGuid():N}@tenant-two.postgres-test",
                    PasswordHash = "test"
                });
            dbContext.Candidates.Add(new Candidate
            {
                UserId = tenantOneUserId,
                TenantId = 1,
                Name = "Tenant One Candidate",
                DateOfBirth = DateOnly.FromDateTime(DateTime.UtcNow).AddYears(-25),
                Gender = "Female",
                Location = "Kochi",
                Education = "MBA",
                CreatedAt = new DateTime(2026, 9, 15, 0, 0, 0, DateTimeKind.Utc)
            });
            dbContext.Candidates.Add(new Candidate
            {
                UserId = tenantTwoUserId,
                TenantId = 2,
                Name = "Tenant Two Candidate",
                DateOfBirth = DateOnly.FromDateTime(DateTime.UtcNow).AddYears(-30),
                Gender = "Female",
                Location = "Kochi",
                Education = "MBA",
                CreatedAt = new DateTime(2026, 9, 16, 0, 0, 0, DateTimeKind.Utc)
            });
            await dbContext.SaveChangesAsync();
        }

        client.DefaultRequestHeaders.Authorization =
            new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", token);

        var tenantOneSearch = await client.GetAsync(
            "/api/candidates/search?page=1&pageSize=20&minAge=24&maxAge=32&gender=Female&location=Kochi&education=MBA&sortBy=age&sortOrder=asc&tenantId=2");

        Assert.Equal(HttpStatusCode.OK, tenantOneSearch.StatusCode);
        using var searchDocument =
            await JsonDocument.ParseAsync(await tenantOneSearch.Content.ReadAsStreamAsync());
        var root = searchDocument.RootElement;
        Assert.Equal(1, root.GetProperty("totalCount").GetInt32());
        Assert.Equal(
            "Tenant One Candidate",
            root.GetProperty("items")[0].GetProperty("name").GetString());
    }

    private sealed record Credentials(string Email, string Password);
}

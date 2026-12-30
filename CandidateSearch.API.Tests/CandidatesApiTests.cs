using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using CandidateSearch.API.Data;
using CandidateSearch.API.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace CandidateSearch.API.Tests;

public sealed class CandidatesApiTests : IAsyncLifetime
{
    private readonly CandidateSearchApiFactory factory = new();
    private HttpClient client = null!;

    public async Task InitializeAsync()
    {
        client = factory.CreateClient();
        await factory.EnsureDatabaseCreatedAsync();
    }

    public async Task DisposeAsync()
    {
        client.Dispose();
        await factory.DisposeAsync();
    }

    [Fact]
    public async Task Registration_login_and_authenticated_search_work()
    {
        var credentials = NewCredentials();
        var registration = await client.PostAsJsonAsync("/api/auth/register", credentials);

        Assert.Equal(HttpStatusCode.Created, registration.StatusCode);

        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var registeredUser = await dbContext.Users
                .Include(user => user.Candidate)
                .SingleAsync(user => user.Email == credentials.Email);
            var passwordHasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher<User>>();
            Assert.NotNull(registeredUser.Candidate);
            Assert.NotEqual(
                PasswordVerificationResult.Failed,
                passwordHasher.VerifyHashedPassword(registeredUser, registeredUser.PasswordHash, credentials.Password));
        }

        var login = await client.PostAsJsonAsync("/api/auth/login", credentials);
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        using var loginDocument = await JsonDocument.ParseAsync(await login.Content.ReadAsStreamAsync());
        var token = loginDocument.RootElement.GetProperty("token").GetString();
        Assert.False(string.IsNullOrWhiteSpace(token));
        var expiresIn = loginDocument.RootElement.GetProperty("expiresIn").GetInt32();
        var jwt = new JwtSecurityTokenHandler().ReadJwtToken(token);
        Assert.Equal(expiresIn, (int)(jwt.ValidTo - jwt.ValidFrom).TotalSeconds);

        client.DefaultRequestHeaders.Authorization =
            new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", token);
        var search = await client.GetAsync("/api/candidates/search");

        Assert.Equal(HttpStatusCode.OK, search.StatusCode);
        using var searchDocument = await JsonDocument.ParseAsync(await search.Content.ReadAsStreamAsync());
        Assert.Equal(0, searchDocument.RootElement.GetProperty("totalCount").GetInt32());

        var duplicate = await client.PostAsJsonAsync("/api/auth/register", credentials);
        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
    }

    [Fact]
    public async Task Search_combines_filters_sorts_pages_and_restricts_results_to_the_claimed_tenant()
    {
        var (token, _) = await RegisterAndLoginAsync();
        await AddCandidateAsync(1, "Younger", 25, "Female", "Kochi", "MBA", Guid.NewGuid());
        await AddCandidateAsync(1, "Older", 30, "Female", "Kochi", "B.Tech", Guid.NewGuid());
        await AddCandidateAsync(1, "Does not match", 42, "Male", "Kochi", "MBA", Guid.NewGuid());
        await AddCandidateAsync(2, "Other tenant", 25, "Female", "Kochi", "MBA", Guid.NewGuid());

        client.DefaultRequestHeaders.Authorization =
            new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", token);
        const string filters = "minAge=24&maxAge=31&gender=Female&location=Kochi" +
            "&education=MBA%2CB.Tech&createdFrom=2026-09-01&createdTo=2026-09-30" +
            "&lastLoginFrom=2026-09-01&lastLoginTo=2026-09-30&sortBy=age&sortOrder=asc&tenantId=2";

        var firstPage = await client.GetAsync(
            $"/api/candidates/search?page=1&pageSize=1&{filters}");
        Assert.Equal(HttpStatusCode.OK, firstPage.StatusCode);
        using var firstDocument = await JsonDocument.ParseAsync(await firstPage.Content.ReadAsStreamAsync());
        var firstRoot = firstDocument.RootElement;
        Assert.Equal(2, firstRoot.GetProperty("totalCount").GetInt32());
        Assert.Equal("Younger", firstRoot.GetProperty("items")[0].GetProperty("name").GetString());

        var secondPage = await client.GetAsync(
            $"/api/candidates/search?page=2&pageSize=1&{filters}");
        using var secondDocument = await JsonDocument.ParseAsync(await secondPage.Content.ReadAsStreamAsync());
        Assert.Equal("Older", secondDocument.RootElement.GetProperty("items")[0].GetProperty("name").GetString());
    }

    [Fact]
    public async Task Search_rejects_invalid_pagination()
    {
        var (token, _) = await RegisterAndLoginAsync();
        client.DefaultRequestHeaders.Authorization =
            new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", token);

        var response = await client.GetAsync("/api/candidates/search?page=0");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Search_requires_authentication()
    {
        var response = await client.GetAsync("/api/candidates/search");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    private async Task<(string Token, Guid CandidateId)> RegisterAndLoginAsync()
    {
        var credentials = NewCredentials();
        var registration = await client.PostAsJsonAsync("/api/auth/register", credentials);
        registration.EnsureSuccessStatusCode();
        using var registrationDocument =
            await JsonDocument.ParseAsync(await registration.Content.ReadAsStreamAsync());
        var candidateId = registrationDocument.RootElement.GetProperty("candidateId").GetGuid();

        var login = await client.PostAsJsonAsync("/api/auth/login", credentials);
        login.EnsureSuccessStatusCode();
        using var loginDocument = await JsonDocument.ParseAsync(await login.Content.ReadAsStreamAsync());
        var token = loginDocument.RootElement.GetProperty("token").GetString()
            ?? throw new InvalidOperationException("The login response did not contain a token.");

        return (token, candidateId);
    }

    private async Task AddCandidateAsync(
        int tenantId,
        string name,
        int age,
        string gender,
        string location,
        string education,
        Guid userId)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        dbContext.Users.Add(new User
        {
            Id = userId,
            TenantId = tenantId,
            Email = $"{Guid.NewGuid():N}@example.test",
            PasswordHash = "test"
        });
        dbContext.Candidates.Add(new Candidate
        {
            UserId = userId,
            TenantId = tenantId,
            Name = name,
            DateOfBirth = DateOnly.FromDateTime(DateTime.UtcNow).AddYears(-age),
            Gender = gender,
            Location = location,
            Education = education,
            CreatedAt = new DateTime(2026, 9, 15, 0, 0, 0, DateTimeKind.Utc),
            LastLoginAt = new DateTime(2026, 9, 16, 0, 0, 0, DateTimeKind.Utc)
        });
        await dbContext.SaveChangesAsync();
    }

    private static Credentials NewCredentials() => new(
        $"{Guid.NewGuid():N}@example.test",
        "TestPassword123!");

    private sealed record Credentials(string Email, string Password);
}

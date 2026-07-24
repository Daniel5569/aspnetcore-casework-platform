using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Casework.Domain.Cases;
using Casework.Infrastructure.Persistence;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Casework.IntegrationTests;

public sealed class ApiEndpointTests(CaseworkApiFactory factory) : IClassFixture<CaseworkApiFactory>
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    [Fact]
    public async Task Health_endpoint_reports_healthy()
    {
        var client = factory.CreateClient();
        var response = await client.GetAsync("/health");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        (await response.Content.ReadAsStringAsync()).Should().Be("Healthy");
    }

    [Fact]
    public async Task Cases_require_authentication()
    {
        var client = factory.CreateClient();
        var response = await client.GetAsync("/api/v1/cases");
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Search_returns_total_count_header()
    {
        var client = await AuthenticatedClientAsync("Clerk");
        var response = await client.GetAsync("/api/v1/cases?page=1&pageSize=5");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Headers.Should().ContainKey("X-Total-Count");
    }

    [Fact]
    public async Task Stats_by_status_returns_ok()
    {
        var client = await AuthenticatedClientAsync("Clerk");
        var response = await client.GetAsync("/api/v1/stats/by-status");
        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Create_case_then_illegal_transition_returns_422()
    {
        var client = await AuthenticatedClientAsync("Clerk");
        var (caseTypeId, citizenId) = await SeededIdsAsync("RM");

        var created = await client.PostAsJsonAsync("/api/v1/cases",
            new { caseTypeId, citizenId, subject = "Illegal transition test" });
        created.StatusCode.Should().Be(HttpStatusCode.Created);
        var id = await ExtractIdAsync(created);

        // Archiving a Draft is illegal → 422 Unprocessable Entity. (Archive is used rather than
        // Approve because Approve is additionally gated by the CanApproveCase policy, which is
        // evaluated first and would answer 403 before the state machine ever runs.)
        var illegal = await client.PostAsJsonAsync($"/api/v1/cases/{id}/transitions",
            new { action = nameof(CaseAction.Archive), note = (string?)null });
        illegal.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
    }

    [Fact]
    public async Task Cross_tenant_read_returns_404_not_403()
    {
        var rmClient = await AuthenticatedClientAsync("Clerk", "RM");
        var (caseTypeId, citizenId) = await SeededIdsAsync("RM");

        var created = await rmClient.PostAsJsonAsync("/api/v1/cases",
            new { caseTypeId, citizenId, subject = "Tenant isolation test" });
        var id = await ExtractIdAsync(created);

        // A different tenant must not even learn the case exists → 404 (not 403).
        var miClient = await AuthenticatedClientAsync("Clerk", "MI");
        var response = await miClient.GetAsync($"/api/v1/cases/{id}");
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Separation_of_duties_blocks_instructing_clerk_but_allows_supervisor()
    {
        var clerk = await AuthenticatedClientAsync("Clerk", "RM");
        var (caseTypeId, citizenId) = await SeededIdsAsync("RM");

        var created = await clerk.PostAsJsonAsync("/api/v1/cases",
            new { caseTypeId, citizenId, subject = "Separation of duties" });
        var id = await ExtractIdAsync(created);

        (await clerk.PostAsJsonAsync($"/api/v1/cases/{id}/submit", new { })).EnsureSuccessStatusCode();
        (await clerk.PostAsJsonAsync($"/api/v1/cases/{id}/transitions",
            new { action = nameof(CaseAction.BeginReview), note = (string?)null })).EnsureSuccessStatusCode();

        // The clerk who instructed the case cannot approve it.
        var clerkApprove = await clerk.PostAsJsonAsync($"/api/v1/cases/{id}/transitions",
            new { action = nameof(CaseAction.Approve), note = (string?)null });
        clerkApprove.StatusCode.Should().Be(HttpStatusCode.Forbidden);

        // A supervisor (different subject) can.
        var supervisor = await AuthenticatedClientAsync("Supervisor", "RM");
        var supervisorApprove = await supervisor.PostAsJsonAsync($"/api/v1/cases/{id}/transitions",
            new { action = nameof(CaseAction.Approve), note = "approved" });
        supervisorApprove.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task History_endpoint_returns_temporal_versions()
    {
        var clerk = await AuthenticatedClientAsync("Clerk", "RM");
        var (caseTypeId, citizenId) = await SeededIdsAsync("RM");

        var created = await clerk.PostAsJsonAsync("/api/v1/cases",
            new { caseTypeId, citizenId, subject = "Temporal history" });
        var id = await ExtractIdAsync(created);
        (await clerk.PostAsJsonAsync($"/api/v1/cases/{id}/submit", new { })).EnsureSuccessStatusCode();

        var history = await clerk.GetFromJsonAsync<List<JsonElement>>($"/api/v1/cases/{id}/history", Json);
        history.Should().NotBeNull();
        history!.Count.Should().BeGreaterThanOrEqualTo(1);
    }

    [Fact]
    public async Task Optimistic_concurrency_conflict_is_detected()
    {
        var (caseTypeId, citizenId) = await SeededIdsAsync("RM");

        Guid caseId;
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<CaseworkDbContext>();
            var type = await db.CaseTypes.FirstAsync(t => t.Id == caseTypeId);
            var tenantId = type.TenantId;
            var caseFile = CaseFile.Draft(tenantId, $"RM-2026-CC{Guid.NewGuid():N}"[..20], type, citizenId, "Concurrency");
            db.CaseFiles.Add(caseFile);
            await db.SaveChangesAsync();
            caseId = caseFile.Id;
        }

        // Two independent contexts load the same row, then both try to move it.
        using var scopeA = factory.Services.CreateScope();
        using var scopeB = factory.Services.CreateScope();
        var dbA = scopeA.ServiceProvider.GetRequiredService<CaseworkDbContext>();
        var dbB = scopeB.ServiceProvider.GetRequiredService<CaseworkDbContext>();

        var a = await dbA.CaseFiles.FirstAsync(c => c.Id == caseId);
        var b = await dbB.CaseFiles.FirstAsync(c => c.Id == caseId);

        a.Apply(CaseAction.Submit, "clerk-a", DateTimeOffset.UtcNow);
        b.Apply(CaseAction.Submit, "clerk-b", DateTimeOffset.UtcNow);

        await dbA.SaveChangesAsync();
        var act = async () => await dbB.SaveChangesAsync();
        await act.Should().ThrowAsync<DbUpdateConcurrencyException>();
    }

    // --- helpers --------------------------------------------------------------

    private async Task<HttpClient> AuthenticatedClientAsync(string role, string tenantCode = "RM")
    {
        var client = factory.CreateClient();
        var token = await client.GetFromJsonAsync<TokenResponse>($"/dev/token?role={role}&tenantCode={tenantCode}", Json);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token!.Token);
        return client;
    }

    private async Task<(Guid CaseTypeId, Guid CitizenId)> SeededIdsAsync(string tenantCode)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<CaseworkDbContext>();
        var tenant = await db.Tenants.FirstAsync(t => t.Code == tenantCode);
        var caseType = await db.CaseTypes.IgnoreQueryFilters().FirstAsync(c => c.TenantId == tenant.Id);
        var citizen = await db.Citizens.IgnoreQueryFilters().FirstAsync(c => c.TenantId == tenant.Id);
        return (caseType.Id, citizen.Id);
    }

    private static async Task<Guid> ExtractIdAsync(HttpResponseMessage response)
    {
        using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return doc.RootElement.GetProperty("id").GetGuid();
    }

    private sealed record TokenResponse(string Token, string Subject, string Role, string TenantCode);
}

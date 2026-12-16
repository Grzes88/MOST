using System.Diagnostics;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Hangfire;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Most.Application.Abstractions;
using Most.Core.Enums;
using Most.Infrastructure.Integrations.SiteRebuild;
using Most.IntegrationTests.Auth;
using Most.IntegrationTests.Fakes;
using Most.IntegrationTests.Workspaces;
using static Most.IntegrationTests.Features.Content.ContentApi;

namespace Most.IntegrationTests.Features.Content;

/// <summary>
/// The real rebuild trigger: Hangfire (own schema per test host, short delay and polling) and a fake GitHub API.
/// Changes in a row give one <c>workflow_dispatch</c>; a refused token is logged without the token and not retried;
/// without a token nothing is scheduled at all.
/// </summary>
[Collection(ApiCollection.Name)]
public sealed class SiteRebuildHangfireTests(MostApiFactory factory)
{
    private static readonly TimeSpan Delay = TimeSpan.FromSeconds(2);
    private static readonly TimeSpan Settle = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(60);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task ChangesInARow_GiveOneWorkflowDispatch_AndALaterChangeGivesTheNextOne()
    {
        var github = new FakeGitHubHandler();
        var token = NewToken();
        await using var api = WithRealTrigger(github, token);
        var (workspace, client) = await CreateWorkspaceAsync(api);

        // Three changes within the delay: one rebuild.
        var soups = await client.CreateCategoryAsync(workspace.Id, "Zupy");
        await client.CreateCategoryAsync(workspace.Id, "Desery");
        using (var renamed = await client.PutAsJsonAsync(Category(workspace.Id, soups), new { name = "Zupy domowe" }, Ct))
        {
            renamed.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        }

        await WaitForAsync(() => github.Requests.Count >= 1);
        await Task.Delay(Settle, Ct);
        var request = github.Requests.ShouldHaveSingleItem();

        request.Method.ShouldBe(HttpMethod.Post);
        request.Uri.AbsolutePath.ShouldBe("/repos/Grzes88/MOST/actions/workflows/blog.yml/dispatches");
        request.Authorization.ShouldBe($"Bearer {token}");
        request.Body.ShouldBe($$$"""{"ref":"master","inputs":{"workspace":"{{{workspace.Slug}}}"}}""");

        // After the build started, a new change schedules the next one.
        await client.CreateCategoryAsync(workspace.Id, "Ciasta");
        await WaitForAsync(() => github.Requests.Count >= 2);
        await Task.Delay(Settle, Ct);
        github.Requests.Count.ShouldBe(2);
    }

    [Theory]
    [InlineData(HttpStatusCode.Unauthorized)]
    [InlineData(HttpStatusCode.Forbidden)]
    public async Task RefusedToken_IsLoggedAsAnErrorWithoutTheToken_AndNotRetried(HttpStatusCode status)
    {
        var github = new FakeGitHubHandler { Status = status };
        var token = NewToken();
        await using var api = WithRealTrigger(github, token);
        var (workspace, client) = await CreateWorkspaceAsync(api);

        await client.CreateCategoryAsync(workspace.Id, "Zupy");

        await WaitForAsync(() => github.Requests.Count >= 1);
        await WaitForAsync(() => factory.Logs.Events.Any(e => e.Contains(workspace.Slug, StringComparison.Ordinal)
            && e.Contains($"{(int)status}", StringComparison.Ordinal)
            && e.Contains("refused", StringComparison.Ordinal)));
        await Task.Delay(Settle, Ct);

        github.Requests.Count.ShouldBe(1);
        factory.Logs.Events.ShouldAllBe(e => !e.Contains(token, StringComparison.Ordinal));
        var secretPart = token["github_pat_test_".Length..];
        factory.Logs.Events.ShouldAllBe(e => !e.Contains(secretPart, StringComparison.Ordinal));
    }

    [Fact]
    public async Task ServerError_IsRetried_WithoutTheTokenInLogs()
    {
        var github = new FakeGitHubHandler { Status = HttpStatusCode.BadGateway };
        var token = NewToken();
        await using var api = WithRealTrigger(github, token);
        var (workspace, client) = await CreateWorkspaceAsync(api);

        await client.CreateCategoryAsync(workspace.Id, "Zupy");
        await WaitForAsync(() => github.Requests.Count >= 1);
        github.Status = HttpStatusCode.NoContent;

        // Hangfire retries after its own back-off (tens of seconds), so only the scheduled retry is checked here.
        await WaitForAsync(() => RetryScheduled(api));
        factory.Logs.Events.ShouldAllBe(e => !e.Contains(token, StringComparison.Ordinal));
    }

    [Fact]
    public async Task WithoutToken_NothingIsScheduled()
    {
        var github = new FakeGitHubHandler();
        await using var api = WithRealTrigger(github, token: null);
        var (workspace, client) = await CreateWorkspaceAsync(api);

        await client.CreateCategoryAsync(workspace.Id, "Zupy");
        await Task.Delay(Settle, Ct);

        github.Requests.ShouldBeEmpty();
        var monitoring = api.Services.GetRequiredService<JobStorage>().GetMonitoringApi();
        (monitoring.ScheduledCount() + monitoring.EnqueuedCount("default") + monitoring.SucceededListCount()).ShouldBe(0);
    }

    private static string NewToken() => $"github_pat_test_{Guid.NewGuid():N}{Guid.NewGuid():N}";

    private static bool RetryScheduled(WebApplicationFactory<Program> api)
    {
        var monitoring = api.Services.GetRequiredService<JobStorage>().GetMonitoringApi();
        // The first run already happened, so a scheduled rebuild job now is the retry.
        return monitoring.ScheduledJobs(0, 10).Any(j => j.Value.Job?.Type == typeof(SiteRebuildJob));
    }

    private async Task<(Core.Entities.Workspaces.Workspace Workspace, HttpClient Client)> CreateWorkspaceAsync(
        WebApplicationFactory<Program> api)
    {
        var owner = await factory.CreateUserAsync();
        var workspace = await factory.CreateWorkspaceAsync(members: (owner, WorkspaceRole.Owner));
        var client = api.CreateClient();
        var accessToken = factory.Services.GetRequiredService<ITokenService>().CreateAccessToken(owner);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", accessToken.Token);
        return (workspace, client);
    }

    private WebApplicationFactory<Program> WithRealTrigger(FakeGitHubHandler github, string? token)
        => factory.WithWebHostBuilder(builder =>
        {
            builder.ConfigureAppConfiguration(config => config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["SiteRebuild:GitHubToken"] = token,
                ["SiteRebuild:ApiBaseUrl"] = "https://api.github.test/",
                ["SiteRebuild:Delay"] = Delay.ToString(),
                // Its own Hangfire tables: the shared host's server never takes these jobs.
                ["BackgroundJobs:Schema"] = $"hangfire_{Guid.NewGuid():N}"[..20],
                ["BackgroundJobs:PollInterval"] = "00:00:01"
            }));
            builder.ConfigureTestServices(services =>
            {
                services.AddScoped<ISiteRebuildTrigger, SiteRebuildTrigger>();
                services.AddHttpClient<GitHubWorkflowClient>().ConfigurePrimaryHttpMessageHandler(() => github);
            });
        });

    private static async Task WaitForAsync(Func<bool> condition)
    {
        var stopwatch = Stopwatch.StartNew();
        while (!condition())
        {
            stopwatch.Elapsed.ShouldBeLessThan(Timeout, "The condition was not met in time.");
            await Task.Delay(TimeSpan.FromMilliseconds(200), Ct);
        }
    }
}

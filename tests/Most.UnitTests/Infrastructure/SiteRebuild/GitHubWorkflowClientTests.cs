using System.Net;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Most.Infrastructure.Integrations.SiteRebuild;

namespace Most.UnitTests.Infrastructure.SiteRebuild;

/// <summary>The <c>workflow_dispatch</c> call: its shape, and that the token reaches no log or exception.</summary>
public sealed class GitHubWorkflowClientTests
{
    private const string Token = "github_pat_unit_0123456789abcdefghijklmnopqrstuvwxyz";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Dispatch_PostsTheWorkflowOnMasterWithTheWorkspace_AndTheTokenOnlyInTheHeader()
    {
        var github = new Handler(HttpStatusCode.NoContent);
        var logger = new ListLogger();

        await Client(github, logger).DispatchAsync("rondelek", Ct);

        github.Request.ShouldNotBeNull();
        github.Request.Method.ShouldBe(HttpMethod.Post);
        github.Request.RequestUri!.ToString().ShouldBe("https://api.github.test/repos/Grzes88/MOST/actions/workflows/blog.yml/dispatches");
        github.Request.Headers.Authorization!.ToString().ShouldBe($"Bearer {Token}");
        github.Request.Headers.GetValues("X-GitHub-Api-Version").ShouldBe([GitHubWorkflowClient.ApiVersion]);
        github.Body.ShouldBe("""{"ref":"master","inputs":{"workspace":"rondelek"}}""");
        logger.Entries.ShouldHaveSingleItem().Level.ShouldBe(LogLevel.Information);
        logger.Entries.ShouldAllBe(e => !e.Text.Contains(Token, StringComparison.Ordinal));
    }

    [Theory]
    [InlineData(HttpStatusCode.Unauthorized)]
    [InlineData(HttpStatusCode.Forbidden)]
    public async Task RefusedToken_IsAnErrorInTheLog_WithoutTheToken_AndDoesNotThrow(HttpStatusCode status)
    {
        var logger = new ListLogger();

        await Client(new Handler(status), logger).DispatchAsync("rondelek", Ct);

        var entry = logger.Entries.ShouldHaveSingleItem();
        entry.Level.ShouldBe(LogLevel.Error);
        entry.Text.ShouldContain(((int)status).ToString(System.Globalization.CultureInfo.InvariantCulture));
        entry.Text.ShouldContain("rondelek");
        entry.Text.ShouldNotContain(Token);
        entry.Text.ShouldNotContain(Token["github_pat_".Length..]);
    }

    [Theory]
    [InlineData(HttpStatusCode.InternalServerError)]
    [InlineData(HttpStatusCode.BadGateway)]
    [InlineData(HttpStatusCode.TooManyRequests)]
    [InlineData(HttpStatusCode.NotFound)]
    public async Task OtherFailures_Throw_SoHangfireRetries_WithoutTheToken(HttpStatusCode status)
    {
        var logger = new ListLogger();

        var exception = await Should.ThrowAsync<HttpRequestException>(() => Client(new Handler(status), logger).DispatchAsync("rondelek", Ct));

        exception.StatusCode.ShouldBe(status);
        exception.ToString().ShouldNotContain(Token);
        logger.Entries.ShouldHaveSingleItem().Level.ShouldBe(LogLevel.Warning);
        logger.Entries.ShouldAllBe(e => !e.Text.Contains(Token, StringComparison.Ordinal));
    }

    [Fact]
    public void Options_WithoutToken_AreNotConfigured()
    {
        new SiteRebuildOptions().IsConfigured.ShouldBeFalse();
        new SiteRebuildOptions { GitHubToken = " " }.IsConfigured.ShouldBeFalse();
        new SiteRebuildOptions { GitHubToken = Token }.IsConfigured.ShouldBeTrue();
        new SiteRebuildOptions().Ref.ShouldBe("master");
        new SiteRebuildOptions().Workflow.ShouldBe("blog.yml");
    }

    private static GitHubWorkflowClient Client(Handler handler, ListLogger logger)
        => new(
            new HttpClient(handler) { BaseAddress = new Uri("https://api.github.test/") },
            Options.Create(new SiteRebuildOptions { GitHubToken = Token }),
            logger);

    private sealed class Handler(HttpStatusCode status) : HttpMessageHandler
    {
        public HttpRequestMessage? Request { get; private set; }

        public string? Body { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Request = request;
            Body = request.Content is null ? null : await request.Content.ReadAsStringAsync(cancellationToken);
            return new HttpResponseMessage(status) { Content = new StringContent("{\"message\":\"Bad credentials\"}") };
        }
    }

    private sealed class ListLogger : ILogger<GitHubWorkflowClient>
    {
        public List<(LogLevel Level, string Text)> Entries { get; } = [];

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            // The message and every structured value, as a sink would store them.
            var values = state is IEnumerable<KeyValuePair<string, object?>> pairs
                ? string.Join(" ", pairs.Select(p => $"{p.Key}={p.Value}"))
                : string.Empty;
            Entries.Add((logLevel, $"{formatter(state, exception)} {values} {exception}"));
        }
    }
}

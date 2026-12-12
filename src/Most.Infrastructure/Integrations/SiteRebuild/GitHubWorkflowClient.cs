using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Most.Infrastructure.Integrations.SiteRebuild;

/// <summary>
/// <c>workflow_dispatch</c> of the blog workflow through the GitHub REST API. The token goes only into the
/// <c>Authorization</c> header of this request: never into a log, an exception or an error response.
/// </summary>
public sealed partial class GitHubWorkflowClient(
    HttpClient http,
    IOptions<SiteRebuildOptions> options,
    ILogger<GitHubWorkflowClient> logger)
{
    public const string ApiVersion = "2022-11-28";

    /// <summary>
    /// 2xx: done. 401/403: an expired, revoked or too narrow token; logged as an error and not retried (retrying
    /// cannot help). Anything else throws, so Hangfire retries.
    /// </summary>
    public async Task DispatchAsync(string workspaceSlug, CancellationToken cancellationToken)
    {
        var settings = options.Value;
        using var request = new HttpRequestMessage(
            HttpMethod.Post,
            new Uri($"repos/{settings.Repository}/actions/workflows/{settings.Workflow}/dispatches", UriKind.Relative));
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", settings.GitHubToken);
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));
        request.Headers.Add("X-GitHub-Api-Version", ApiVersion);
        request.Content = JsonContent.Create(new DispatchBody(settings.Ref, new DispatchInputs(workspaceSlug)));

        using var response = await http.SendAsync(request, cancellationToken);
        var status = (int)response.StatusCode;

        if (response.IsSuccessStatusCode)
        {
            LogDispatched(workspaceSlug, settings.Workflow, settings.Ref);
            return;
        }

        if (response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
        {
            LogTokenRefused(workspaceSlug, status);
            return;
        }

        LogFailed(workspaceSlug, status);
        throw new HttpRequestException($"GitHub answered {status} to the site rebuild of workspace '{workspaceSlug}'.", null, response.StatusCode);
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Site rebuild of {WorkspaceSlug} started ({Workflow} on {Ref}).")]
    private partial void LogDispatched(string workspaceSlug, string workflow, string @ref);

    [LoggerMessage(
        Level = LogLevel.Error,
        Message = "GitHub refused the site rebuild of {WorkspaceSlug} with {StatusCode}: the token is expired, revoked or lacks Actions: write (docs/deploy.md).")]
    private partial void LogTokenRefused(string workspaceSlug, int statusCode);

    [LoggerMessage(Level = LogLevel.Warning, Message = "GitHub answered {StatusCode} to the site rebuild of {WorkspaceSlug}; Hangfire retries it.")]
    private partial void LogFailed(string workspaceSlug, int statusCode);

    private sealed record DispatchBody(string Ref, DispatchInputs Inputs);

    private sealed record DispatchInputs(string Workspace);
}

using System.Collections.Concurrent;
using System.Net;

namespace Most.IntegrationTests.Fakes;

/// <summary>The GitHub API for the rebuild tests: records each request and answers with <see cref="Status"/>.</summary>
public sealed class FakeGitHubHandler : HttpMessageHandler
{
    private readonly ConcurrentQueue<RecordedRequest> _requests = new();

    public HttpStatusCode Status { get; set; } = HttpStatusCode.NoContent;

    public IReadOnlyCollection<RecordedRequest> Requests => _requests;

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var body = request.Content is null ? string.Empty : await request.Content.ReadAsStringAsync(cancellationToken);
        _requests.Enqueue(new RecordedRequest(request.Method, request.RequestUri!, request.Headers.Authorization?.ToString(), body));
        return new HttpResponseMessage(Status) { Content = new StringContent("{\"message\":\"test\"}") };
    }

    public sealed record RecordedRequest(HttpMethod Method, Uri Uri, string? Authorization, string Body);
}

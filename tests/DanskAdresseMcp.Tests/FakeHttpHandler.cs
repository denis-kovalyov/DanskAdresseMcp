using System.Net;
using System.Text;
using DanskAdresseMcp.Dawa;

namespace DanskAdresseMcp.Tests;

/// <summary>Records requests and answers them from a delegate, so no test calls a real API.</summary>
internal sealed class FakeHttpHandler(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> respond)
    : HttpMessageHandler
{
    public List<HttpRequestMessage> Requests { get; } = [];

    public static FakeHttpHandler Always(HttpStatusCode status, string body, string mediaType = "application/json") =>
        new((_, _) => Task.FromResult(Response(status, body, mediaType)));

    /// <summary>Never answers; only cancellation ends the request.</summary>
    public static FakeHttpHandler Hanging() =>
        new(async (_, ct) =>
        {
            var never = new TaskCompletionSource<HttpResponseMessage>(TaskCreationOptions.RunContinuationsAsynchronously);
            using var registration = ct.Register(() => never.TrySetCanceled(ct));
            return await never.Task;
        });

    public static FakeHttpHandler Unreachable() =>
        new((_, _) => Task.FromException<HttpResponseMessage>(new HttpRequestException("No such host is known.")));

    /// <summary>Answers each request from the first route whose text occurs in the URL; an unknown URL fails the test.</summary>
    public static FakeHttpHandler Routes(params (string UrlContains, HttpStatusCode Status, string Body)[] routes) =>
        new((request, _) =>
        {
            var url = request.RequestUri!.AbsoluteUri;
            foreach (var (part, status, body) in routes)
                if (url.Contains(part, StringComparison.Ordinal))
                    return Task.FromResult(Response(status, body));
            return Task.FromException<HttpResponseMessage>(new InvalidOperationException($"No fake route for {url}"));
        });

    public static HttpResponseMessage Response(HttpStatusCode status, string body, string mediaType = "application/json") =>
        new(status) { Content = new StringContent(body, Encoding.UTF8, mediaType) };

    /// <summary>A DawaClient over this handler, configured like the real one.</summary>
    public DawaClient CreateDawaClient() => new(new HttpClient(this) { BaseAddress = DawaClient.BaseAddress });

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        Requests.Add(request);
        return respond(request, cancellationToken);
    }
}

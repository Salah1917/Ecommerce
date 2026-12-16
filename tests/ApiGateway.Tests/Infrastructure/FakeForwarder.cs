using System.Net;
using System.Text;
using System.Text.Json;
using Yarp.ReverseProxy.Forwarder;

namespace ApiGateway.Tests.Infrastructure;

public sealed record ForwardedRequest(
    string Destination,
    string Method,
    string PathAndQuery,
    IReadOnlyDictionary<string, string> Headers);

/// <summary>
/// Captures what YARP would send to a real downstream service. Tests assert on
/// the destination host and the headers added by the gateway's transform.
/// </summary>
public sealed class ForwarderRecorder
{
    private readonly object _gate = new();
    private readonly List<ForwardedRequest> _requests = [];

    public Func<ForwardedRequest, HttpResponseMessage>? Responder { get; set; }

    public IReadOnlyList<ForwardedRequest> Requests
    {
        get
        {
            lock (_gate)
            {
                return _requests.ToList();
            }
        }
    }

    public ForwardedRequest LastRequest => Requests[^1];

    internal HttpResponseMessage Forward(ForwardedRequest request)
    {
        lock (_gate)
        {
            _requests.Add(request);
        }

        if (Responder is not null)
        {
            return Responder(request);
        }

        return new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(
                JsonSerializer.Serialize(new { service = request.Destination }),
                Encoding.UTF8,
                "application/json")
        };
    }
}

public sealed class FakeForwarderHttpClientFactory : IForwarderHttpClientFactory
{
    private readonly ForwarderRecorder _recorder;

    public FakeForwarderHttpClientFactory(ForwarderRecorder recorder)
    {
        _recorder = recorder;
    }

    public HttpMessageInvoker CreateClient(ForwarderHttpClientContext context) =>
        new(new FakeHandler(_recorder));

    private sealed class FakeHandler : HttpMessageHandler
    {
        private readonly ForwarderRecorder _recorder;

        public FakeHandler(ForwarderRecorder recorder)
        {
            _recorder = recorder;
        }

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            var headers = request.Headers.ToDictionary(
                header => header.Key,
                header => string.Join(",", header.Value),
                StringComparer.OrdinalIgnoreCase);

            var forwarded = new ForwardedRequest(
                request.RequestUri!.Host,
                request.Method.Method,
                request.RequestUri.PathAndQuery,
                headers);

            var response = _recorder.Forward(forwarded);
            response.RequestMessage = request;

            return Task.FromResult(response);
        }
    }
}

public sealed class FakeHealthProbe : ApiGateway.Health.IGatewayHealthProbe
{
    public Dictionary<string, string> Services { get; } = new(StringComparer.Ordinal)
    {
        ["auth"] = "ok",
        ["user"] = "ok",
        ["product"] = "ok",
        ["cart"] = "ok",
        ["order"] = "ok",
        ["payment"] = "ok",
        ["notification"] = "ok",
        ["search"] = "ok",
        ["media"] = "ok"
    };

    public Task<IReadOnlyDictionary<string, string>> CheckAsync(
        CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyDictionary<string, string>>(Services);
}

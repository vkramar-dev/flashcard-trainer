using System.Net;
using System.Text;

namespace KramarDev.FlashcardTrainer.UnitTests;

internal sealed class FakeResendHandler : HttpMessageHandler
{
    public List<string> Bodies { get; } = [];

    public HttpStatusCode Status { get; set; } = HttpStatusCode.OK;

    public Action OnSend { get; set; }

    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        OnSend();
        Bodies.Add(await request.Content.ReadAsStringAsync(cancellationToken));
        return new HttpResponseMessage(Status)
        {
            Content = new StringContent(
                $$"""{"id":"{{Guid.NewGuid()}}"}""",
                Encoding.UTF8,
                "application/json")
        };
    }
}

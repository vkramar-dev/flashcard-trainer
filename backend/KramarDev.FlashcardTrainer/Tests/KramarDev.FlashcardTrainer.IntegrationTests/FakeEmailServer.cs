using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Json;

namespace KramarDev.FlashcardTrainer.IntegrationTests;

// Takes the place of the email service, so that no email leaves the tests.
public sealed class FakeEmailServer : HttpMessageHandler
{
    private readonly ConcurrentQueue<string> _messages = new ConcurrentQueue<string>();

    public int CountMessagesTo(string email)
    {
        return _messages.Count(message => message.Contains(email, StringComparison.Ordinal));
    }

    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request, CancellationToken cancellationToken)
    {
        _messages.Enqueue(await request.Content.ReadAsStringAsync(cancellationToken));
        return new HttpResponseMessage(HttpStatusCode.OK) { Content = JsonContent.Create(new { id = Guid.NewGuid() }) };
    }
}

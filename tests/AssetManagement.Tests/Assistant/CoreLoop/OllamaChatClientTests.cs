using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using AssetManagement.Application.Services.Assistant.Ollama;
using NUnit.Framework;

namespace AssetManagement.Tests.Assistant.CoreLoop
{
    [TestFixture]
    public class OllamaChatClientTests
    {
        [Test]
        public async Task ChatStream_ParsesNdjsonContentAndToolCalls()
        {
            var body = "{\"message\":{\"content\":\"Hi\"},\"done\":false}\n"
                       + "{\"message\":{\"tool_calls\":[{\"function\":{\"name\":\"read.echo\",\"arguments\":\"{}\"}}]},\"done\":true}\n";
            var handler = new StubHandler(HttpStatusCode.OK, body);
            var client = new OllamaChatClient(new OllamaOptions { BaseUrl = "http://ollama.test" }, handler);

            var chunks = new List<OllamaChatChunk>();
            await foreach (var chunk in client.ChatStreamAsync(
                new OllamaChatRequest { Model = "fast", Stream = true, Messages = new List<OllamaChatMessage>() },
                new OllamaTimeouts(5000, 5000, 5000),
                CancellationToken.None))
            {
                chunks.Add(chunk);
            }

            Assert.GreaterOrEqual(chunks.Count, 2);
            Assert.AreEqual("Hi", chunks[0].ContentDelta);
            Assert.IsNotNull(chunks[1].ToolCalls);
            Assert.AreEqual("read.echo", chunks[1].ToolCalls[0].Function.Name);
        }

        [Test]
        public void NonSuccessStatus_ThrowsUnreachable()
        {
            var handler = new StubHandler(HttpStatusCode.ServiceUnavailable, string.Empty);
            var client = new OllamaChatClient(new OllamaOptions { BaseUrl = "http://ollama.test" }, handler);
            Assert.ThrowsAsync<OllamaUnreachableException>(async () =>
            {
                await foreach (var _ in client.ChatStreamAsync(
                    new OllamaChatRequest { Model = "fast", Stream = true, Messages = new List<OllamaChatMessage>() },
                    new OllamaTimeouts(5000, 5000, 5000),
                    CancellationToken.None))
                {
                }
            });
        }

        [Test]
        public void ConnectTimeout_ThrowsUnreachable()
        {
            var handler = new SlowHandler();
            var client = new OllamaChatClient(new OllamaOptions { BaseUrl = "http://ollama.test" }, handler);
            Assert.ThrowsAsync<OllamaUnreachableException>(async () =>
            {
                await foreach (var _ in client.ChatStreamAsync(
                    new OllamaChatRequest { Model = "fast", Stream = true, Messages = new List<OllamaChatMessage>() },
                    new OllamaTimeouts(10, 5000, 5000),
                    CancellationToken.None))
                {
                }
            });
        }

        private sealed class StubHandler : HttpMessageHandler
        {
            private readonly HttpStatusCode _status;
            private readonly string _body;

            public StubHandler(HttpStatusCode status, string body)
            {
                _status = status;
                _body = body;
            }

            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                var response = new HttpResponseMessage(_status)
                {
                    Content = new StringContent(_body, Encoding.UTF8, "application/json")
                };
                return Task.FromResult(response);
            }
        }

        private sealed class SlowHandler : HttpMessageHandler
        {
            protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                await Task.Delay(500, cancellationToken).ConfigureAwait(false);
                return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(string.Empty) };
            }
        }
    }
}
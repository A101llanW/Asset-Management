using System;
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

        [Test]
        public void InvalidBaseUrl_ThrowsArgumentException()
        {
            Assert.Throws<ArgumentException>(() => new OllamaChatClient(new OllamaOptions { BaseUrl = "ftp://ollama.test" }));
            Assert.Throws<ArgumentException>(() => new OllamaChatClient(new OllamaOptions { BaseUrl = "http://" }));
        }

        [Test]
        public async Task ConcurrencyLease_ReleasedAfterConnectTimeout_AllowsSecondRequest()
        {
            var handler = new SlowHandler();
            var client = new OllamaChatClient(new OllamaOptions { BaseUrl = "http://ollama.test" }, handler);
            var request = new OllamaChatRequest
            {
                UserId = "user-lease-1",
                Model = "fast",
                Stream = true,
                Messages = new List<OllamaChatMessage>()
            };

            try
            {
                await foreach (var _ in client.ChatStreamAsync(request, new OllamaTimeouts(10, 5000, 5000), CancellationToken.None))
                {
                }
            }
            catch (OllamaUnreachableException)
            {
            }

            var body = "{\"message\":{\"content\":\"ok\"},\"done\":true}\n";
            var okHandler = new StubHandler(HttpStatusCode.OK, body);
            var client2 = new OllamaChatClient(new OllamaOptions { BaseUrl = "http://ollama.test" }, okHandler);
            var gotChunk = false;
            await foreach (var chunk in client2.ChatStreamAsync(request, new OllamaTimeouts(5000, 5000, 5000), CancellationToken.None))
            {
                if (chunk.ContentDelta == "ok")
                {
                    gotChunk = true;
                }
            }

            Assert.IsTrue(gotChunk);
        }

        [Test]
        public void ConcurrentInFlightRequest_BlockedForSameUser()
        {
            var gate = new System.Threading.ManualResetEventSlim(false);
            var handler = new GatedSlowHandler(gate);
            var client = new OllamaChatClient(new OllamaOptions { BaseUrl = "http://ollama.test" }, handler);
            var request = new OllamaChatRequest
            {
                UserId = "user-lease-2",
                Model = "fast",
                Stream = true,
                Messages = new List<OllamaChatMessage>()
            };

            var firstStarted = new System.Threading.Tasks.TaskCompletionSource<bool>();
            var secondError = new System.Threading.Tasks.TaskCompletionSource<Exception>();
            var firstTask = System.Threading.Tasks.Task.Run(async () =>
            {
                firstStarted.SetResult(true);
                await foreach (var _ in client.ChatStreamAsync(request, new OllamaTimeouts(5000, 5000, 5000), CancellationToken.None))
                {
                }
            });

            firstStarted.Task.Wait(2000);
            var secondTask = System.Threading.Tasks.Task.Run(async () =>
            {
                try
                {
                    await foreach (var _ in client.ChatStreamAsync(request, new OllamaTimeouts(5000, 5000, 5000), CancellationToken.None))
                    {
                    }
                }
                catch (Exception ex)
                {
                    secondError.TrySetResult(ex);
                }
            });

            System.Threading.Thread.Sleep(50);
            Assert.IsTrue(secondError.Task.IsCompleted);
            Assert.IsInstanceOf<OllamaUnreachableException>(secondError.Task.Result);
            gate.Set();
            firstTask.Wait(5000);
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

        private sealed class GatedSlowHandler : HttpMessageHandler
        {
            private readonly System.Threading.ManualResetEventSlim _gate;

            public GatedSlowHandler(System.Threading.ManualResetEventSlim gate)
            {
                _gate = gate;
            }

            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                _gate.Wait(cancellationToken);
                var body = "{\"message\":{\"content\":\"done\"},\"done\":true}\n";
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent(body, Encoding.UTF8, "application/json")
                });
            }
        }
    }
}
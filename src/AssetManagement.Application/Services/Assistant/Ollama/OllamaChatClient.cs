using System;
using System.Collections.Generic;
using System.IO;
using System.Net.Http;
using System.Runtime.CompilerServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace AssetManagement.Application.Services.Assistant.Ollama
{
    public sealed class OllamaChatClient : IOllamaChatClient, IDisposable
    {
        private readonly HttpClient _httpClient;
        private readonly string _baseUrl;
        private readonly OllamaOptions _options;
        private readonly bool _ownsClient;

        public OllamaChatClient(OllamaOptions options)
            : this(options, null, ownsClient: true)
        {
        }

        public OllamaChatClient(OllamaOptions options, HttpMessageHandler handler, bool ownsClient = true)
        {
            _options = options ?? throw new ArgumentNullException(nameof(options));
            _baseUrl = OllamaEndpoint.NormalizeAndValidate(options.BaseUrl);
            _ownsClient = ownsClient;
            if (handler == null)
            {
                handler = new HttpClientHandler
                {
                    AllowAutoRedirect = false,
                    UseCookies = false
                };
            }

            _httpClient = new HttpClient(handler);
            _httpClient.Timeout = Timeout.InfiniteTimeSpan;
        }

        public async Task<bool> IsReachableAsync(CancellationToken cancellationToken)
        {
            using (var timeout = CreateTimeout(_options.ConnectTimeoutMs, cancellationToken))
            {
                try
                {
                    using (var response = await _httpClient.GetAsync(_baseUrl + "/api/tags", timeout.Token).ConfigureAwait(false))
                    {
                        return response.IsSuccessStatusCode;
                    }
                }
                catch
                {
                    return false;
                }
            }
        }

        public async IAsyncEnumerable<OllamaChatChunk> ChatStreamAsync(
            OllamaChatRequest request,
            OllamaTimeouts timeouts,
            [EnumeratorCancellation] CancellationToken cancellationToken)
        {
            if (request == null)
            {
                throw new ArgumentNullException(nameof(request));
            }

            timeouts = timeouts ?? new OllamaTimeouts(_options.ConnectTimeoutMs, _options.IdleTimeoutMs, _options.TurnTimeoutMs);

            if (!OllamaInFlightLease.TryAcquire(request.UserId))
            {
                throw OllamaFailureSanitizer.Unreachable("Another Ollama request is already in progress for this user.");
            }

            try
            {
                using (var turnTimeout = CreateTimeout(timeouts.TurnTimeoutMs, cancellationToken))
                {
                    HttpResponseMessage response;
                    try
                    {
                        using (var connectTimeout = CreateTimeout(timeouts.ConnectTimeoutMs, turnTimeout.Token))
                        {
                            var payload = JsonConvert.SerializeObject(new
                            {
                                model = request.Model,
                                stream = true,
                                messages = request.Messages,
                                tools = request.Tools
                            });
                            using (var content = new StringContent(payload, Encoding.UTF8, "application/json"))
                            using (var httpRequest = new HttpRequestMessage(HttpMethod.Post, _baseUrl + "/api/chat") { Content = content })
                            {
                                response = await _httpClient.SendAsync(
                                    httpRequest,
                                    HttpCompletionOption.ResponseHeadersRead,
                                    connectTimeout.Token).ConfigureAwait(false);
                            }
                        }
                    }
                    catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
                    {
                        throw OllamaFailureSanitizer.Unreachable("Ollama connect timed out.");
                    }
                    catch (OllamaUnreachableException)
                    {
                        throw;
                    }
                    catch (Exception)
                    {
                        throw OllamaFailureSanitizer.Unreachable("Ollama is unreachable.");
                    }

                    using (response)
                    {
                        if (!response.IsSuccessStatusCode)
                        {
                            throw OllamaFailureSanitizer.Unreachable("Ollama returned HTTP " + (int)response.StatusCode + ".");
                        }

                        var rawStream = await response.Content.ReadAsStreamAsync(turnTimeout.Token).ConfigureAwait(false);
                        using (var stream = new OllamaResponseSizeLimitStream(rawStream, _options.MaxResponseBytes))
                        using (var reader = new StreamReader(stream, Encoding.UTF8))
                        {
                            while (true)
                            {
                                string line;
                                using (var idleTimeout = CreateTimeout(timeouts.IdleTimeoutMs, turnTimeout.Token))
                                {
                                    try
                                    {
                                        line = await reader.ReadLineAsync(idleTimeout.Token).ConfigureAwait(false);
                                    }
                                    catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
                                    {
                                        throw OllamaFailureSanitizer.Unreachable("Ollama idle timeout.");
                                    }
                                    catch (OllamaUnreachableException)
                                    {
                                        throw;
                                    }
                                }

                                if (line == null)
                                {
                                    yield break;
                                }

                                if (string.IsNullOrWhiteSpace(line))
                                {
                                    continue;
                                }

                                foreach (var chunk in ParseLine(line))
                                {
                                    yield return chunk;
                                }
                            }
                        }
                    }
                }
            }
            finally
            {
                OllamaInFlightLease.Release(request.UserId);
            }
        }

        private static IEnumerable<OllamaChatChunk> ParseLine(string line)
        {
            JObject json;
            try
            {
                json = JObject.Parse(line);
            }
            catch (JsonException)
            {
                yield break;
            }

            var done = json.Value<bool?>("done") == true;
            var message = json["message"] as JObject;
            var contentDelta = message?.Value<string>("content");
            var toolCalls = ParseToolCalls(message);

            if (!string.IsNullOrEmpty(contentDelta) || toolCalls != null || done)
            {
                yield return new OllamaChatChunk
                {
                    ContentDelta = contentDelta,
                    ToolCalls = toolCalls,
                    Done = done
                };
            }
        }

        private static IReadOnlyList<OllamaToolCall> ParseToolCalls(JObject message)
        {
            var array = message?["tool_calls"] as JArray;
            if (array == null || array.Count == 0)
            {
                return null;
            }

            var list = new List<OllamaToolCall>();
            foreach (var item in array)
            {
                var fn = item["function"] as JObject;
                if (fn == null)
                {
                    continue;
                }

                list.Add(new OllamaToolCall
                {
                    Function = new OllamaFunction
                    {
                        Name = fn.Value<string>("name"),
                        Arguments = SerializeToolArguments(fn["arguments"])
                    }
                });
            }

            return list.Count == 0 ? null : list;
        }

        private static string SerializeToolArguments(JToken argumentsToken)
        {
            if (argumentsToken == null || argumentsToken.Type == JTokenType.Null)
            {
                return "{}";
            }

            if (argumentsToken.Type == JTokenType.String)
            {
                return argumentsToken.Value<string>() ?? "{}";
            }

            return argumentsToken.ToString(Formatting.None);
        }

        private static CancellationTokenSource CreateTimeout(int milliseconds, CancellationToken outer)
        {
            var source = CancellationTokenSource.CreateLinkedTokenSource(outer);
            source.CancelAfter(milliseconds);
            return source;
        }

        public void Dispose()
        {
            if (_ownsClient)
            {
                _httpClient.Dispose();
            }
        }
    }
}
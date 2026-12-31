using System.ClientModel.Primitives;
using System.Net;
using System.Text;
using System.Text.Json;
using Dara.BuildingBlocks.Infrastructure.Outbound;
using Dara.Modules.Groups.Application.AgentRuns.Planning;
using Dara.Modules.Groups.Infrastructure.AgentRuns.Planning;
using Dara.Modules.Groups.Infrastructure.AgentRuns.Planning.Providers;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using static Dara.Modules.Groups.IntegrationTests.Generation.GenerationSamples;

namespace Dara.Modules.Groups.IntegrationTests.Generation;

// what the cloud of openai would get, without a key and without the network
public class OpenAiCloudTests
{
    private const string Thought = "encrypted-thought";

    [Fact]
    public async Task CloudStoresNothingAndGetsItsReasoningBack()
    {
        var cloud = new Cloud(
            Response($$"""{"type":"reasoning","id":"rs_1","summary":[],"encrypted_content":"{{Thought}}"}""",
                """{"type":"function_call","id":"fc_1","call_id":"call_1","name":"BobsPhone_Battery_GetLevel","arguments":"{}","status":"completed"}"""),
            Response("""{"type":"message","id":"msg_1","role":"assistant","status":"completed","content":[{"type":"output_text","text":"done","annotations":[]}]}"""));

        var generated = Assert.IsType<PlanGenerated>(await GenerateAsync(cloud));

        Assert.Equal("Battery.GetLevel", Assert.Single(generated.Calls).ToolId.MethodKey);
        Assert.Equal(["https://api.openai.com/v1/responses", "https://api.openai.com/v1/responses"], cloud.Requests.Select(r => r.Url));
        Assert.All(cloud.Requests, r => Assert.False(r.Body.GetProperty("store").GetBoolean()));
        var input = cloud.Requests[1].Body.GetProperty("input").EnumerateArray().ToList();
        Assert.Contains(input, i => TypeOf(i) == "reasoning" && i.GetProperty("encrypted_content").GetString() == Thought);
        Assert.Contains(input, i => TypeOf(i) == "function_call_output" && i.GetProperty("call_id").GetString() == "call_1");
    }

    private static async Task<PlanGenerationResult> GenerateAsync(Cloud cloud)
    {
        using var http = new HttpClient(cloud);
        var provider = new OpenAiChatClientProvider(
            new OutboundHttpHandlerFactory(new OutboundAddressPolicy(OutboundOptions.None), NullLogger<OutboundHttpHandlerFactory>.Instance), new HttpClientPipelineTransport(http));
        var generator = new ExecutionPlanGenerator([provider], new ExecutionPlanGeneratorOptions(), new FakeTimeProvider(), NullLogger<ExecutionPlanGenerator>.Instance);
        var request = Request(provider: OpenAiChatClientProvider.Name, model: "gpt-test");

        return await generator.GenerateAsync(request with { Configuration = request.Configuration with { Endpoint = null } },
            TestContext.Current.CancellationToken);
    }

    private static string? TypeOf(JsonElement item)
    {
        return item.TryGetProperty("type", out var type) ? type.GetString() : null;
    }

    private static string Response(params string[] output)
    {
        return $$"""
            {"id":"resp_1","object":"response","created_at":1,"status":"completed","model":"gpt-test","output":[{{string.Join(",", output)}}],
            "parallel_tool_calls":true,"tool_choice":"auto","tools":[],
            "usage":{"input_tokens":1,"input_tokens_details":{"cached_tokens":0},"output_tokens":1,"output_tokens_details":{"reasoning_tokens":0},"total_tokens":2} }
            """;
    }

    // answers with the given responses in order and keeps what it was sent
    private sealed class Cloud : HttpMessageHandler
    {
        private readonly Queue<string> _responses;

        public List<(string Url, JsonElement Body)> Requests { get; } = new();

        public Cloud(params string[] responses)
        {
            _responses = new Queue<string>(responses);
        }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var body = await request.Content!.ReadAsStringAsync(cancellationToken);
            Requests.Add((request.RequestUri!.ToString(), JsonSerializer.Deserialize<JsonElement>(body)));

            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(_responses.Dequeue(), Encoding.UTF8, "application/json") };
        }
    }
}

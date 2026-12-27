using AutonomiaSaaS.Modules.AgentRuntime.Models;

namespace AutonomiaSaaS.Modules.AgentRuntime;

/// <summary>
/// Cliente local/CI: devolve uma landing page HTML sem chamar a Anthropic.
/// </summary>
public sealed class FakeAnthropicClient : IAnthropicClient
{
    public Task<AnthropicMessagesResponse> SendAsync(
        AnthropicMessagesRequest request,
        CancellationToken cancellationToken = default)
    {
        var description = request.Messages.FirstOrDefault()?.Content ?? "negócio";
        var encoded = System.Net.WebUtility.HtmlEncode(description);
        var text =
            "Sua landing page está pronta\n---\n" +
            "<!DOCTYPE html><html lang=\"pt-BR\"><head><meta charset=\"utf-8\"><title>Landing page</title></head>" +
            $"<body><h1>Sua landing page está pronta</h1><p>{encoded}</p></body></html>";

        var response = new AnthropicMessagesResponse(
            Id: "fake-msg",
            Model: request.Model,
            Content: [new AnthropicContentBlock("text", text)],
            Usage: new AnthropicUsage(120, 240),
            StopReason: "end_turn");

        return Task.FromResult(response);
    }
}

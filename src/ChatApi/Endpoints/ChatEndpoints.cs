using System.Text.Json;
using ChatApi.AgentRuntime;
using ChatApi.History;

namespace ChatApi.Endpoints;

public static class ChatEndpoints
{
    public static void MapChatEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/threads");

        group.MapPost("/", () =>
        {
            // Threads are lazily materialised on first message. Just mint an id.
            var threadId = Guid.NewGuid().ToString("n");
            return Results.Ok(new { threadId });
        });

        group.MapGet("/{threadId}/messages", async (
            string threadId,
            CosmosChatHistoryProvider history,
            CancellationToken ct) =>
        {
            var msgs = await history.GetMessagesAsync(threadId, ct);
            var dto = msgs.Select(m => new
            {
                id = m.MessageId,
                role = m.Role.Value,
                content = m.Text,
                createdAt = m.CreatedAt
            });
            return Results.Ok(dto);
        });

        group.MapPost("/{threadId}/messages", async (
            string threadId,
            SendMessageRequest body,
            ChatAgentFactory factory,
            HttpContext http,
            CancellationToken ct) =>
        {
            if (string.IsNullOrWhiteSpace(body?.Content))
            {
                return Results.BadRequest(new { error = "Content is required." });
            }

            http.Response.Headers.ContentType = "text/event-stream";
            http.Response.Headers.CacheControl = "no-cache";
            http.Response.Headers["X-Accel-Buffering"] = "no";

            var agent = factory.Get();
            var session = await factory.OpenSessionAsync(threadId, ct);

            await foreach (var update in agent.RunStreamingAsync(body.Content, session, options: null, ct))
            {
                if (string.IsNullOrEmpty(update.Text)) continue;

                var payload = JsonSerializer.Serialize(new { delta = update.Text });
                await http.Response.WriteAsync($"data: {payload}\n\n", ct);
                await http.Response.Body.FlushAsync(ct);
            }

            await http.Response.WriteAsync("event: done\ndata: {}\n\n", ct);
            await http.Response.Body.FlushAsync(ct);

            return Results.Empty;
        });
    }

    public sealed record SendMessageRequest(string Content);
}

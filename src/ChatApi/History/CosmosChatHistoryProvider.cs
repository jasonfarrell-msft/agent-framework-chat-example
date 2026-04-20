using System.Net;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Agents.AI;
using Microsoft.Azure.Cosmos;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;

namespace ChatApi.History;

/// <summary>
/// Persists chat history to an Azure Cosmos DB SQL container partitioned by <c>/threadId</c>.
/// One Cosmos document per <see cref="ChatMessage"/>.
/// </summary>
public sealed class CosmosChatHistoryProvider(Container container, ILogger<CosmosChatHistoryProvider> log)
    : ChatHistoryProvider
{
    public const string ThreadIdStateKey = "threadId";

    /// <summary>Loads all prior messages for the conversation, in send order.</summary>
    public async Task<IReadOnlyList<ChatMessage>> GetMessagesAsync(string threadId, CancellationToken ct)
    {
        var query = new QueryDefinition(
            "SELECT * FROM c WHERE c.threadId = @tid ORDER BY c.sequence ASC")
            .WithParameter("@tid", threadId);

        var iter = container.GetItemQueryIterator<MessageDoc>(
            query,
            requestOptions: new QueryRequestOptions { PartitionKey = new PartitionKey(threadId) });

        var result = new List<ChatMessage>();
        while (iter.HasMoreResults)
        {
            foreach (var doc in await iter.ReadNextAsync(ct))
            {
                result.Add(new ChatMessage(new ChatRole(doc.Role), doc.Text ?? string.Empty)
                {
                    MessageId = doc.Id,
                    AuthorName = doc.AuthorName,
                    CreatedAt = doc.CreatedAt
                });
            }
        }
        return result;
    }

    protected override async ValueTask<IEnumerable<ChatMessage>> ProvideChatHistoryAsync(
        InvokingContext context, CancellationToken cancellationToken)
    {
        var threadId = context.Session is null ? null : GetThreadId(context.Session);
        if (threadId is null) return [];
        var prior = await GetMessagesAsync(threadId, cancellationToken);
        log.LogDebug("Loaded {Count} historical messages for {ThreadId}", prior.Count, threadId);
        return prior;
    }

    protected override async ValueTask StoreChatHistoryAsync(
        InvokedContext context, CancellationToken cancellationToken)
    {
        if (context.InvokeException is not null) return;

        var threadId = context.Session is null ? null : GetThreadId(context.Session);
        if (threadId is null) return;

        var sequenceBase = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        var i = 0;

        var messages = (context.RequestMessages ?? [])
            .Concat(context.ResponseMessages ?? []);

        foreach (var msg in messages)
        {
            var doc = new MessageDoc
            {
                Id = string.IsNullOrEmpty(msg.MessageId) ? Guid.NewGuid().ToString("n") : msg.MessageId,
                ThreadId = threadId,
                Role = msg.Role.Value,
                AuthorName = msg.AuthorName,
                Text = msg.Text,
                CreatedAt = msg.CreatedAt ?? DateTimeOffset.UtcNow,
                Sequence = sequenceBase + i++
            };

            try
            {
                await container.UpsertItemAsync(
                    doc,
                    new PartitionKey(threadId),
                    cancellationToken: cancellationToken);
            }
            catch (CosmosException ex) when (ex.StatusCode == HttpStatusCode.Conflict)
            {
                // Another writer beat us; safe to ignore.
            }
        }
    }

    private static string? GetThreadId(AgentSession session) =>
        session is not null
        && session.StateBag.TryGetValue<string>(ThreadIdStateKey, out var s, jsonSerializerOptions: null)
            ? s
            : null;

    private sealed class MessageDoc
    {
        [JsonPropertyName("id")]         public string Id { get; set; } = string.Empty;
        [JsonPropertyName("threadId")]   public string ThreadId { get; set; } = string.Empty;
        [JsonPropertyName("role")]       public string Role { get; set; } = "user";
        [JsonPropertyName("authorName")] public string? AuthorName { get; set; }
        [JsonPropertyName("text")]       public string? Text { get; set; }
        [JsonPropertyName("createdAt")]  public DateTimeOffset CreatedAt { get; set; }
        [JsonPropertyName("sequence")]   public long Sequence { get; set; }
    }
}

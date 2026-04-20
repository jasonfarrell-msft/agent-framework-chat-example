using Azure.AI.Extensions.OpenAI;
using Azure.AI.Projects;
using Azure.Core;
using ChatApi.History;
using ChatApi.Options;
using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Options;

namespace ChatApi.AgentRuntime;

/// <summary>
/// Builds a <see cref="ChatClientAgent"/> bound to Microsoft Foundry
/// (Responses API with server-side storage disabled) and the
/// <see cref="CosmosChatHistoryProvider"/>.
/// </summary>
public sealed class ChatAgentFactory(
    IOptions<FoundryOptions> foundryOptions,
    TokenCredential credential,
    CosmosChatHistoryProvider historyProvider,
    ILoggerFactory loggerFactory,
    IServiceProvider services)
{
    private readonly FoundryOptions _foundry = foundryOptions.Value;
    private ChatClientAgent? _cached;

    public ChatClientAgent Get()
    {
        if (_cached is not null) return _cached;

        var projectClient = new AIProjectClient(new Uri(_foundry.ProjectEndpoint), credential);

        // Use the Foundry-provided wrapper that disables server-side response storage,
        // so our CosmosChatHistoryProvider is the sole owner of chat history.
        var responsesClient = projectClient.ProjectOpenAIClient.GetProjectResponsesClient();
#pragma warning disable MAAI001 // experimental Foundry helper for disabling server-side response storage
        IChatClient chatClient = responsesClient.AsIChatClientWithStoredOutputDisabled(
            _foundry.ModelDeployment,
            includeReasoningEncryptedContent: false);
#pragma warning restore MAAI001

        var options = new ChatClientAgentOptions
        {
            Name = "ChatPocAgent",
            Description = "POC chat assistant",
            ChatHistoryProvider = historyProvider,
            ChatOptions = new ChatOptions
            {
                ModelId = _foundry.ModelDeployment,
                Instructions =
                    "You are a concise, helpful assistant for a chat application proof-of-concept. " +
                    "Answer in markdown when helpful."
            }
        };

        _cached = new ChatClientAgent(chatClient, options, loggerFactory, services);

        return _cached;
    }

    /// <summary>Creates an <see cref="AgentSession"/> bound to a thread id.</summary>
    public async Task<AgentSession> OpenSessionAsync(string threadId, CancellationToken ct)
    {
        var agent = Get();
        var session = await agent.CreateSessionAsync(ct);
        session.StateBag.SetValue(CosmosChatHistoryProvider.ThreadIdStateKey, threadId, jsonSerializerOptions: null);
        return session;
    }
}

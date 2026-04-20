using Azure.Core;
using Azure.Identity;
using ChatApi.AgentRuntime;
using ChatApi.Endpoints;
using ChatApi.History;
using ChatApi.Options;
using Microsoft.Azure.Cosmos;

var builder = WebApplication.CreateBuilder(args);

// ---- Configuration ----
builder.Services.Configure<FoundryOptions>(builder.Configuration.GetSection(FoundryOptions.SectionName));
builder.Services.Configure<CosmosOptions>(builder.Configuration.GetSection(CosmosOptions.SectionName));

// ---- Telemetry ----
builder.Services.AddApplicationInsightsTelemetry();
builder.Logging.AddSimpleConsole(o =>
{
    o.SingleLine = true;
    o.IncludeScopes = false;
});

// ---- Azure credentials (uses AZURE_CLIENT_ID for the User-Assigned MI in ACA) ----
builder.Services.AddSingleton<TokenCredential>(_ =>
{
    var clientId = Environment.GetEnvironmentVariable("AZURE_CLIENT_ID");
    return new DefaultAzureCredential(new DefaultAzureCredentialOptions
    {
        ManagedIdentityClientId = clientId
    });
});

// ---- Cosmos client + container (singletons, AAD auth) ----
builder.Services.AddSingleton(sp =>
{
    var opts = sp.GetRequiredService<Microsoft.Extensions.Options.IOptions<CosmosOptions>>().Value;
    var cred = sp.GetRequiredService<TokenCredential>();
    return new CosmosClient(opts.Endpoint, cred, new CosmosClientOptions
    {
        ApplicationName = "ChatApi",
        ConnectionMode = ConnectionMode.Direct,
        SerializerOptions = new CosmosSerializationOptions
        {
            PropertyNamingPolicy = CosmosPropertyNamingPolicy.CamelCase
        }
    });
});

builder.Services.AddSingleton(sp =>
{
    var opts = sp.GetRequiredService<Microsoft.Extensions.Options.IOptions<CosmosOptions>>().Value;
    var client = sp.GetRequiredService<CosmosClient>();
    return client.GetContainer(opts.Database, opts.Container);
});

builder.Services.AddSingleton<CosmosChatHistoryProvider>();
builder.Services.AddSingleton<ChatAgentFactory>();

// ---- CORS ----
builder.Services.AddCors(o =>
{
    o.AddDefaultPolicy(p =>
    {
        var origin = Environment.GetEnvironmentVariable("WEB_ORIGIN");
        if (!string.IsNullOrWhiteSpace(origin))
        {
            p.WithOrigins(origin).AllowAnyHeader().AllowAnyMethod();
        }
        else
        {
            p.AllowAnyOrigin().AllowAnyHeader().AllowAnyMethod();
        }
    });
});

var app = builder.Build();

app.UseCors();

app.MapGet("/healthz", () => Results.Ok(new { status = "ok" }));
app.MapChatEndpoints();

app.Run();

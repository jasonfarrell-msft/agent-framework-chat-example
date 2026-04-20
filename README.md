# af-chat-poc — Microsoft Foundry Chat (POC)

End-to-end chat application:

| Layer        | Tech                                                                                  | Hosting                          |
| ------------ | ------------------------------------------------------------------------------------- | -------------------------------- |
| Frontend     | React 18 + Vite + TypeScript                                                          | Azure App Service (Linux Node 20)|
| Backend API  | .NET 9 minimal API + **Microsoft Agent Framework** (`Microsoft.Agents.AI`)            | Azure Container Apps             |
| Model        | **Microsoft Foundry** project + `gpt-5.2` deployment                                  | Microsoft Foundry (AIServices)   |
| Chat history | Cosmos DB chat-history provider (Microsoft Agent Framework)                           | Azure Cosmos DB (NoSQL, serverless) |
| Archive      | Cosmos change feed → JSONL                                                            | Azure Functions (.NET 9 isolated, Flex Consumption) → Azure Blob Storage |
| Telemetry    | Application Insights + Log Analytics                                                  | Azure Monitor                    |

> **Authentication:** none (POC). All service-to-service uses **Managed Identity** — no keys, no connection strings.

## Prerequisites

- Azure subscription with the resource group `rg-cms-chatagent-poc-eus2-mx01` already created in **East US 2**
- Owner or User Access Administrator on that RG (needed for RBAC role assignments)
- [Azure Developer CLI](https://aka.ms/azd) ≥ 1.10
- [.NET 9 SDK](https://dotnet.microsoft.com/download)
- [Node 20+](https://nodejs.org)
- Docker Desktop (or any OCI builder azd can use)

## Deploy

```pwsh
azd auth login
azd env new chatagent-poc
azd env set AZURE_RESOURCE_GROUP rg-cms-chatagent-poc-eus2-mx01
azd env set AZURE_LOCATION eastus2
azd up
```

`azd up` will:
1. Provision all infra into the existing resource group via `infra/main.bicep`.
2. Build and push the API image to ACR; deploy to Container Apps.
3. Publish the Function App (zip deploy to Flex Consumption).
4. Build the Vite app and deploy to App Service.
5. Run `infra/hooks/postprovision.*` to wire `API_BASE_URL` on the App Service and `WEB_ORIGIN` on the Container App.

## Redeploy a single service

```pwsh
azd deploy api
azd deploy fn
azd deploy web
```

## Local development

### Backend
```pwsh
cd src/ChatApi
dotnet user-secrets set Foundry:ProjectEndpoint "https://<your-foundry>.services.ai.azure.com/api/projects/<project>"
dotnet user-secrets set Foundry:ModelDeployment "gpt-5.2"
dotnet user-secrets set Cosmos:Endpoint "https://<your-cosmos>.documents.azure.com:443/"
dotnet run
```
Uses `DefaultAzureCredential` — sign in with `az login` first.

### Frontend
```pwsh
cd src/web
npm install
npm run dev   # proxies /api to http://localhost:5080 by default (see vite.config.ts)
```

### Function (local)
```pwsh
cd src/ChatHistoryFn
# Provide local.settings.json (gitignored) with your dev Cosmos + Storage endpoints
func start
```

## Architecture

```
 Browser → App Service (React) → ACA (ChatApi, .NET 9, Microsoft.Agents.AI)
                                     ├→ Microsoft Foundry (gpt-5.2)
                                     └→ Cosmos DB (threads, /threadId)
                                            │ change feed
                                            ▼
                                  Functions (Flex) → Blob Storage (chat-history/yyyy/MM/dd/threadId/*.jsonl)
```

## Repo layout

```
infra/                  # Bicep IaC + azd hooks
src/ChatApi/            # Backend API (.NET 9, ACA)
src/ChatHistoryFn/      # Cosmos change-feed processor (.NET 9 Functions, Flex)
src/web/                # React + Vite + TS frontend (App Service)
azure.yaml              # azd service manifest
```

## Troubleshooting

- **403 from Foundry / Cosmos / Storage** — RBAC role assignments need a few minutes to propagate after `azd up`. Wait ~5 min and retry, or restart the Container App / Function App revision.
- **Function not firing** — confirm the `leases` container exists in Cosmos and the function app's MI has `Cosmos DB Built-in Data Contributor`.
- **Frontend can't reach API** — check the App Service `API_BASE_URL` setting and the Container App's CORS allowed origins.

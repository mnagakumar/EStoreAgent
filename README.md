# EStoreAgent

A .NET 10 eStore API and agent-service foundation based on the supplied architecture.

## Architecture

- **ASP.NET Core Web API / Agent Gateway** exposes product, inventory, order, chat, and knowledge-document endpoints.
- **Agent orchestration** coordinates product, inventory, order, and RAG agents through small interfaces so agent implementations can be replaced independently.
- **Azure OpenAI** optionally generates the final chat response from agent results.
- **SQL Server** stores products, inventory, and orders through Entity Framework Core.
- **Azure Blob Storage** stores uploaded knowledge documents.
- **Azure AI Search** optionally retrieves indexed knowledge for the RAG agent.

The orchestration contracts are deliberately isolated behind `IAgentOrchestrator` and `IStoreAgent`; this keeps the API usable without cloud credentials and makes it straightforward to swap in Microsoft Agent Framework implementations as that framework is adopted by the deployment.

## Run locally

Requires the .NET 10 SDK and Docker (for SQL Server).

```bash
docker compose up -d sql
 dotnet run --project src/EStoreAgent.Api
```

The API listens on the URL printed by `dotnet run`; Swagger is enabled in Development. Set `ConnectionStrings__EStoreDb` to override the local SQL connection string. The API does not create or migrate the database automatically; apply EF migrations as part of deployment, or use `Database:EnsureCreated=true` for a disposable local environment.

## Configuration

All settings can be supplied as environment variables using ASP.NET Core's `__` nesting convention.

| Setting | Purpose |
| --- | --- |
| `ConnectionStrings__EStoreDb` | SQL Server connection string |
| `Database__EnsureCreated` | Create the schema on startup (local development only) |
| `AzureOpenAI__Endpoint` | Azure OpenAI resource endpoint |
| `AzureOpenAI__ApiKey` | Azure OpenAI key |
| `AzureOpenAI__Deployment` | Chat model deployment name |
| `AzureOpenAI__ApiVersion` | Chat completions API version |
| `AzureBlob__ConnectionString` | Azure Storage connection string |
| `AzureBlob__Container` | Knowledge document container |
| `AzureSearch__Endpoint` | Azure AI Search endpoint |
| `AzureSearch__ApiKey` | Azure AI Search admin/query key |
| `AzureSearch__Index` | Existing Azure AI Search index name |
| `AzureSearch__ApiVersion` | Search REST API version |

Cloud integrations are optional. Without Azure OpenAI, chat returns a composed response from the available agents. Without Azure AI Search, the RAG agent reports that search is not configured. Blob upload requires a configured storage connection string.

## API

- `GET /api/products?q=...`
- `GET /api/products/{id}`
- `POST /api/products`
- `GET /api/inventory/{productId}`
- `PUT /api/inventory/{productId}` with `{ "quantity": 12 }`
- `POST /api/orders` with `{ "customerId": "...", "items": [{ "productId": "...", "quantity": 2 }] }`
- `GET /api/orders/{id}`
- `POST /api/agents/chat` with `{ "message": "Find ..." }`
- `POST /api/knowledge/documents` multipart form upload using field `file`

The knowledge endpoint stores the document in Blob Storage. Configure an Azure AI Search index and an indexing pipeline to make uploaded documents searchable.

## Build

```bash
dotnet build EStoreAgent.sln
```

# RAG Platform 2.0

A backend-first document ingestion and retrieval-augmented question-answering platform built with ASP.NET Core, PostgreSQL, pgvector, Microsoft Entra ID, and Azure AI Foundry, with future exploration focused on Copilot Studio agent-based experiences.

## Current Development Status

### Completed

- PostgreSQL persistence
- PostgreSQL VM connectivity fixes
- RAG chat
- Feedback collection
- Assistant MessageId support
- Blazor Web UI
- Feedback Analytics
- Conversation history
- Conversation resume
- Conversation sidebar
- Conversation selection
- Active conversation state
- Auto-scroll to latest message
- Enter-to-send
- Shift+Enter newline
- Chat UX polish
- Conversation UI fixes
- Conversation deletion
- Microsoft Entra ID sign-in
- Sign-out
- Authentication state
- Delegated token acquisition
- Configurable conversation diagnostics
- Optional model-knowledge fallback
- Copilot Studio access verified
- Copilot Studio Developer environment selected
- First Copilot Studio agent created ("RagPlatform Guide")
- README-based knowledge sources added and indexed
- Document-grounded knowledge retrieval validated
- Source attribution validated
- Copilot Studio evaluation completed successfully (100% answer quality, 10/10 pass)

### In Progress

- 🎯 Rename conversation

### Planned

- Remove manual token workflow from web UI (Entra Phase 3)
- Optional `access_as_user` scope enforcement (Entra Phase 4)

### Planned (Copilot Studio)

- Add additional Copilot Studio knowledge sources
- Publish and share the "RagPlatform Guide" agent
- Integrate RagPlatform APIs into agent actions/topics
- Add Entra-secured API integration for agent actions
- Design analytics and administration agents
- Explore agent-to-agent orchestration scenarios

Phase validation and rollout acceptance are tracked separately in the [combined Phase 12–13 validation roadmap](docs/validation/phase12-phase13-validation-roadmap.md).

Current capabilities include:

- PDF ingestion with temporary Azure Blob Storage staging and Service Bus processing
- PDF text extraction, chunk generation, and embedding generation
- PostgreSQL/pgvector storage, vector similarity retrieval, full-text retrieval, and Reciprocal Rank Fusion hybrid retrieval
- RAG question answering through Azure AI Foundry
- Server-validated citations and owner/tenant-scoped conversation history
- Microsoft Entra ID API authentication, application authorization, and durable audit events
- Application Insights/OpenTelemetry instrumentation and RAG/import telemetry

Implementation completion does not imply production readiness. See the [combined Phase 12–13 validation roadmap](docs/validation/phase12-phase13-validation-roadmap.md) for the remaining gates and recommended execution order.

## Documentation

Detailed phase material, completion reports, architecture notes, rollout information, and acceptance plans are maintained in `docs/` rather than duplicated in this landing page. Available phase reports and plans are linked from their phase folders.

- [Documentation index](docs/README.md)
- [Phase 12 documentation](docs/phases/phase12/)
  - [Completion report](docs/phases/phase12/completion-report.md)
  - [Acceptance validation plan](docs/phases/phase12/acceptance-validation-plan.md)
- [Phase 13 documentation](docs/phases/phase13/)
  - [Completion report](docs/phases/phase13/completion-report.md)
  - [Acceptance validation plan](docs/phases/phase13/acceptance-validation-plan.md)
- [Phase 14 proposal](docs/phases/phase14/proposal.md)
  - [Implementation plan](docs/phases/phase14/implementation-plan.md)
- [Validation documentation](docs/validation/)
- [Reports](docs/reports/)

## Project Documentation Map

```text
docs/
├─ architecture/   # Cross-phase architecture decisions
├─ phases/         # Phase summaries, implementation notes, reports, and plans
├─ reports/        # Consolidated project status and reports
├─ rollout/        # Operational rollout gates
└─ validation/     # Acceptance evidence, gaps, and combined roadmaps
```

## Architecture at a glance

RagPlatform owns document records, extracted text, chunks, embeddings, retrieval, conversations, and audit data. Azure services provide temporary PDF staging, asynchronous message transport, and model inference; they are not the platform's document or vector database.

```text
PDF upload
  → Blob staging and Service Bus message
  → API-hosted import worker
  → PDF extraction and chunking
  → Azure AI Foundry embeddings
  → PostgreSQL / pgvector

Question
  → authorized vector retrieval (or optional hybrid RRF and reranking)
  → bounded evidence context
  → Azure AI Foundry answer generation
  → server-validated citations
  → owner-scoped conversation and answer persistence
```

The import worker runs in `RagPlatform.Api` and is opt-in. It is disabled by default pending Phase 12 acceptance. Retrieval and authorization are application-controlled; model output is not an authorization boundary. Conversation history is owner- and tenant-scoped, bounded, and not treated as evidence for later answers.

### Hybrid Search

```text
Query
  ↓
VectorSearchService
  +
FullTextSearchService
  ↓
HybridSearchService
  ↓
Results
```

## Technology

- ASP.NET Core 10 / C#
- PostgreSQL, Entity Framework Core, Npgsql, and pgvector
- Microsoft Entra ID and JWT bearer authentication
- Azure AI Foundry for embedding and chat inference
- Azure Blob Storage and Azure Service Bus for the Phase 12 import flow
- Azure Application Insights and OpenTelemetry
- Swagger / OpenAPI
- Microsoft Copilot Studio (learning validated; API integration planned)

## Local development

### Prerequisites

- .NET 10 SDK
- Docker (for the included PostgreSQL/pgvector service), or a compatible PostgreSQL instance with pgvector
- Azure identity/configuration for features that call Azure services

The repository pins .NET SDK 10.0.100 in `global.json` and the EF Core CLI in `.config/dotnet-tools.json`. A local machine without SDK 10 can roll forward to an installed newer SDK; CI installs the pinned SDK. Restore the local tool manifest before running EF commands.

### Start PostgreSQL and run the API

```bash
docker compose up -d postgres
dotnet restore
dotnet tool restore
dotnet ef database update --project RagPlatform.Api
dotnet run --project RagPlatform.Api
```

Use the Swagger URL printed by the application. Configure connection strings and Azure settings through .NET User Secrets or environment variables; do not commit credentials. Authenticated API workflows require a configured Microsoft Entra ID application. Foundry calls use the configured Entra-backed identity; no model API key should be committed.

Build and run provider-independent tests with:

```bash
dotnet build RagPlatform.slnx
dotnet test RagPlatform.Api.Tests/RagPlatform.Api.Tests.csproj --filter "TestCategory=Unit"
```

Database-backed tests are categorized as `PostgreSql` and require a disposable PostgreSQL instance with pgvector. Configure `ConnectionStrings__DefaultConnection` for migrations and set `RAGPLATFORM_TEST_POSTGRES_CONNECTION` to the same disposable test database, then apply migrations with `dotnet ef database update --project RagPlatform.Api` and run:

```bash
dotnet test RagPlatform.Api.Tests/RagPlatform.Api.Tests.csproj --filter "TestCategory=PostgreSql"
```

CI runs the unit and PostgreSQL test categories in separate workflows. Live Foundry and Service Bus behaviors require isolated Azure resources; see the [validation roadmap](docs/validation/phase12-phase13-validation-roadmap.md).

### Blazor web frontend

`RagPlatform.Web` is a Blazor Web App with interactive server-side chat. It calls the existing API; document management remains a placeholder. The chat experience uses a conversation sidebar (`GET /api/conversations`) with active-thread switching and a chat-style message view loaded from `GET /api/conversations/{conversationId}/messages`, keeps the current conversation in the interactive session, submits feedback inline on assistant messages, and shows aggregate feedback metrics on the Analytics page.

In the chat composer, `Enter` sends the message and `Shift+Enter` inserts a newline. After a response arrives or a conversation is switched, the thread view automatically scrolls to the latest message.

For local development, start the API with its HTTPS profile, then start the web app in a separate terminal:

```powershell
dotnet dev-certs https --trust
dotnet run --project RagPlatform.Api --launch-profile https
dotnet run --project RagPlatform.Web --launch-profile https
```

Open the web app's HTTPS URL printed at startup. The default API origin is `https://localhost:7085`; set `Api__BaseUrl` for the web process if the API listens elsewhere. HTTPS origins and loopback HTTP origins are supported. Remote HTTP requires both the Development environment and the explicit `Api__AllowInsecureRemoteHttp=true` opt-in; it remains rejected in other environments. The API origin must not include a path, credentials, query, or fragment. See [Host-to-VM API access](#host-to-vm-api-access) for the risks and configuration.

The API requires an Entra access token for its audience and an active authorized application user. The web app defaults to delegated API access for the signed-in user. The API's Foundry credential is separate from the caller's token. Do not put tokens in configuration, logs, screenshots, source control, or shared shell history.

#### Web sign-in and delegated API access

The web app uses an Entra sign-in cookie and Microsoft.Identity.Web to acquire an API token for the current authenticated user. `Api:Scope` defaults to `api://de95d3a7-3783-461f-892b-85b517a4ea1f/access_as_user`. Signing in does not change API authorization: the API still validates its own token and applies local user, role, and ownership rules. Delegated tokens are never sent to a remote HTTP API origin, even when the Development HTTP opt-in is enabled.

In Microsoft Entra ID, use a separate single-tenant **Web** app registration for `RagPlatform.Web`. Under **Authentication**, register the actual HTTPS sign-in callback and sign-out callback; for the checked-in web HTTPS profile these are `https://localhost:7133/signin-oidc` and `https://localhost:7133/signout-callback-oidc`. Add the corresponding URIs for each deployment origin. Leave implicit grant options disabled. Create a confidential-client credential under **Certificates & secrets**. Under **API permissions**, add the existing RagPlatform API delegated `access_as_user` permission and obtain the necessary user or administrator consent. Do not change the API registration's token version or audience for this integration.

Configure the web registration's tenant ID and client ID, and supply its client secret using User Secrets for local development:

```powershell
dotnet user-secrets set "AzureAd:TenantId" "<tenant-id>" --project RagPlatform.Web
dotnet user-secrets set "AzureAd:ClientId" "<web-client-id>" --project RagPlatform.Web
$secret = Read-Host "Web client secret" -AsSecureString
$value = [System.Net.NetworkCredential]::new("", $secret).Password
dotnet user-secrets set "AzureAd:ClientSecret" "$value" --project RagPlatform.Web
Remove-Variable secret, value
```

Use a managed secret store for deployed credentials. Never commit secrets. If the tenant ID or client ID is missing, pages remain accessible but delegated API calls report that sign-in is not configured. Restart the web app after changing configuration. The token cache is in memory for development and single-instance evaluation; it is lost on restart. A signed-in user may need to sign in again after a restart or when consent or additional authentication is required. Production or multi-instance deployment requires a protected distributed token cache and shared data-protection keys.

To validate, start both applications over HTTPS, select **Sign In**, complete consent, and verify the header displays the signed-in user. Ask a question, switch conversations, submit feedback, and refresh Analytics without pasting a token. Test a second user and verify ownership isolation; then sign out. Verify the API accepts the delegated token under its existing audience and issuer configuration. Live validation requires the registration, credential, consent, API and database to be configured.

For temporary local troubleshooting only, set `Api__TokenMode=Manual` in the web process and restart it. The Development-only Chat and Analytics fields then accept a short-lived API token kept in the server-side interactive session. Manual mode is independent of the web identity: clear or replace the token when changing users. It is rejected outside Development and is never used as an automatic fallback for delegated failures. Do not expose this development workflow to an untrusted network or use it for production.

```powershell
$env:Api__TokenMode = "Manual"
dotnet run --project RagPlatform.Web --launch-profile https
```

Remove `Api__TokenMode` or set it to `Delegated` before restarting to return to the default. Run the focused web authentication and client tests with:

```powershell
dotnet test RagPlatform.Api.Tests\RagPlatform.Api.Tests.csproj --filter "FullyQualifiedName~DelegatedApiAccessTokenProviderTests|FullyQualifiedName~WebAuthenticationTests|FullyQualifiedName~WebRagApiClientTests|FullyQualifiedName~WebApiEndpointTests"
```

#### Conversation diagnostics (feature-flagged)

`RagPlatform.Web` includes optional conversation diagnostics for troubleshooting conversation selection, history loading, and sidebar action flow. The diagnostics emit existing `[Diag]` `ILogger` entries in chat and API-client paths.

- Configuration key: `Diagnostics:EnableConversationDiagnostics`
- Default value: `false`
- Normal behavior: diagnostics disabled, no additional diagnostic log volume

Enable diagnostics for a local troubleshooting session:

```powershell
dotnet run --project RagPlatform.Api --launch-profile https
$env:Diagnostics__EnableConversationDiagnostics = "true"
dotnet run --project RagPlatform.Web --launch-profile https
```

Disable diagnostics again after troubleshooting:

```powershell
Remove-Item Env:Diagnostics__EnableConversationDiagnostics -ErrorAction SilentlyContinue
dotnet run --project RagPlatform.Web --launch-profile https
```

You can also explicitly disable with `Diagnostics__EnableConversationDiagnostics=false`.

Enable this only when investigating chat-conversation issues (for example: selection click path, history loading state, missing API calls from sidebar actions, or delete action execution). Keep it disabled for normal development and routine runs.

### Developer Tools

The repository includes lightweight PowerShell helpers under `tools/` for local setup and troubleshooting:

- `tools/decode-jwt-claims.ps1`  
  Prompts for a JWT access token and prints selected claims (`aud`, `iss`, `ver`, `scp`, `tid`, `oid`) for local inspection.
- `tools/set-web-dev-env.ps1`  
  Sets `ASPNETCORE_ENVIRONMENT=Development` and `Api__AllowInsecureRemoteHttp=true` for the current shell session.
- `tools/set-api-dev-env.ps1`  
  Sets `ASPNETCORE_ENVIRONMENT=Development` for the current shell session.
- `tools/show-env.ps1`  
  Displays environment variables whose names start with `ASPNETCORE`, `Api`, or `AzureAd`.
- `tools/clear-dev-env.ps1`  
  Clears environment variables in the current shell session whose names start with `ASPNETCORE`, `Api`, or `AzureAd`.

These scripts are intentionally generic and avoid machine-specific IP configuration.

### Development environment isolation

Some failures during development came from the workstation rather than the code. For example, host security policy can block a freshly built executable even though the same assembly runs correctly with `dotnet <assembly>.dll`. To separate such cases from product defects, the project was also built and exercised in a clean Windows 11 Hyper-V virtual machine. This is a troubleshooting and validation approach, not a requirement for contributors.

A comparison between the host and a clean VM helps classify a failure:

| Observation | Likely category |
| --- | --- |
| Fails on the host and in the clean VM | Application defect |
| Fails in both and the error names a database object, such as a missing column | Database or migration issue |
| Fails in both and the error comes from a Foundry call, such as authentication, deployment name, or model access | Azure Foundry integration or configuration issue |
| Passes in the clean VM but fails on the host | Local workstation environment issue, such as security policy, installed tooling, or local configuration |

The reference VM contained only:

- Windows 11
- Visual Studio Community
- .NET 10 SDK
- Azure CLI
- Network access to the PostgreSQL/pgvector container running in Docker on the host machine

Suggested workflow:

1. Create the VM from a clean Windows 11 image and take a checkpoint before installing project tooling.
2. Install the tools listed above, clone the repository, and sign in with Azure CLI if Azure-backed features are needed.
3. Publish the PostgreSQL port from the host container, allow access from the VM network, and supply the connection string through User Secrets or environment variables. Do not commit credentials.
4. From the repository root, apply migrations with `dotnet ef database update --project RagPlatform.Api`, then build, run, and exercise the same API request on both machines.
5. Compare the results using the table above before changing application code.

Using one shared database keeps data and schema constant between the two environments, but it also means migrations and test data affect both. Use a disposable database for destructive or test-data-sensitive work. This approach isolates host-specific behavior; it does not replace the automated unit and PostgreSQL integration tests or the live Azure validation described in the [validation roadmap](docs/validation/phase12-phase13-validation-roadmap.md).

### Troubleshooting

#### Hyper-V validation environment

A clean Windows 11 Hyper-V VM was used to compare behavior outside the development workstation. The workflow was:

```text
Host
-> Git push

Hyper-V VM
-> Git pull
-> Build
-> Run
-> Swagger validation
```

The VM comparison helped distinguish application defects from PostgreSQL/database issues, Azure Foundry authentication issues, and workstation-specific execution or security issues. A failure reproduced in the clean VM points toward the application or its service configuration; a failure limited to the host points toward the workstation environment. See [Development environment isolation](#development-environment-isolation) for the VM setup and comparison approach.

#### Azure Foundry authentication

During development, Foundry calls reported that `DefaultAzureCredential` failed, including `AzureCliCredential` authentication failures and a message that Azure CLI was not installed. The resolution was to install Azure CLI, authenticate, verify the selected account, and restart the API so its credential chain could use the CLI session:

```powershell
az login
az account show
```

#### EF Core migrations and PostgreSQL password

During development, `dotnet ef database update` failed with `No password has been provided but the backend requires one`, even though the runtime User Secrets contained a valid PostgreSQL connection string. Runtime configuration loaded User Secrets, but EF design-time creation goes through `ApplicationDbContextDesignTimeFactory` and `PostgreSqlConnectionStringResolver`. When the design-time configuration does not provide `ConnectionStrings:DefaultConnection`, the resolver uses its environment-variable fallback, which requires `RAGPOSTGRES_PASSWORD` for password authentication.

For the local PostgreSQL setup, the validated workaround was:

```powershell
$env:RAGPOSTGRES_PASSWORD="postgres"
dotnet ef database update --project RagPlatform.Api
```

The resolver's fallback also accepts `RAGPOSTGRES_HOST`, `RAGPOSTGRES_PORT`, `RAGPOSTGRES_DB`, and `RAGPOSTGRES_USER`; when unset, these default to `localhost`, `5432`, `ragplatform`, and `postgres`. The fallback is not used if design-time configuration supplies a nonempty `ConnectionStrings:DefaultConnection`; in that case set the full design-time connection string instead. Remove the process environment variable after use with `Remove-Item Env:RAGPOSTGRES_PASSWORD`. Do not commit credentials or put them in shared shell history.

#### Host Docker PostgreSQL from the Hyper-V VM

In the validation setup, PostgreSQL/pgvector ran in Docker on the host and the VM connected to the host's published port. On the host, start the Compose service and confirm its published port:

```powershell
docker compose up -d postgres
docker compose ps
```

Find the host IP reachable from the VM on the relevant Hyper-V network, rather than using the container IP or `localhost`. From the VM, substitute that address and check TCP connectivity:

```powershell
$hostAddress = "HOST_IP_REACHABLE_FROM_VM"
Test-NetConnection -ComputerName $hostAddress -Port 5432
```

Check `TcpTestSucceeded`, the host Docker port mapping, Hyper-V switch/routing, and host firewall rules restricted to the VM network if the test fails. A successful TCP connection does not validate PostgreSQL credentials, schema, pgvector, or migrations. Configure the VM's `ConnectionStrings:DefaultConnection` through User Secrets or a protected environment, using the host address and the actual database credentials; `localhost` inside the VM means the VM itself. For the resolver's fallback, set `RAGPOSTGRES_HOST` to the host address as well as `RAGPOSTGRES_PASSWORD` when password authentication is required. Do not expose the sample Compose credentials or database port on an untrusted network; use a disposable database for tests.

#### Host-to-VM API access

During development, the host browser and Blazor UI were used alongside an API in the Hyper-V VM. Swagger worked inside the VM, but the host could not reach the API. In the VM, `netstat -ano | findstr :5172` showed `127.0.0.1:5172`: the launch profile bound Kestrel to loopback, not a VM network interface. For a **temporary, isolated-network connectivity diagnosis**, the API was started in the VM without a launch profile:

```powershell
$env:ASPNETCORE_ENVIRONMENT="Development"
$env:ASPNETCORE_URLS="http://0.0.0.0:5172"
dotnet run --project RagPlatform.Api --no-launch-profile
```

From the host, use the VM's reachable IP in `Test-NetConnection -ComputerName VM_IP -Port 5172` and inspect the listener and narrowly scoped VM firewall rules if the connection fails. `0.0.0.0` listens on all VM interfaces; it is not the address clients should use. Restrict the listener and network access to the trusted test environment and stop it after diagnosis. The HTTP Swagger endpoint can confirm reachability, but do **not** send bearer tokens, prompts, documents, or other sensitive data over this connection. Swagger availability is also not proof of API authorization or a working RAG query.

The Blazor API client runs on the web server, not in the host browser. Prefer a reachable HTTPS API origin with a certificate trusted by the web host and valid for that hostname. The default `https://localhost:7085` points to the web host itself, not the VM.

For temporary development connectivity testing only, a developer can explicitly enable a remote HTTP origin in the web process (replace the example address with the VM's reachable IP):

```powershell
$env:ASPNETCORE_ENVIRONMENT="Development"
$env:Api__BaseUrl="http://172.18.6.42:5172"
$env:Api__AllowInsecureRemoteHttp="true"
dotnet run --project RagPlatform.Web --no-launch-profile
```

This opt-in defaults to false and cannot enable remote HTTP outside Development. Startup and Chat display warnings while it is active. **HTTP exposes bearer tokens, prompts, answers, and document excerpts to interception and modification**, even on a private or Hyper-V network. Do not send credentials or sensitive data over HTTP; use HTTPS for authenticated RAG queries. Remove the environment variables after the test, stop the temporary VM listener, and restore the usual configuration. The frontend's manual token entry remains Development-only and is not production authentication.

## Testing and CI

### Unit Tests

- Configured in GitHub Actions for pushes to `main` and pull requests targeting `main`.
- Category: `Unit`
- Current discovered count: 212 tests; the latest local run passed all 212.

```bash
dotnet test --filter "TestCategory=Unit"
```

### PostgreSQL Integration Tests

- Executed in a dedicated GitHub Actions workflow.
- Uses PostgreSQL with pgvector.
- Applies EF Core migrations automatically.
- Category: `PostgreSql`
- Current discovered count: 84 tests.

Run against a disposable PostgreSQL database with pgvector configured through `RAGPLATFORM_TEST_POSTGRES_CONNECTION`, as described in [Local development](#start-postgresql-and-run-the-api). A local run without that setting does not validate this category: the test database helper selects EF InMemory, which cannot map PostgreSQL-only `tsvector` and `vector` types.

```bash
dotnet test --filter "TestCategory=PostgreSql"
```

### CI Workflow

- Build the application.
- Execute unit tests.
- Provision PostgreSQL/pgvector.
- Apply EF Core migrations.
- Execute integration tests.
- Publish TRX artifacts.

### Current Status

- ✅ GitHub Actions workflows are configured to run the Unit and PostgreSql categories on pushes to `main` and pull requests targeting `main`.
- ✅ Unit tests: 212 discovered; latest local run 212/212 passed.
- PostgreSql tests: 84 discovered; this local verification did not run against PostgreSQL because `RAGPLATFORM_TEST_POSTGRES_CONNECTION` was unset. The workflow provisions PostgreSQL/pgvector and applies migrations before running this category.
- ✅ The PostgreSQL CI workflow is configured to apply EF Core migrations and run integration tests against pgvector.
- At the last documented inventory, 305 tests were discovered: 212 `Unit`, 84 `PostgreSql`, eight uncategorized hybrid-search tests, and one opt-in `LiveEvaluation` test. More tests have since been added; rediscover tests to obtain current counts.

#### Historical baseline

The earlier documented baseline was 62 Unit tests and 67 PostgreSQL integration tests (129 total), before the search endpoint tests. Those are historical counts, not the current test inventory.

## Phase 12 Validation Results

### Validated Capabilities

- PDF upload
- Service Bus message publishing
- Document Import Background Worker
- PDF text extraction
- Chunk generation
- Azure AI Foundry embedding generation
- PostgreSQL + pgvector storage
- Vector similarity search
- Full-text search
- Hybrid search with Reciprocal Rank Fusion
- Semantic retrieval

### Evaluation Corpus

- identity-security.pdf
- azure-servicebus.pdf
- postgresql-pgvector.pdf
- employment-policy.pdf
- hybrid-search-demo.pdf

### Validation Results

| Query | Expected Document | Result |
|---------|---------|---------|
| dead-letter queue | azure-servicebus | PASS |
| OAuth 2.0 | identity-security | PASS |
| HNSW | postgresql-pgvector | PASS |
| notice period | employment-policy | PASS |
| reciprocal rank fusion | hybrid-search-demo | PASS |
| how does the system stop one organization from reading another organization's files? | identity-security | PASS |

**Additional full-text validation**

| Query | Expected Document | Result |
|---------|---------|---------|
| OAuth 2.0 | identity-security | PASS |
| dead-letter queue | azure-servicebus | PASS |

**Additional hybrid validation**

- `dead-letter queue` correctly merged vector and full-text results for `azure-servicebus`.
- The semantic authorization question returned `identity-security`.
- `FoundByVectorSearch` and `FoundByFullTextSearch` were both verified for the overlap result.

### Notes

- All five evaluation PDFs successfully reached Completed status.
- Document chunk generation succeeded.
- Embeddings were generated using Azure AI Foundry deployment text-embedding-ada-002.
- Vector search returned the expected document as the highest-ranked result for all validation queries.
- Full-text search returned the expected document for exact/keyword-oriented queries.
- Hybrid search fused overlapping vector and full-text candidates using the existing Reciprocal Rank Fusion implementation.
- Semantic retrieval successfully matched natural-language questions to relevant content without relying solely on exact keywords.
- copilot.pdf failed extraction with NoExtractableText and was dead-lettered, which is expected behavior for a permanent extraction failure.

### Conclusion

The end-to-end ingestion, embedding, vector retrieval, full-text retrieval, hybrid retrieval, and semantic retrieval paths were successfully validated against the evaluation corpus. This demonstrates the tested functional scenarios, not every rollout or recovery acceptance scenario.

### Remaining Phase 12 Acceptance Evidence

The following criteria remain open unless supported by separately reviewed evidence:

- Fresh and supported upgrade migration paths, plus coverage of transaction atomicity, completion evidence, row locking, model/dimension mismatches, and concurrent processing.
- The remaining acceptance trace on confirmed isolated resources must cover correlation/audit/settlement evidence, staging-Blob deletion, and repository-preserved evidence beyond the successful functional run.
- Completed-message redelivery, transient retry, poison-envelope dead-lettering, and interruption between database completion and broker settlement, with no duplicate artifacts.
- Full permanent-PDF failure evidence, including persisted Failed status and audit. The observed `copilot.pdf` dead-letter result covers part of this scenario.
- Verified import-status responses for both completion and failure.
- Dedicated test resources and least-privilege identity permissions; demonstrated queue/DLQ monitoring, alerts, and content-safe logs.
- An approved approach for failed or abandoned staging Blobs, an exercised disable/rollback procedure, and rollout-owner approval.

Record sanitized evidence and review results against the [Phase 12 acceptance plan](docs/phases/phase12/acceptance-validation-plan.md). Older validation reports may not yet reflect the corpus results above.

## API surface

The API includes document CRUD and upload, URL import, document processing/metadata, chunks and embeddings, vector search, RAG query, conversations/messages, and document import status. OpenAPI/Swagger is the interactive API reference when the service is running.

Document create and update requests and web imports accept an optional `tags` array. Text and PDF multipart uploads accept repeated `tags` form fields. Names are trimmed, case-sensitive, 1–100 characters without control characters, and unique per document after trimming; at most 50 tags are allowed. Duplicate names are rejected rather than silently removed. On update, an omitted or `null` value preserves tags and an empty array clears them. Document responses contain a sorted `tags` array; PDF upload and import-status responses keep their status-only format, so use document GET to read tags. Deleting a document deletes its tags.

Tags are stored as document-owned `DocumentTags` rows, with a unique `(DocumentId, Name)` index and cascade deletion. Existing databases require the `20261125022638_AddDocumentTags` EF Core migration; follow the repository's migration procedure before using the feature.

Search endpoints include `POST /api/search/vector`, `POST /api/search/fulltext`, and `POST /api/search/hybrid`. Each accepts `query`, `topK` (1–50, default 5), an optional `documentId`, and optional `tags`. `POST /api/rag/query` also accepts `tags`. A document must have every requested tag; names follow the same validation and exact, case-sensitive matching as document tags. Omitted, null, or empty tags do not filter retrieval. Tag and document ID filters are combined with existing tenant and owner access rules, and apply before candidate ranking and to RAG fallback. Full-text and hybrid searches return arrays of ranked chunks; hybrid results indicate which search sources found each chunk. Hybrid content is a vector snippet for vector-only results and full chunk content for full-text matches.

RAG retrieval is controlled by `Rag:UseHybridSearch`. It defaults to `false`, preserving vector-only RAG behavior. When enabled, RAG uses hybrid RRF retrieval; hybrid exceptions or empty results fall back to vector retrieval. Request cancellation is always propagated without fallback.

Optional hybrid RAG reranking is controlled by `Rag:UseReranking`, which defaults to `false` and has no effect in vector-only mode. When enabled with hybrid search, the Foundry reranker ranks up to 40 authorized, tag-filtered candidates using at most 1,000 characters per candidate; it validates the returned ordering before selecting `topK`. The existing hybrid result is retained as a fallback if expansion or reranking fails. This enabled path performs an additional hybrid search and a Foundry chat call. Vector-only hybrid candidates contain snippets rather than full chunk text. Citation generation remains unchanged.

An opt-in [reranking evaluation](docs/validation/reranking-evaluation.md) compares retrieval ordering, relevance, latency and available token usage against the hybrid baseline. It requires an isolated live environment and does not assume reranking improves results.

`Rag:AllowModelKnowledgeFallback` defaults to `false`. When enabled, a successful retrieval with no usable authorized document context, or a validated insufficient-evidence response from grounded generation, invokes Foundry using the current question without document context or conversation history. After a grounded abstention this requires a second chat call, adding latency and token cost; the model's abstention is not proof that no supporting document exists. The response has `answerSource: "ModelKnowledge"` and an empty `citations` array; clients should display "Model knowledge (no supporting documents found)". The persisted assistant message includes this label, but does not store a structured source field. Grounded responses and disabled behavior are unchanged. A retrieval failure never authorizes model-knowledge fallback, even if the existing vector fallback returns no results. Model failures propagate. The prompt prohibits citations and numeric bracketed citation labels are rejected, but model output may still contain other unsupported source claims; model knowledge can be incorrect or stale.

### Answer sources and model knowledge fallback

`POST /api/rag/query` produces one of three outcomes. The first two are the default behavior; the third requires explicit configuration.

| Outcome | When it occurs | `answer` | `citations` | `answerSource` |
| --- | --- | --- | --- | --- |
| Retrieved-document answer | Authorized evidence supports the answer | Answer text containing citation labels such as `[1]` | One entry per cited source | Omitted |
| Insufficient evidence | No usable evidence, or the model reports that the evidence does not answer the question, and fallback is disabled or not permitted | `not found in accessible documents` | Empty | Omitted |
| Model knowledge fallback | Fallback is enabled, retrieval succeeded, and there is no usable evidence or the grounded answer was an insufficient-evidence response | Answer from the model's general knowledge | Empty | `ModelKnowledge` |

Retrieval always applies the existing tenant, owner, and tag restrictions. The platform does not use a similarity threshold, so unrelated chunks can still be retrieved. In that case the grounded model may return the insufficient-evidence response; with fallback enabled, that response triggers a second call that sees only the current question.

To enable the fallback, set the option before starting the API process:

```text
Rag__AllowModelKnowledgeFallback=true
```

This is the environment-variable form of `Rag:AllowModelKnowledgeFallback`. The setting defaults to `false`, and the committed configuration keeps it disabled. In PowerShell:

```powershell
$env:Rag__AllowModelKnowledgeFallback = "true"
dotnet .\RagPlatform.Api\bin\Debug\net10.0\RagPlatform.Api.dll
```

Restart the API after changing the setting. Visual Studio launch profiles use their own environment settings.

Example fallback response:

```json
{
  "conversationId": "00000000-0000-0000-0000-000000000000",
  "messageId": "00000000-0000-0000-0000-000000000000",
  "answer": "Helsinki.",
  "answerSource": "ModelKnowledge",
  "citations": []
}
```

The answer text is generated by the model and will vary.

Citations are expected only when the answer is supported by retrieved documents. They are intentionally absent for insufficient-evidence and model-knowledge responses because no document supports those answers, and the platform does not create citations for them. Clients should show a visible label such as "Model knowledge (no supporting documents found)" whenever `answerSource` is `ModelKnowledge`.

Limitations:

- Fallback does not run after a recorded retrieval or reranking failure, so an error cannot silently produce an ungrounded answer.
- Fallback after an insufficient-evidence response adds a second model call, with additional latency and token cost.
- The fallback call does not include documents or conversation history.
- The model's statement that evidence is insufficient is not proof that no relevant document exists.
- Model-knowledge answers can be incorrect, out of date, or contain unsupported claims. Do not use them where grounded answers are required.

### Response feedback

Users can rate an assistant answer as `Helpful` or `NotHelpful`. Feedback is stored in the `MessageFeedback` table (one row per assistant message, replaced when the rating changes) and removed when the conversation is deleted. Existing databases require the `AddMessageFeedback` EF Core migration (`dotnet ef database update --project RagPlatform.Api` from the repository root).

```text
PUT /api/conversations/{conversationId}/messages/{messageId}/feedback
GET /api/conversations/{conversationId}/messages/{messageId}/feedback
GET /api/feedback/stats
```

1. Call `POST /api/rag/query` and note the returned `conversationId` and assistant `messageId`.
2. Submit the rating directly using those IDs:

```json
{ "rating": "Helpful" }
```

The response contains `conversationId`, `messageId`, `rating`, `createdAtUtc` and `updatedAtUtc`. A second `PUT` replaces the rating. `GET` returns the stored rating.

`GET /api/feedback/stats` returns aggregate counts from persisted feedback for the current authorized user:

```json
{
  "helpful": 4,
  "notHelpful": 1,
  "totalRatings": 5,
  "helpfulnessRatio": 0.8
}
```

`helpfulnessRatio` is `helpful / totalRatings`. If no ratings exist, `helpful`, `notHelpful`, and `totalRatings` are all `0` and `helpfulnessRatio` is `0.0`.

The `messageId` in the RAG response identifies the persisted assistant message and can be used directly with the feedback route. The response adds this field while retaining the existing `conversationId`, `answer`, `citations`, and optional `answerSource` fields.

Rules: `rating` is required and must be `Helpful` or `NotHelpful` (otherwise `400`). Only assistant messages can be rated (`400` for user messages). Only the conversation owner within the same tenant can rate or read feedback; unknown, foreign or cross-tenant messages return `404`. Feedback stats are also owner-scoped and computed from persisted records. Submissions are written to the audit log as `MessageFeedbackSubmitted`, and no free-text comment is stored. There is no endpoint to remove feedback.

The Chat page refreshes its visible timeline by calling `GET /api/conversations/{conversationId}/messages` after each successful `POST /api/rag/query`, and when switching conversations from the sidebar list loaded via `GET /api/conversations`. Messages are shown in chronological order. Assistant entries display answer source when available, citations, and feedback controls; user entries show the submitted question content.

## Roadmap

Status updated: 2026-12-14

### Completed

- PostgreSQL persistence
- PostgreSQL VM connectivity fixes
- RAG chat
- Feedback collection
- Assistant MessageId support
- Blazor Web UI
- Feedback Analytics
- Conversation history
- Conversation resume
- Conversation sidebar
- Conversation selection
- Active conversation state
- Auto-scroll to latest message
- Enter-to-send
- Shift+Enter newline
- Chat UX polish
- Conversation UI fixes
- Conversation deletion
- Microsoft Entra ID sign-in
- Sign-out
- Authentication state
- Delegated token acquisition
- Configurable conversation diagnostics
- Optional model-knowledge fallback
- Copilot Studio access verified
- Copilot Studio Developer environment selected
- First Copilot Studio agent created ("RagPlatform Guide")
- README-based knowledge sources added and indexed
- Document-grounded knowledge retrieval validated
- Source attribution validated
- Copilot Studio evaluation completed successfully (100% answer quality, 10/10 pass)

### In Progress

- 🎯 Rename conversation

### Planned

- Remove manual token workflow from web UI (Entra Phase 3)
- Optional `access_as_user` scope enforcement (Entra Phase 4)

### Planned (Copilot Studio)

- Add additional Copilot Studio knowledge sources
- Publish and share the "RagPlatform Guide" agent
- Integrate RagPlatform APIs into agent actions/topics
- Add Entra-secured API integration for agent actions
- Design analytics and administration agents
- Explore agent-to-agent orchestration scenarios

### Future Roadmap

- Better conversation titles
- Documents page improvements
- Response streaming (token-by-token output)
- Advanced analytics and reporting
- Entra group-based admin authorization
- Admin conversation management

## Next steps

1. Rename conversation
2. Remove manual token workflow
3. Optional scope hardening
4. Publish and expand Copilot Studio knowledge coverage
5. Prioritize RagPlatform API + Entra-secured agent integration

Phase 12/13 acceptance and rollout evidence remain tracked in the validation documentation and are not changed by the current Entra roadmap focus.

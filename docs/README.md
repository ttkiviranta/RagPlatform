# Project Documentation Archive

This archive consolidates phase documentation available in the repository as of 2026-11-15. It is an index and curated summary, not a claim that missing design records, test logs, or operational reports were recovered. The Phase 14 proposal and proposed roadmap alignment below were added on 2026-11-16 and do not change the historical archive snapshot.

Individual phase and proposal documents describe their original scope, not necessarily today's API contract. For current behavior and development troubleshooting, use the [root README](../README.md); for current acceptance evidence, use [validation status](validation/acceptance-status.md). Optional model-knowledge fallback has since been implemented, but this does not implement or approve the entire Phase 14 proposal.

## Phase archive

- [Phase 01 - API Foundation](phases/phase01/README.md)
- [Phase 02 - PostgreSQL Foundation](phases/phase02/README.md)
- [Phase 03 - Document Management API](phases/phase03/README.md)
- [Phase 04 - Upload and Processing](phases/phase04/README.md)
- [Phase 05 - Web Ingestion and Chunking](phases/phase05/README.md)
- [Phase 06 - Embeddings](phases/phase06/README.md)
- [Phase 07 - Vector Search](phases/phase07/README.md)
- [Phase 08 - Observability](phases/phase08/README.md)
- [Phase 09 - Basic RAG](phases/phase09/README.md)
- [Phase 10 - Identity, Authorization, Conversations, and Audit](phases/phase10/README.md)
- [Phase 11 - Azure AI Foundry](phases/phase11/README.md)
- [Phase 12 - Document Import and Knowledge Ingestion](phases/phase12/README.md)
- [Phase 13 - Document Q&A](phases/phase13/README.md)

## Roadmap proposals

- [Phase 14 proposal - Adaptive Retrieval and Fallback Strategy](phases/phase14/proposal.md) (proposed; not approved)
  - [Phase 14 implementation plan](phases/phase14/implementation-plan.md)

The proposal recommends this future sequence, subject to project-owner approval:

| Proposed phase | Theme | Roadmap change |
| --- | --- | --- |
| 14 | Adaptive Retrieval and Fallback Strategy: File First, Vector RAG, and policy-controlled Model Knowledge/Web Search with provenance | New proposed focus |
| 15 | Copilot Studio Integration | Moved from the earlier Phase 14 position |
| 16 | GraphRAG | Preserved |
| 17 | Administration | Preserved |
| 18 | AI Engineering and Operations | Added phase to preserve this earlier theme without merging it |

This is a proposal, not an approved implementation commitment. Phase 12/13 acceptance remains pending and is a prerequisite to implementation and enablement.

## Current delivery status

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
- Integrate RagPlatform APIs into agent actions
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

## Web conversation diagnostics (troubleshooting)

`RagPlatform.Web` conversation diagnostics are feature-flagged and disabled by default.

- Key: `Diagnostics:EnableConversationDiagnostics`
- Default: `false`
- Environment variable: `Diagnostics__EnableConversationDiagnostics`

Enable only during troubleshooting sessions where conversation selection, history loading, or sidebar actions need trace-level flow visibility. Disable again after investigation to keep normal logging volume.

Local startup example:

```powershell
$env:Diagnostics__EnableConversationDiagnostics = "true"
dotnet run --project RagPlatform.Web --launch-profile https
```

Disable again:

```powershell
Remove-Item Env:Diagnostics__EnableConversationDiagnostics -ErrorAction SilentlyContinue
```

For the primary, actively maintained roadmap summary, see the [root README](../README.md) and [consolidated phase status report](reports/phase-status.md).

## Cross-cutting archive

- [Architecture decisions](architecture/decisions.md)
- [Validation status and evidence gaps](validation/acceptance-status.md)
- [Phase 12 worker rollout gate](rollout/phase12-worker.md)
- [Consolidated phase status report](reports/phase-status.md)

## Sources reviewed

1. `README.md` - the repository's primary project overview, architecture notes, implementation summaries, roadmap, validation statements, Phase 12 design, and Phase 13 Increment 1 note.
2. `postman/README.md` - authentication, two-user authorization, and conversation validation instructions.
3. `RagPlatform.Api/Data/Migrations/` - migration names used to retain schema-change references in the phase archive.
4. Git history - phase implementation and documentation commit subjects, retained as short commit references in the phase records.

At the 2026-11-15 archive snapshot, no other Markdown, reStructuredText, AsciiDoc, or text documentation files were identified. No standalone Phase 1-9 completion reports, architecture decision records, validation plans, retrospectives, or lessons-learned reports were present then. The available README summaries have been preserved; unavailable evidence is called out in each phase record rather than inferred. The later Phase 14 proposal is indexed above and is not part of that snapshot's source inventory.

The Postman README contains tenant/application identifiers used to configure OAuth. They are not repeated in this archive; use the existing local Postman setup and never add tokens or secrets to committed documentation.

## Archive conventions

- **Documented** means the information is stated in a repository source or represented by a migration/commit reference.
- **Not found** means no supporting artifact was present in the repository at archive time; it does not prove that the work or evidence never existed elsewhere.
- Validation is reported at the same strength as its source. A build result is not described as an integration or production validation result.
- Phase 13 captures the Q&A plan and current contract increment, but does not mark the complete Q&A capability accepted.
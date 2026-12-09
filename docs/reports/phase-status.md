# Consolidated Phase Status Report

## Completed

- RAG chat
- Feedback collection
- Assistant MessageId support
- Blazor Web UI
- Hyper-V validation workflow
- Feedback Analytics
- Chat History
- Conversation Sidebar
- Conversation Switching
- Auto-scroll to latest message
- Enter-to-send
- Shift+Enter newline
- Chat UX polish

## In Progress

- Microsoft Entra ID Login

## Planned

- Phase 1: Entra sign-in, authentication cookie, and Blazor authentication state (implemented; live Entra validation pending)
- Phase 2: Delegated token acquisition for `RagPlatform.Api` (implemented; live Entra validation pending)
- Phase 3: Remove manual token workflow
- Phase 4 (optional): `access_as_user` scope enforcement

## Future Roadmap

- Documents page
- Admin conversation management
- User management
- Streaming responses
- Response streaming (token-by-token output)
- Expanded analytics and reporting

## Notes

Historical phase acceptance evidence and rollout gates remain tracked in validation and phase documentation. See [the archive index](../README.md), [validation status](../validation/acceptance-status.md), and [Phase 12 rollout gate](../rollout/phase12-worker.md).

# Risks and decisions

| Risk | Mitigation |
|------|------------|
| OAuth gap for ChatGPT remote MCP | Phase 1 PAT-only; document; Identity OAuth resource server in follow-up |
| PAT theft | Short expiry; operator guidance; rotate tokens |
| Prompt injection via page content | Existing AI boundaries; MCP tools don't execute wiki instructions |
| Scope creep (100+ tools) | Profiles; phased catalog |
| Duplicated business logic | REST-only rule; code review |
| Large search/page payloads | Hard caps; pagination |
| `/mcp` exposure to internet | Reverse proxy + VPN; rate limits (Phase 2) |
| Approval bypass by agent | Phase 2 UI-only approve; commit validates store |

**Decision:** Phase 1 read-only shipped before any write capability (accepted in ADR-060).
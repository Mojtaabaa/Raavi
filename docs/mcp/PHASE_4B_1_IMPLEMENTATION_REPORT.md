# Phase 4b.1 — Wiki governance & relationship agent operations (2026-11-28)

## Scope delivered

| `operationType` | Handler | Application service |
|-----------------|---------|---------------------|
| `content.relationship.create` | `ContentRelationshipCreateAgentOperationHandler` | `KnowledgeRelationshipService.CreateAsync` |
| `content.relationship.remove` | `ContentRelationshipRemoveAgentOperationHandler` | `KnowledgeRelationshipService.RemoveAsync` |
| `content.governance.update` | `ContentGovernanceUpdateAgentOperationHandler` | `PageService.UpdateGovernanceAsync` |

**4b.2 (Jira):** delivered separately — [PHASE_4B_2_IMPLEMENTATION_REPORT.md](PHASE_4B_2_IMPLEMENTATION_REPORT.md).

## MCP tools

| Tool | Profile(s) |
|------|------------|
| `create_knowledge_relation` | `GovernanceAgent`, `KnowledgeEditor` |
| `remove_knowledge_relation` | same |
| `update_page_governance` | same |

`GovernanceAgent` also receives `prepare_agent_operation` / commit core (no wiki page create tools).

## Authorization

- **Create/remove relationship:** source page **Edit** (preview + commit via service); target page **View** (404 if invisible).
- **Governance:** page **Edit** only; fields limited to `UpdateGovernanceRequest` (classification/lifecycle normalized to domain rules).
- Duplicate manual links → `relationship.duplicate` at prepare; self-link → `relationship.self` at normalize.
- Integration/system relationships → `relationship.not_manual` at remove preview.

## UI

`AgentApprovalsView.vue` previews for relationship create/remove and governance field diffs (en/fa i18n).

## Tests

| Suite | Result |
|-------|--------|
| `Raavi.Tests.Agents` | **70/70** (includes 13 governance agent tests) |
| `mcp npm test` | **23/23** |
| `frontend npm run build` | pass |

New: `GovernanceAgentOperationTests.cs`, `GovernanceAgentOperationHardeningTests.cs`.

## Pre-production (unchanged)

Live MCP E2E remains mandatory before production agent rollout — [PHASE_3_CLOSURE.md](PHASE_3_CLOSURE.md).

## Phase 4b status

See [PHASE_4B_CLOSURE.md](PHASE_4B_CLOSURE.md).
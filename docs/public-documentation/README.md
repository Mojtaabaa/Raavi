# Public Wiki & Anonymous Documentation Portal — Design Package

**Phase:** F (stabilization — delivered 2026-11-13)  
**Status:** Phases A–F complete (ADR-058 Accepted; B–E in product code; F docs + regression)  
**Last updated:** 2026-11-13

This folder contains the architecture and execution plan for **read-only, anonymous documentation** on top of the existing Raavi Wiki module. It is an extension of Wiki/Space/Page infrastructure — not a separate wiki product.

| Document | Purpose |
|----------|---------|
| [ASSESSMENT.md](./ASSESSMENT.md) | Repository inventory, gaps vs requirements, reusable assets |
| [TARGET_ARCHITECTURE.md](./TARGET_ARCHITECTURE.md) | Target components, boundaries, caching, rendering |
| [SECURITY_MODEL.md](./SECURITY_MODEL.md) | Anonymous authorization path, threats, invariants |
| [PUBLICATION_MODEL.md](./PUBLICATION_MODEL.md) | Tenant/space/page publication scope and inheritance |
| [API_DESIGN.md](./API_DESIGN.md) | Proposed public read APIs (new routes; names subject to review) |
| [UI_UX_DESIGN.md](./UI_UX_DESIGN.md) | Dedicated public layout, routing, a11y, i18n |
| [IMPLEMENTATION_ROADMAP.md](./IMPLEMENTATION_ROADMAP.md) | Phases B–F mapped to deliverables |
| [RISKS_AND_DECISIONS.md](./RISKS_AND_DECISIONS.md) | Open decisions, ADR candidates, mitigations |

**Non-goals for Phase A:** schema migrations, API implementation, UI code.

**Related ADRs (existing):** ADR-003, 004, 005, 009, 010, 012, 013, 014, 019, 022, 023, 045, 049, 054.

**ADR:** [ADR-058 Public documentation portal](../architecture/adr/ADR-058-public-documentation-portal.md) (Accepted).

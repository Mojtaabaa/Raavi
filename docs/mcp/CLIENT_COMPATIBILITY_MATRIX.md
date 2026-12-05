# Client compatibility matrix (Phase 1.1)

**SDK:** `@modelcontextprotocol/sdk` **1.32.2**  
**Server:** `raavi-mcp` **0.1.0**  
**Transports:** STDIO (server), Streamable HTTP stateless `POST /mcp` (server)

| Client | Transport | Status | Evidence / limit |
|--------|-----------|--------|------------------|
| **Cursor** | STDIO `node …/dist/stdio.js` | **Tested Successfully** (mock) | `phase1-verify.mjs` + `npm test` integration |
| **Claude Desktop** | STDIO (config mcp.json) | **Not Tested** | Same entrypoint as Cursor |
| **Claude / generic MCP** | Streamable HTTP → `http://127.0.0.1:PORT/mcp` | **Tested Successfully** (mock) | Health poll + Bearer PAT; 9 tools |
| **ChatGPT** | Remote MCP + OAuth | **Not Implemented** | OAuth deferred |
| **Custom agent (SDK Client)** | STDIO or HTTP | **Tested Successfully** (mock) | Verification script + integration tests |

### Feature coverage by client (typical)

| Capability | STDIO | HTTP |
|------------|-------|------|
| tools/list, tools/call | Yes | Yes |
| resources/list (static) | Yes (empty) | Yes |
| resources/templates/list | Yes (2 templates) | Yes |
| resources/read (templated URIs) | Yes | Yes |
| prompts/list | **Unsupported** (no capability) | Same |

**Live tenant clients:** **Not Tested**.
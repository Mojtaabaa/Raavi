import { z } from 'zod'
import type { McpServer } from '@modelcontextprotocol/sdk/server/mcp.js'
import type { McpConfig } from '../config.js'
import { toolErrorText } from '../errors.js'
import type { RaaviClient } from '../raavi-client.js'

/** Strip connection hints from health payloads (defence in depth; API is already public-safe). */
function sanitizeHealthPayload(data: unknown): unknown {
  if (!data || typeof data !== 'object') return data
  const clone = { ...(data as Record<string, unknown>) }
  for (const key of ['connectionString', 'sqlConnection', 'secrets', 'configuration']) {
    delete clone[key]
  }
  return clone
}

export function registerAdminTools(
  server: McpServer,
  client: RaaviClient,
  _config: McpConfig,
  enabled: Set<string>,
): void {
  const ok = (name: string) => enabled.has(name)

  if (ok('get_indexing_status')) {
    server.registerTool(
      'get_indexing_status',
      {
        description:
          'Workspace administrator: smart-search / RAG index status (`GET /ai/index`). Returns page and task chunk counts, pending pages/tasks, embedding model, and last indexed timestamps. Never returns API keys.',
        inputSchema: {},
      },
      async () => {
        try {
          const data = await client.request<unknown>('GET', '/api/v1/ai/index')
          return { content: [{ type: 'text', text: JSON.stringify({ success: true, data }, null, 2) }] }
        } catch (e) {
          return { content: [{ type: 'text', text: toolErrorText(e) }], isError: true }
        }
      },
    )
  }

  if (ok('get_platform_health')) {
    server.registerTool(
      'get_platform_health',
      {
        description:
          'Public platform health summary (components, version, traffic). Sanitized; no secrets. Requires tenant administrator when the API is configured to restrict status.',
        inputSchema: {},
      },
      async () => {
        try {
          const raw = await client.request<unknown>('GET', '/health/status')
          const data = sanitizeHealthPayload(raw)
          return { content: [{ type: 'text', text: JSON.stringify({ success: true, data }, null, 2) }] }
        } catch (e) {
          return { content: [{ type: 'text', text: toolErrorText(e) }], isError: true }
        }
      },
    )
  }

  if (ok('get_agent_operations_summary')) {
    server.registerTool(
      'get_agent_operations_summary',
      {
        description:
          'Workspace administrator: aggregate agent-operation counts by status, channel, and operation type (MCP / workflow / integration).',
        inputSchema: {
          days: z.number().int().min(1).max(365).optional(),
        },
      },
      async ({ days }) => {
        try {
          const d = days ?? 30
          const data = await client.request<unknown>('GET', `/api/v1/admin/agent-operations/summary?days=${d}`)
          return { content: [{ type: 'text', text: JSON.stringify({ success: true, data }, null, 2) }] }
        } catch (e) {
          return { content: [{ type: 'text', text: toolErrorText(e) }], isError: true }
        }
      },
    )
  }
}
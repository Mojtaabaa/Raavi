import { z } from 'zod'
import type { McpServer } from '@modelcontextprotocol/sdk/server/mcp.js'
import type { McpConfig } from '../config.js'
import { toolErrorText } from '../errors.js'
import { RaaviClient } from '../raavi-client.js'

export const EKOS_READ_TOOLS = [
  'list_knowledge_records',
  'get_knowledge_graph',
  'get_page_custom_fields',
  'list_saved_searches',
] as const

export function registerEkosTools(
  server: McpServer,
  client: RaaviClient,
  config: McpConfig,
  enabled: Set<string>,
): void {
  const ok = (name: string) => enabled.has(name)

  if (ok('list_knowledge_records')) {
    server.registerTool(
      'list_knowledge_records',
      {
        description: 'List decision, incident, or system knowledge records you can view.',
        inputSchema: {
          kind: z.enum(['Decision', 'Incident', 'System']),
          spaceKey: z.string().max(64).optional(),
          lifecycleStatus: z.string().max(64).optional(),
          take: z.number().int().min(1).max(50).optional(),
          skip: z.number().int().min(0).optional(),
        },
      },
      async ({ kind, spaceKey, lifecycleStatus, take, skip }) => {
        try {
          const params = new URLSearchParams({ kind })
          if (spaceKey) params.set('spaceKey', spaceKey)
          if (lifecycleStatus) params.set('lifecycleStatus', lifecycleStatus)
          params.set('take', String(take ?? config.maxSearchResults))
          if (skip) params.set('skip', String(skip))
          const data = await client.request<unknown>('GET', `/api/v1/knowledge-records?${params}`)
          return { content: [{ type: 'text', text: JSON.stringify({ success: true, data }, null, 2) }] }
        } catch (e) {
          return { content: [{ type: 'text', text: toolErrorText(e) }], isError: true }
        }
      },
    )
  }

  if (ok('get_knowledge_graph')) {
    server.registerTool(
      'get_knowledge_graph',
      {
        description: 'Knowledge graph neighborhood for a page (nodes + edges you may see).',
        inputSchema: {
          pageId: z.string().uuid(),
          depth: z.number().int().min(1).max(4).optional(),
        },
      },
      async ({ pageId, depth }) => {
        try {
          const params = depth ? `?depth=${depth}` : ''
          const data = await client.request<unknown>('GET', `/api/v1/content/${pageId}/graph${params}`)
          return { content: [{ type: 'text', text: JSON.stringify({ success: true, data }, null, 2) }] }
        } catch (e) {
          return { content: [{ type: 'text', text: toolErrorText(e) }], isError: true }
        }
      },
    )
  }

  if (ok('get_page_custom_fields')) {
    server.registerTool(
      'get_page_custom_fields',
      {
        description: 'Read custom page field definitions and values for one page.',
        inputSchema: { pageId: z.string().uuid() },
      },
      async ({ pageId }) => {
        try {
          const data = await client.request<unknown>('GET', `/api/v1/content/${pageId}/custom-fields`)
          return { content: [{ type: 'text', text: JSON.stringify({ success: true, data }, null, 2) }] }
        } catch (e) {
          return { content: [{ type: 'text', text: toolErrorText(e) }], isError: true }
        }
      },
    )
  }

  if (ok('list_saved_searches')) {
    server.registerTool(
      'list_saved_searches',
      {
        description: 'List your saved smart-search queries.',
        inputSchema: {},
      },
      async () => {
        try {
          const data = await client.request<unknown>('GET', '/api/v1/me/saved-searches')
          return { content: [{ type: 'text', text: JSON.stringify({ success: true, data }, null, 2) }] }
        } catch (e) {
          return { content: [{ type: 'text', text: toolErrorText(e) }], isError: true }
        }
      },
    )
  }
}
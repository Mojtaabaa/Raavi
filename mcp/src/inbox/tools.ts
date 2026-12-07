import { z } from 'zod'
import type { McpServer } from '@modelcontextprotocol/sdk/server/mcp.js'
import type { McpConfig } from '../config.js'
import { toolErrorText } from '../errors.js'
import { RaaviClient } from '../raavi-client.js'

export const INBOX_READ_TOOLS = ['get_my_captures', 'list_notifications', 'get_recent_pages'] as const

export function registerInboxTools(
  server: McpServer,
  client: RaaviClient,
  config: McpConfig,
  enabled: Set<string>,
): void {
  const ok = (name: string) => enabled.has(name)

  if (ok('get_my_captures')) {
    server.registerTool(
      'get_my_captures',
      {
        description: 'List your quick captures (My Day / knowledge queue client sync).',
        inputSchema: {},
      },
      async () => {
        try {
          const data = await client.request<unknown>('GET', '/api/v1/me/captures')
          return { content: [{ type: 'text', text: JSON.stringify({ success: true, data }, null, 2) }] }
        } catch (e) {
          return { content: [{ type: 'text', text: toolErrorText(e) }], isError: true }
        }
      },
    )
  }

  if (ok('list_notifications')) {
    server.registerTool(
      'list_notifications',
      {
        description: 'List in-app notifications for the signed-in user.',
        inputSchema: {
          unreadOnly: z.boolean().optional(),
          before: z.string().datetime().optional().describe('ISO-8601 cursor for pagination'),
        },
      },
      async ({ unreadOnly, before }) => {
        try {
          const params = new URLSearchParams()
          if (unreadOnly) params.set('unreadOnly', 'true')
          if (before) params.set('before', before)
          const q = params.toString()
          const data = await client.request<unknown>('GET', `/api/v1/notifications${q ? `?${q}` : ''}`)
          return { content: [{ type: 'text', text: JSON.stringify({ success: true, data }, null, 2) }] }
        } catch (e) {
          return { content: [{ type: 'text', text: toolErrorText(e) }], isError: true }
        }
      },
    )
  }

  if (ok('get_recent_pages')) {
    server.registerTool(
      'get_recent_pages',
      {
        description: 'Recently visited pages for the signed-in user.',
        inputSchema: {},
      },
      async () => {
        try {
          const data = await client.request<unknown>('GET', '/api/v1/me/recent-pages')
          return { content: [{ type: 'text', text: JSON.stringify({ success: true, data }, null, 2) }] }
        } catch (e) {
          return { content: [{ type: 'text', text: toolErrorText(e) }], isError: true }
        }
      },
    )
  }
}
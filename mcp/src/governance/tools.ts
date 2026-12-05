import { z } from 'zod'
import type { McpServer } from '@modelcontextprotocol/sdk/server/mcp.js'
import type { McpConfig } from '../config.js'
import { toolErrorText } from '../errors.js'
import type { RaaviClient } from '../raavi-client.js'

export function registerGovernanceTools(
  server: McpServer,
  client: RaaviClient,
  _config: McpConfig,
  enabled: Set<string>,
): void {
  const ok = (name: string) => enabled.has(name)

  if (ok('get_knowledge_maintenance')) {
    server.registerTool(
      'get_knowledge_maintenance',
      {
        description:
          'Tenant-admin knowledge maintenance scan (stale content, review-due, near-duplicate titles). Requires workspace administrator.',
        inputSchema: {
          take: z.number().int().min(1).max(100).optional(),
        },
      },
      async ({ take }) => {
        try {
          const qs = take == null ? '' : `?take=${take}`
          const data = await client.request<unknown>('GET', `/api/v1/admin/knowledge-maintenance${qs}`)
          return { content: [{ type: 'text', text: JSON.stringify({ success: true, data }, null, 2) }] }
        } catch (e) {
          return { content: [{ type: 'text', text: toolErrorText(e) }], isError: true }
        }
      },
    )
  }

  if (ok('get_content_review_due')) {
    server.registerTool(
      'get_content_review_due',
      {
        description: 'Pages whose governance review date is due (stewardship metadata).',
        inputSchema: {
          ownerUserId: z.string().uuid().optional(),
          take: z.number().int().min(1).max(100).optional(),
        },
      },
      async ({ ownerUserId, take }) => {
        try {
          const params = new URLSearchParams()
          if (ownerUserId) params.set('ownerUserId', ownerUserId)
          if (take != null) params.set('take', String(take))
          const qs = params.toString()
          const data = await client.request<unknown>('GET', `/api/v1/content/review-due${qs ? `?${qs}` : ''}`)
          return { content: [{ type: 'text', text: JSON.stringify({ success: true, data }, null, 2) }] }
        } catch (e) {
          return { content: [{ type: 'text', text: toolErrorText(e) }], isError: true }
        }
      },
    )
  }

  if (ok('get_page_governance')) {
    server.registerTool(
      'get_page_governance',
      {
        description: 'Governance/stewardship metadata for one page (owner, review dates, status).',
        inputSchema: {
          pageId: z.string().uuid(),
        },
      },
      async ({ pageId }) => {
        try {
          const page = await client.request<{ governance?: unknown; id?: string; title?: string }>(
            'GET',
            `/api/v1/content/${encodeURIComponent(pageId)}`,
          )
          const slice = {
            pageId: page.id ?? pageId,
            title: page.title,
            governance: page.governance ?? null,
          }
          return { content: [{ type: 'text', text: JSON.stringify({ success: true, data: slice }, null, 2) }] }
        } catch (e) {
          return { content: [{ type: 'text', text: toolErrorText(e) }], isError: true }
        }
      },
    )
  }
}
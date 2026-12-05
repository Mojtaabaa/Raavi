import { z } from 'zod'
import type { McpServer } from '@modelcontextprotocol/sdk/server/mcp.js'
import type { McpConfig } from '../config.js'
import { extractDocPlainText } from '../doc-text.js'
import { toolErrorText } from '../errors.js'
import { RaaviClient } from '../raavi-client.js'
export function registerKnowledgeTools(
  server: McpServer,
  client: RaaviClient,
  config: McpConfig,
  enabled: Set<string>,
): void {
  const ok = (name: string) => enabled.has(name)

  if (ok('search_pages')) {
    server.registerTool(
      'search_pages',
      {
        description: 'Smart search wiki pages (keyword + optional vectors). Results respect your view permissions.',
        inputSchema: {
          q: z.string().min(1).max(500).describe('Search query'),
          space: z.string().max(64).optional().describe('Optional space key filter'),
          take: z.number().int().min(1).max(50).optional(),
        },
      },
      async ({ q, space, take }) => {
        try {
          const params = new URLSearchParams({ q })
          if (space) params.set('space', space)
          params.set('take', String(take ?? config.maxSearchResults))
          const data = await client.request<unknown>('GET', `/api/v1/ai/search?${params}`)
          return { content: [{ type: 'text', text: JSON.stringify({ success: true, data }, null, 2) }] }
        } catch (e) {
          return { content: [{ type: 'text', text: toolErrorText(e) }], isError: true }
        }
      },
    )
  }

  if (ok('ask_raavi')) {
    server.registerTool(
      'ask_raavi',
      {
        description: 'Ask the wiki using RAG over pages you can read. Returns answer and cited sources.',
        inputSchema: {
          question: z.string().min(1).max(4000),
          space: z.string().max(64).optional(),
        },
      },
      async ({ question, space }) => {
        try {
          const data = await client.request<unknown>('POST', '/api/v1/ai/ask', {
            question,
            space: space ?? null,
          })
          return { content: [{ type: 'text', text: JSON.stringify({ success: true, data }, null, 2) }] }
        } catch (e) {
          return { content: [{ type: 'text', text: toolErrorText(e) }], isError: true }
        }
      },
    )
  }

  if (ok('get_page')) {
    server.registerTool(
      'get_page',
      {
        description: 'Get page metadata and plain text from published content (or your draft if you are editing).',
        inputSchema: {
          pageId: z.string().uuid(),
          includeBody: z.boolean().optional().default(true),
        },
      },
      async ({ pageId, includeBody }) => {
        try {
          const page = await client.request<Record<string, unknown>>('GET', `/api/v1/content/${pageId}`)
          let plainText: string | undefined
          if (includeBody && page.body) {
            plainText = extractDocPlainText(page.body, config.maxPageTextChars)
          }
          const { body: _b, ...rest } = page
          return {
            content: [
              {
                type: 'text',
                text: JSON.stringify(
                  { success: true, data: { ...rest, plainText, url: `${client.baseUrl}/wiki/${page.spaceKey ?? ''}/pages/${pageId}` } },
                  null,
                  2,
                ),
              },
            ],
          }
        } catch (e) {
          return { content: [{ type: 'text', text: toolErrorText(e) }], isError: true }
        }
      },
    )
  }

  if (ok('get_page_summary')) {
    server.registerTool(
      'get_page_summary',
      {
        description: 'AI summary of a single page you can view (tenant AI must be enabled).',
        inputSchema: { pageId: z.string().uuid() },
      },
      async ({ pageId }) => {
        try {
          const data = await client.request<unknown>('POST', `/api/v1/ai/pages/${pageId}/summary`)
          return { content: [{ type: 'text', text: JSON.stringify({ success: true, data }, null, 2) }] }
        } catch (e) {
          return { content: [{ type: 'text', text: toolErrorText(e) }], isError: true }
        }
      },
    )
  }

  if (ok('get_space_info')) {
    server.registerTool(
      'get_space_info',
      {
        description: 'Get space metadata and your rights for a space key.',
        inputSchema: { spaceKey: z.string().min(1).max(64) },
      },
      async ({ spaceKey }) => {
        try {
          const data = await client.request<unknown>('GET', `/api/v1/spaces/${encodeURIComponent(spaceKey)}`)
          return { content: [{ type: 'text', text: JSON.stringify({ success: true, data }, null, 2) }] }
        } catch (e) {
          return { content: [{ type: 'text', text: toolErrorText(e) }], isError: true }
        }
      },
    )
  }

  if (ok('get_page_tree')) {
    server.registerTool(
      'get_page_tree',
      {
        description: 'List visible child pages in a space (optional parent id for subtree).',
        inputSchema: {
          spaceKey: z.string().min(1).max(64),
          parentId: z.string().uuid().optional(),
        },
      },
      async ({ spaceKey, parentId }) => {
        try {
          const params = parentId ? `?parentId=${parentId}` : ''
          const data = await client.request<unknown>(
            'GET',
            `/api/v1/spaces/${encodeURIComponent(spaceKey)}/tree${params}`,
          )
          return { content: [{ type: 'text', text: JSON.stringify({ success: true, data }, null, 2) }] }
        } catch (e) {
          return { content: [{ type: 'text', text: toolErrorText(e) }], isError: true }
        }
      },
    )
  }

  if (ok('get_related_pages')) {
    server.registerTool(
      'get_related_pages',
      {
        description: 'Knowledge relationships declared on a page.',
        inputSchema: { pageId: z.string().uuid() },
      },
      async ({ pageId }) => {
        try {
          const data = await client.request<unknown>('GET', `/api/v1/content/${pageId}/relationships`)
          return { content: [{ type: 'text', text: JSON.stringify({ success: true, data }, null, 2) }] }
        } catch (e) {
          return { content: [{ type: 'text', text: toolErrorText(e) }], isError: true }
        }
      },
    )
  }

  if (ok('get_page_history')) {
    server.registerTool(
      'get_page_history',
      {
        description: 'Published version list for a page.',
        inputSchema: { pageId: z.string().uuid() },
      },
      async ({ pageId }) => {
        try {
          const data = await client.request<unknown>('GET', `/api/v1/content/${pageId}/versions`)
          return { content: [{ type: 'text', text: JSON.stringify({ success: true, data }, null, 2) }] }
        } catch (e) {
          return { content: [{ type: 'text', text: toolErrorText(e) }], isError: true }
        }
      },
    )
  }

  if (ok('compare_page_versions')) {
    server.registerTool(
      'compare_page_versions',
      {
        description: 'Diff two published versions (from/to version numbers).',
        inputSchema: {
          pageId: z.string().uuid(),
          from: z.number().int().min(1),
          to: z.union([z.number().int().min(1), z.literal('draft')]),
        },
      },
      async ({ pageId, from, to }) => {
        try {
          const params = new URLSearchParams({ from: String(from), to: String(to) })
          const data = await client.request<unknown>('GET', `/api/v1/content/${pageId}/diff?${params}`)
          return { content: [{ type: 'text', text: JSON.stringify({ success: true, data }, null, 2) }] }
        } catch (e) {
          return { content: [{ type: 'text', text: toolErrorText(e) }], isError: true }
        }
      },
    )
  }
}
import { z } from 'zod'
import type { McpServer } from '@modelcontextprotocol/sdk/server/mcp.js'
import type { McpConfig } from '../config.js'
import { toolErrorText } from '../errors.js'
import { RaaviClient } from '../raavi-client.js'

export const PROMPT_HUB_TOOLS = ['list_prompts', 'get_prompt', 'render_prompt'] as const

export function registerPromptHubTools(
  server: McpServer,
  client: RaaviClient,
  _config: McpConfig,
  enabled: Set<string>,
): void {
  const ok = (name: string) => enabled.has(name)

  if (ok('list_prompts')) {
    server.registerTool(
      'list_prompts',
      {
        description:
          'List published Prompt Hub prompts you may access (ADR-052). Does not execute AI.',
        inputSchema: {
          scope: z.enum(['public', 'mine', 'all']).optional().default('public'),
          q: z.string().max(200).optional(),
          context: z.string().max(64).optional().describe('Filter by context kind, e.g. page, generic'),
          take: z.number().int().min(1).max(50).optional(),
          skip: z.number().int().min(0).max(1000).optional(),
        },
      },
      async ({ scope, q, context, take, skip }) => {
        try {
          const params = new URLSearchParams({ scope, take: String(take ?? 25), skip: String(skip ?? 0) })
          if (q) params.set('q', q)
          if (context) params.set('context', context)
          params.set('status', 'Published')
          const data = await client.request<unknown>('GET', `/api/v1/prompts?${params}`)
          return { content: [{ type: 'text', text: JSON.stringify({ success: true, data }, null, 2) }] }
        } catch (e) {
          return { content: [{ type: 'text', text: toolErrorText(e) }], isError: true }
        }
      },
    )
  }

  if (ok('get_prompt')) {
    server.registerTool(
      'get_prompt',
      {
        description: 'Get one Prompt Hub prompt metadata and published version summary.',
        inputSchema: { promptId: z.string().uuid() },
      },
      async ({ promptId }) => {
        try {
          const data = await client.request<unknown>('GET', `/api/v1/prompts/${promptId}`)
          return { content: [{ type: 'text', text: JSON.stringify({ success: true, data }, null, 2) }] }
        } catch (e) {
          return { content: [{ type: 'text', text: toolErrorText(e) }], isError: true }
        }
      },
    )
  }

  if (ok('render_prompt')) {
    server.registerTool(
      'render_prompt',
      {
        description:
          'Render a Prompt Hub template with context/inputs (preview text only). Does not call AI or record a use unless you separately run AI in Raavi.',
        inputSchema: {
          promptId: z.string().uuid(),
          contextKind: z.string().max(64).optional().describe('e.g. page, generic, selection'),
          pageId: z.string().uuid().optional(),
          spaceKey: z.string().max(64).optional(),
          selectedText: z.string().max(8000).optional(),
          section: z.string().max(500).optional(),
          inputs: z.record(z.unknown()).optional(),
          truncate: z.boolean().optional(),
          locale: z.string().max(16).optional(),
        },
      },
      async ({ promptId, contextKind, pageId, spaceKey, selectedText, section, inputs, truncate, locale }) => {
        try {
          const context =
            contextKind || pageId || spaceKey || selectedText || section
              ? {
                  kind: contextKind ?? 'generic',
                  pageId: pageId ?? null,
                  spaceKey: spaceKey ?? null,
                  selectedText: selectedText ?? null,
                  section: section ?? null,
                  pageIds: null,
                  reference: null,
                  text: null,
                }
              : null
          const body = {
            versionId: null,
            context,
            inputs: inputs ?? null,
            truncate: truncate ?? false,
            locale: locale ?? null,
          }
          const data = await client.request<unknown>('POST', `/api/v1/prompts/${promptId}/render`, body)
          return { content: [{ type: 'text', text: JSON.stringify({ success: true, data }, null, 2) }] }
        } catch (e) {
          return { content: [{ type: 'text', text: toolErrorText(e) }], isError: true }
        }
      },
    )
  }
}
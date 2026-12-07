import { z } from 'zod'
import type { McpServer } from '@modelcontextprotocol/sdk/server/mcp.js'
import type { McpConfig } from '../config.js'
import { toolErrorText } from '../errors.js'
import type { RaaviClient } from '../raavi-client.js'
import { fetchPart, formatComposite } from './safe-parts.js'

/** Phase 9 — read-only bundles over Prompt Hub, EKOS, and inbox REST (5c+). */
export const PHASE_9_COMPOSITE_TOOLS = [
  'get_my_day_context',
  'get_page_ekos_context',
  'get_page_prompt_context',
] as const

export function registerPhase9CompositeTools(
  server: McpServer,
  client: RaaviClient,
  _config: McpConfig,
  enabled: Set<string>,
): void {
  const ok = (name: string) => enabled.has(name)

  if (ok('get_my_day_context')) {
    server.registerTool(
      'get_my_day_context',
      {
        description:
          'Read-only My Day bundle: quick captures, unread notifications, recent pages, and task mine inbox (partial errors per slice).',
        inputSchema: {
          includeTasks: z.boolean().optional().describe('Include GET /tasks/mine/inbox (default true)'),
        },
      },
      async ({ includeTasks }) => {
        try {
          const parts = {
            captures: await fetchPart('captures', () => client.request<unknown>('GET', '/api/v1/me/captures')),
            notifications: await fetchPart('notifications', () =>
              client.request<unknown>('GET', '/api/v1/notifications?unreadOnly=true'),
            ),
            recentPages: await fetchPart('recentPages', () => client.request<unknown>('GET', '/api/v1/me/recent-pages')),
            taskInbox:
              includeTasks === false
                ? { label: 'taskInbox', error: 'skipped' }
                : await fetchPart('taskInbox', () => client.request<unknown>('GET', '/api/v1/tasks/mine/inbox')),
          }
          const { parts: data, partialErrors } = formatComposite(parts)
          const errs = partialErrors.filter((e) => e.error !== 'skipped')
          return {
            content: [
              {
                type: 'text',
                text: JSON.stringify(
                  { success: true, data: { ...data, partialErrors: errs.length ? errs : undefined } },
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

  if (ok('get_page_ekos_context')) {
    server.registerTool(
      'get_page_ekos_context',
      {
        description:
          'Read-only EKOS page bundle: page metadata, custom fields, relationships, knowledge graph (depth 1), and Jira links.',
        inputSchema: {
          pageId: z.string().uuid(),
          graphDepth: z.number().int().min(1).max(3).optional(),
          includeSummary: z.boolean().optional().describe('Request AI page summary when enabled (may fail if AI off)'),
        },
      },
      async ({ pageId, graphDepth, includeSummary }) => {
        try {
          const depth = graphDepth ?? 1
          const enc = encodeURIComponent(pageId)
          const parts = {
            page: await fetchPart('page', () => client.request<unknown>('GET', `/api/v1/content/${enc}`)),
            customFields: await fetchPart('customFields', () =>
              client.request<unknown>('GET', `/api/v1/content/${enc}/custom-fields`),
            ),
            relationships: await fetchPart('relationships', () =>
              client.request<unknown>('GET', `/api/v1/content/${enc}/relationships`),
            ),
            graph: await fetchPart('graph', () =>
              client.request<unknown>('GET', `/api/v1/content/${enc}/graph?depth=${depth}`),
            ),
            jiraLinks: await fetchPart('jiraLinks', () =>
              client.request<unknown>('GET', `/api/v1/pages/${enc}/jira-links`),
            ),
            summary:
              includeSummary !== true
                ? { label: 'summary', error: 'skipped' }
                : await fetchPart('summary', () => client.request<unknown>('POST', `/api/v1/ai/pages/${enc}/summary`, {})),
          }
          const { parts: data, partialErrors } = formatComposite(parts)
          const errs = partialErrors.filter((e) => e.error !== 'skipped')
          return {
            content: [
              {
                type: 'text',
                text: JSON.stringify(
                  { success: true, data: { pageId, graphDepth: depth, ...data, partialErrors: errs.length ? errs : undefined } },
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

  if (ok('get_page_prompt_context')) {
    server.registerTool(
      'get_page_prompt_context',
      {
        description:
          'Read-only Prompt Hub helper: load page + custom fields, then render a published prompt for that page (preview text only; no AI execute).',
        inputSchema: {
          promptId: z.string().uuid(),
          pageId: z.string().uuid(),
          inputs: z.record(z.unknown()).optional(),
          truncate: z.boolean().optional(),
          locale: z.string().max(16).optional(),
        },
      },
      async ({ promptId, pageId, inputs, truncate, locale }) => {
        try {
          const enc = encodeURIComponent(pageId)
          const parts = {
            page: await fetchPart('page', () => client.request<unknown>('GET', `/api/v1/content/${enc}`)),
            customFields: await fetchPart('customFields', () =>
              client.request<unknown>('GET', `/api/v1/content/${enc}/custom-fields`),
            ),
          }
          const pageData = parts.page.data as { spaceKey?: string; title?: string } | undefined
          const render = await fetchPart('renderedPrompt', () =>
            client.request<unknown>('POST', `/api/v1/prompts/${encodeURIComponent(promptId)}/render`, {
              versionId: null,
              context: {
                kind: 'page',
                pageId,
                spaceKey: pageData?.spaceKey ?? null,
                selectedText: null,
                section: null,
                pageIds: null,
                reference: null,
                text: null,
              },
              inputs: inputs ?? null,
              truncate: truncate ?? false,
              locale: locale ?? null,
            }),
          )
          const merged = { ...parts, renderedPrompt: render }
          const { parts: data, partialErrors } = formatComposite(merged)
          return {
            content: [
              {
                type: 'text',
                text: JSON.stringify(
                  {
                    success: true,
                    data: { promptId, pageId, pageTitle: pageData?.title, ...data, partialErrors: partialErrors.length ? partialErrors : undefined },
                  },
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
}
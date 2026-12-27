import { z } from 'zod'
import type { McpServer } from '@modelcontextprotocol/sdk/server/mcp.js'
import type { McpConfig } from '../config.js'
import { toolErrorText } from '../errors.js'
import type { RaaviClient } from '../raavi-client.js'
import { fetchPart, formatComposite } from './safe-parts.js'
import {
  buildPageQualitySnapshot,
  findMissingKnowledgeLinks,
  parseMaintenanceSuggestions,
  parseRelationships,
  parseReviewDueList,
  summarizeMaintenance,
} from './knowledge-quality.js'
import type { PageQualitySnapshot } from './knowledge-quality.js'
import { registerPhase9CompositeTools } from './phase9-tools.js'

const isoDate = z.string().regex(/^\d{4}-\d{2}-\d{2}$/, 'ISO date YYYY-MM-DD')

function defaultDateWindow(days = 14): { from: string; to: string } {
  const start = new Date()
  const end = new Date(start)
  end.setUTCDate(end.getUTCDate() + days)
  const fmt = (d: Date) => d.toISOString().slice(0, 10)
  return { from: fmt(start), to: fmt(end) }
}

async function fetchPageQualitySnapshot(client: RaaviClient, pageId: string): Promise<PageQualitySnapshot> {
  const parts = {
    page: await fetchPart('page', () =>
      client.request<{ id?: string; title?: string; governance?: unknown; spaceKey?: string }>(
        'GET',
        `/api/v1/content/${encodeURIComponent(pageId)}`,
      ),
    ),
    relationships: await fetchPart('relationships', () =>
      client.request<unknown>('GET', `/api/v1/content/${encodeURIComponent(pageId)}/relationships`),
    ),
  }
  const { partialErrors } = formatComposite(parts)
  return buildPageQualitySnapshot(pageId, parts.page.data, parts.relationships.data, partialErrors)
}

export function registerCompositeTools(
  server: McpServer,
  client: RaaviClient,
  _config: McpConfig,
  enabled: Set<string>,
): void {
  const ok = (name: string) => enabled.has(name)

  if (ok('analyze_project_context')) {
    server.registerTool(
      'analyze_project_context',
      {
        description:
          'Read-only bundle: space metadata, page tree, task board snapshot, and calendar occurrences for one space (Phase 5 composite).',
        inputSchema: {
          spaceKey: z.string().min(1).max(64),
          parentId: z.string().uuid().optional(),
          calendarFrom: isoDate.optional(),
          calendarTo: isoDate.optional(),
          includeTasks: z.boolean().optional(),
          includeCalendar: z.boolean().optional(),
        },
      },
      async ({ spaceKey, parentId, calendarFrom, calendarTo, includeTasks, includeCalendar }) => {
        try {
          const win = defaultDateWindow()
          const from = calendarFrom ?? win.from
          const to = calendarTo ?? win.to
          const treeQs = parentId ? `?parentId=${parentId}` : ''

          const parts = {
            space: await fetchPart('space', () => client.request<unknown>('GET', `/api/v1/spaces/${encodeURIComponent(spaceKey)}`)),
            pageTree: await fetchPart('pageTree', () =>
              client.request<unknown>('GET', `/api/v1/spaces/${encodeURIComponent(spaceKey)}/tree${treeQs}`),
            ),
            tasks:
              includeTasks === false
                ? { label: 'tasks', error: 'skipped' }
                : await fetchPart('tasks', () =>
                    client.request<unknown>('GET', `/api/v1/spaces/${encodeURIComponent(spaceKey)}/tasks/board`),
                  ),
            calendar:
              includeCalendar === false
                ? { label: 'calendar', error: 'skipped' }
                : await fetchPart('calendar', () =>
                    client.request<unknown>(
                      'GET',
                      `/api/v1/spaces/${encodeURIComponent(spaceKey)}/calendar/occurrences?from=${from}&to=${to}`,
                    ),
                  ),
          }
          const { parts: data, partialErrors } = formatComposite(parts)
          const errs = partialErrors.filter((e) => e.error !== 'skipped')
          return {
            content: [
              {
                type: 'text',
                text: JSON.stringify(
                  { success: true, data: { spaceKey, window: { from, to }, ...data, partialErrors: errs.length ? errs : undefined } },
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

  if (ok('page_knowledge_quality')) {
    server.registerTool(
      'page_knowledge_quality',
      {
        description:
          'Read-only snapshot for one page: governance metadata + knowledge relationships (for stewards and editors).',
        inputSchema: {
          pageId: z.string().uuid(),
        },
      },
      async ({ pageId }) => {
        try {
          const snapshot = await fetchPageQualitySnapshot(client, pageId)
          return {
            content: [
              {
                type: 'text',
                text: JSON.stringify({ success: true, data: snapshot }, null, 2),
              },
            ],
          }
        } catch (e) {
          return { content: [{ type: 'text', text: toolErrorText(e) }], isError: true }
        }
      },
    )
  }

  if (ok('batch_review_due_knowledge_quality')) {
    server.registerTool(
      'batch_review_due_knowledge_quality',
      {
        description:
          'Governance composite (Phase 5b): list review-due pages, then fetch governance + relationships for each (capped). Same slices as `page_knowledge_quality` per page.',
        inputSchema: {
          reviewDueTake: z.number().int().min(1).max(100).optional(),
          ownerUserId: z.string().uuid().optional(),
          /** Max pages to expand with full governance/relationship detail (defaults to min(reviewDueTake, 25)). */
          maxPageDetails: z.number().int().min(0).max(50).optional(),
        },
      },
      async ({ reviewDueTake, ownerUserId, maxPageDetails }) => {
        try {
          const take = reviewDueTake ?? 25
          const params = new URLSearchParams()
          if (ownerUserId) params.set('ownerUserId', ownerUserId)
          params.set('take', String(take))
          const rQs = params.toString()

          const duePart = await fetchPart('reviewDue', () =>
            client.request<unknown>('GET', `/api/v1/content/review-due?${rQs}`),
          )
          if (!duePart.data) {
            return {
              content: [
                {
                  type: 'text',
                  text: JSON.stringify(
                    { success: false, error: duePart.error ?? 'Review-due list unavailable' },
                    null,
                    2,
                  ),
                },
              ],
              isError: true,
            }
          }

          const dueItems = parseReviewDueList(duePart.data)
          const detailCap = maxPageDetails ?? Math.min(take, 25)
          const toDetail = dueItems.slice(0, detailCap)
          const pageDetails: PageQualitySnapshot[] = []
          for (const item of toDetail) {
            pageDetails.push(await fetchPageQualitySnapshot(client, item.id))
          }

          return {
            content: [
              {
                type: 'text',
                text: JSON.stringify(
                  {
                    success: true,
                    data: {
                      reviewDueTake: take,
                      reviewDueCount: dueItems.length,
                      reviewDuePages: dueItems,
                      pageDetailsFetched: pageDetails.length,
                      pageDetails,
                      pagesNotExpanded:
                        dueItems.length > pageDetails.length
                          ? dueItems.length - pageDetails.length
                          : 0,
                      nextSteps:
                        'Use update_page_governance (prepare → approve → commit) to mark reviewed or reschedule; use create_knowledge_relation when maintenance suggests links.',
                    },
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

  if (ok('missing_knowledge_links')) {
    server.registerTool(
      'missing_knowledge_links',
      {
        description:
          'Governance composite (Phase 5b): maintenance scan + relationship lookups for near-duplicates that are not linked yet. Suggests `create_knowledge_relation` (human approval required).',
        inputSchema: {
          maintenanceTake: z.number().int().min(1).max(100).optional(),
          maxRelationshipLookups: z.number().int().min(1).max(40).optional(),
        },
      },
      async ({ maintenanceTake, maxRelationshipLookups }) => {
        try {
          const take = maintenanceTake ?? 50
          const maxLookups = maxRelationshipLookups ?? 20
          const maintenancePart = await fetchPart('maintenance', () =>
            client.request<unknown>('GET', `/api/v1/admin/knowledge-maintenance?take=${take}`),
          )
          if (!maintenancePart.data) {
            return {
              content: [
                {
                  type: 'text',
                  text: JSON.stringify(
                    {
                      success: false,
                      error: maintenancePart.error ?? 'Maintenance scan unavailable',
                    },
                    null,
                    2,
                  ),
                },
              ],
              isError: true,
            }
          }

          const rows = parseMaintenanceSuggestions(maintenancePart.data)
          const summary = summarizeMaintenance(rows)
          const duplicates = rows.filter((r) => r.kind === 'near_duplicate' && r.relatedContentId)

          const pageIds = new Set<string>()
          for (const row of duplicates) {
            pageIds.add(row.contentId)
            if (row.relatedContentId) pageIds.add(row.relatedContentId)
            if (pageIds.size >= maxLookups * 2) break
          }
          const toFetch = [...pageIds].slice(0, maxLookups)

          const relationshipsByPage = new Map<string, ReturnType<typeof parseRelationships>>()
          const lookupErrors: { pageId: string; error: string }[] = []
          for (const id of toFetch) {
            const part = await fetchPart(`rel:${id}`, () =>
              client.request<unknown>('GET', `/api/v1/content/${encodeURIComponent(id)}/relationships`),
            )
            if (part.data) relationshipsByPage.set(id, parseRelationships(part.data))
            else if (part.error) lookupErrors.push({ pageId: id, error: part.error })
          }

          const linkGaps = findMissingKnowledgeLinks(rows, relationshipsByPage)
          const reviewDue = rows.filter((r) => r.kind === 'review_due')
          const stale = rows.filter((r) => r.kind === 'stale')

          return {
            content: [
              {
                type: 'text',
                text: JSON.stringify(
                  {
                    success: true,
                    data: {
                      maintenanceSummary: summary,
                      maintenanceTake: take,
                      relationshipsFetchedForPages: toFetch.length,
                      linkGaps,
                      reviewDueHighlights: reviewDue.slice(0, 15),
                      staleHighlights: stale.slice(0, 15),
                      relationshipLookupErrors: lookupErrors.length ? lookupErrors : undefined,
                      nextSteps:
                        'For each linkGaps entry, an agent may call create_knowledge_relation (prepare → approve → commit) with sourceContentId=contentId, targetContentId=relatedContentId, relationshipType=RelatedTo.',
                    },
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

  if (ok('review_knowledge_quality')) {
    server.registerTool(
      'review_knowledge_quality',
      {
        description:
          'Read-only bundle: tenant knowledge-maintenance scan plus pages with review due (Governance composite).',
        inputSchema: {
          maintenanceTake: z.number().int().min(1).max(100).optional(),
          reviewDueTake: z.number().int().min(1).max(100).optional(),
          ownerUserId: z.string().uuid().optional(),
        },
      },
      async ({ maintenanceTake, reviewDueTake, ownerUserId }) => {
        try {
          const mQs = maintenanceTake == null ? '' : `?take=${maintenanceTake}`
          const params = new URLSearchParams()
          if (ownerUserId) params.set('ownerUserId', ownerUserId)
          if (reviewDueTake != null) params.set('take', String(reviewDueTake))
          const rQs = params.toString()

          const parts = {
            maintenance: await fetchPart('maintenance', () =>
              client.request<unknown>('GET', `/api/v1/admin/knowledge-maintenance${mQs}`),
            ),
            reviewDue: await fetchPart('reviewDue', () =>
              client.request<unknown>('GET', `/api/v1/content/review-due${rQs ? `?${rQs}` : ''}`),
            ),
          }
          const { parts: data, partialErrors } = formatComposite(parts)
          return {
            content: [
              {
                type: 'text',
                text: JSON.stringify(
                  { success: true, data: { ...data, partialErrors: partialErrors.length ? partialErrors : undefined } },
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

  if (ok('project_status_report')) {
    server.registerTool(
      'project_status_report',
      {
        description:
          'Read-only bundle: task board, workload for a date range, optional page Jira links and AI page summary (Project Manager composite).',
        inputSchema: {
          spaceKey: z.string().min(1).max(64),
          from: isoDate,
          to: isoDate,
          pageId: z.string().uuid().optional(),
          includePageSummary: z.boolean().optional(),
          workloadBucket: z.enum(['day', 'week']).optional(),
        },
      },
      async ({ spaceKey, from, to, pageId, includePageSummary, workloadBucket }) => {
        try {
          const wlParams = new URLSearchParams({ from, to })
          if (workloadBucket) wlParams.set('bucket', workloadBucket)

          const parts: Record<string, Awaited<ReturnType<typeof fetchPart<unknown>>>> = {
            taskBoard: await fetchPart('taskBoard', () =>
              client.request<unknown>('GET', `/api/v1/spaces/${encodeURIComponent(spaceKey)}/tasks/board`),
            ),
            workload: await fetchPart('workload', () =>
              client.request<unknown>('GET', `/api/v1/spaces/${encodeURIComponent(spaceKey)}/workload?${wlParams}`),
            ),
          }

          if (pageId) {
            parts.pageJiraLinks = await fetchPart('pageJiraLinks', () =>
              client.request<unknown>('GET', `/api/v1/pages/${encodeURIComponent(pageId)}/jira-links`),
            )
            if (includePageSummary !== false) {
              parts.pageSummary = await fetchPart('pageSummary', () =>
                client.request<unknown>('POST', `/api/v1/ai/pages/${encodeURIComponent(pageId)}/summary`),
              )
            }
          }

          const { parts: data, partialErrors } = formatComposite(parts)
          return {
            content: [
              {
                type: 'text',
                text: JSON.stringify(
                  {
                    success: true,
                    data: { spaceKey, window: { from, to }, pageId: pageId ?? null, ...data, partialErrors: partialErrors.length ? partialErrors : undefined },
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

  if (ok('doc_vs_jira_coverage')) {
    server.registerTool(
      'doc_vs_jira_coverage',
      {
        description:
          'Compare Jira issues linked on a wiki page with a Jira search result set (read-only; Developer/Governance composite).',
        inputSchema: {
          pageId: z.string().uuid(),
          connectorId: z.string().uuid(),
          jiraQuery: z.string().min(1).max(500),
        },
      },
      async ({ pageId, connectorId, jiraQuery }) => {
        try {
          const linksPart = await fetchPart('pageJiraLinks', () =>
            client.request<unknown>('GET', `/api/v1/pages/${encodeURIComponent(pageId)}/jira-links`),
          )
          const searchPart = await fetchPart('jiraSearch', () => {
            const params = new URLSearchParams({ q: jiraQuery })
            return client.request<unknown>(
              'GET',
              `/api/v1/integrations/jira/connectors/${encodeURIComponent(connectorId)}/search?${params}`,
            )
          })

          const linkedKeys = new Set<string>()
          if (linksPart.data && Array.isArray(linksPart.data)) {
            for (const row of linksPart.data as { issueKey?: string }[]) {
              if (row.issueKey) linkedKeys.add(row.issueKey.toUpperCase())
            }
          }

          const searchKeys = new Set<string>()
          const searchRows: { issueKey?: string; key?: string }[] = []
          if (searchPart.data && typeof searchPart.data === 'object' && searchPart.data !== null) {
            const raw = searchPart.data as { items?: unknown[]; issues?: unknown[] }
            const list = (raw.items ?? raw.issues ?? searchPart.data) as unknown
            if (Array.isArray(list)) {
              for (const row of list as { issueKey?: string; key?: string }[]) {
                searchRows.push(row)
                const k = (row.issueKey ?? row.key)?.toUpperCase()
                if (k) searchKeys.add(k)
              }
            }
          }

          const linkedOnPageOnly = [...linkedKeys].filter((k) => !searchKeys.has(k))
          const inSearchNotLinked = [...searchKeys].filter((k) => !linkedKeys.has(k))

          const { parts, partialErrors } = formatComposite({ pageJiraLinks: linksPart, jiraSearch: searchPart })
          return {
            content: [
              {
                type: 'text',
                text: JSON.stringify(
                  {
                    success: true,
                    data: {
                      pageId,
                      connectorId,
                      jiraQuery,
                      ...parts,
                      coverage: {
                        linkedOnPage: [...linkedKeys].sort(),
                        inSearchResult: [...searchKeys].sort(),
                        linkedNotInSearch: linkedOnPageOnly.sort(),
                        inSearchNotLinkedOnPage: inSearchNotLinked.sort(),
                        searchResultCount: searchRows.length,
                      },
                      partialErrors: partialErrors.length ? partialErrors : undefined,
                    },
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

  registerPhase9CompositeTools(server, client, _config, enabled)
}
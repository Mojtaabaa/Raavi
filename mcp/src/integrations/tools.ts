import { z } from 'zod'
import type { McpServer } from '@modelcontextprotocol/sdk/server/mcp.js'
import type { McpConfig } from '../config.js'
import { toolErrorText } from '../errors.js'
import type { RaaviClient } from '../raavi-client.js'

export function registerIntegrationTools(
  server: McpServer,
  client: RaaviClient,
  _config: McpConfig,
  enabled: Set<string>,
): void {
  const ok = (name: string) => enabled.has(name)

  if (ok('list_issue_connectors')) {
    server.registerTool(
      'list_issue_connectors',
      {
        description: 'Enabled issue connectors (Jira/GitHub/GitLab) visible to the current user.',
        inputSchema: {},
      },
      async () => {
        try {
          const data = await client.request<unknown>('GET', '/api/v1/integrations/issues/connectors')
          return { content: [{ type: 'text', text: JSON.stringify({ success: true, data }, null, 2) }] }
        } catch (e) {
          return { content: [{ type: 'text', text: toolErrorText(e) }], isError: true }
        }
      },
    )
  }

  if (ok('lookup_external_issue')) {
    server.registerTool(
      'lookup_external_issue',
      {
        description: 'Resolve an issue key or id through a connector (read-only metadata).',
        inputSchema: {
          connectorId: z.string().uuid(),
          reference: z.string().min(1).max(128),
        },
      },
      async ({ connectorId, reference }) => {
        try {
          const params = new URLSearchParams({ connector: connectorId, reference })
          const data = await client.request<unknown>('GET', `/api/v1/integrations/issues/lookup?${params}`)
          return { content: [{ type: 'text', text: JSON.stringify({ success: true, data }, null, 2) }] }
        } catch (e) {
          return { content: [{ type: 'text', text: toolErrorText(e) }], isError: true }
        }
      },
    )
  }

  if (ok('search_jira_issues')) {
    server.registerTool(
      'search_jira_issues',
      {
        description: 'Search Jira issues on a Jira connector (JQL text passed to connector search API).',
        inputSchema: {
          connectorId: z.string().uuid(),
          q: z.string().min(1).max(500),
        },
      },
      async ({ connectorId, q }) => {
        try {
          const params = new URLSearchParams({ q })
          const data = await client.request<unknown>(
            'GET',
            `/api/v1/integrations/jira/connectors/${encodeURIComponent(connectorId)}/search?${params}`,
          )
          return { content: [{ type: 'text', text: JSON.stringify({ success: true, data }, null, 2) }] }
        } catch (e) {
          return { content: [{ type: 'text', text: toolErrorText(e) }], isError: true }
        }
      },
    )
  }

  if (ok('get_page_jira_links')) {
    server.registerTool(
      'get_page_jira_links',
      {
        description: 'Jira issue links declared on a wiki page (read-only; respects page view permission).',
        inputSchema: {
          pageId: z.string().uuid(),
        },
      },
      async ({ pageId }) => {
        try {
          const data = await client.request<unknown>(
            'GET',
            `/api/v1/pages/${encodeURIComponent(pageId)}/jira-links`,
          )
          return { content: [{ type: 'text', text: JSON.stringify({ success: true, data }, null, 2) }] }
        } catch (e) {
          return { content: [{ type: 'text', text: toolErrorText(e) }], isError: true }
        }
      },
    )
  }
}
import { z } from 'zod'
import type { McpServer } from '@modelcontextprotocol/sdk/server/mcp.js'
import type { McpConfig } from '../config.js'
import { toolErrorText } from '../errors.js'
import { RaaviClient } from '../raavi-client.js'

const CHANNEL = 'mcp'

const quoteSchema = z
  .object({
    exact: z.string().max(500).optional(),
    prefix: z.string().max(500).optional(),
    suffix: z.string().max(500).optional(),
    anchorJson: z.string().max(8000).optional(),
  })
  .optional()

async function prepare(client: RaaviClient, config: McpConfig, operationType: string, args: Record<string, unknown>) {
  return client.request<unknown>('POST', '/api/v1/agent-operations/prepare', {
    operationType,
    channel: CHANNEL,
    clientId: config.clientId,
    arguments: args,
  })
}

export function registerIntegrationAgentWriteTools(
  server: McpServer,
  client: RaaviClient,
  config: McpConfig,
  enabled: Set<string>,
): void {
  const ok = (name: string) => enabled.has(name)

  if (ok('link_jira_issue_to_page')) {
    server.registerTool(
      'link_jira_issue_to_page',
      {
        description: 'Prepare linking an existing Jira issue to a Raavi page (jira.page.link).',
        inputSchema: {
          pageId: z.string().uuid(),
          connectorId: z.string().uuid(),
          issueKeyOrId: z.string().min(1).max(64),
          quote: quoteSchema,
        },
      },
      async (args) => {
        try {
          const data = await prepare(client, config, 'jira.page.link', args)
          return { content: [{ type: 'text', text: JSON.stringify({ success: true, data }, null, 2) }] }
        } catch (e) {
          return { content: [{ type: 'text', text: toolErrorText(e) }], isError: true }
        }
      },
    )
  }

  if (ok('unlink_jira_issue_from_page')) {
    server.registerTool(
      'unlink_jira_issue_from_page',
      {
        description: 'Prepare removing a Jira page link (jira.page.unlink). Does not delete the Jira issue.',
        inputSchema: {
          pageId: z.string().uuid(),
          linkId: z.string().uuid(),
        },
      },
      async (args) => {
        try {
          const data = await prepare(client, config, 'jira.page.unlink', args)
          return { content: [{ type: 'text', text: JSON.stringify({ success: true, data }, null, 2) }] }
        } catch (e) {
          return { content: [{ type: 'text', text: toolErrorText(e) }], isError: true }
        }
      },
    )
  }

  if (ok('create_jira_issue')) {
    server.registerTool(
      'create_jira_issue',
      {
        description:
          'Prepare creating a Jira issue and linking it to a Raavi page (jira.page.issue.create). Jira is mutated only after approval at commit.',
        inputSchema: {
          pageId: z.string().uuid(),
          connectorId: z.string().uuid(),
          projectKey: z.string().min(1).max(64),
          issueTypeId: z.string().min(1).max(64),
          summary: z.string().max(255).optional(),
          description: z.string().max(32000).optional(),
          appendSourceTemplate: z.boolean().optional(),
          quote: quoteSchema,
        },
      },
      async (args) => {
        try {
          const data = await prepare(client, config, 'jira.page.issue.create', args)
          return { content: [{ type: 'text', text: JSON.stringify({ success: true, data }, null, 2) }] }
        } catch (e) {
          return { content: [{ type: 'text', text: toolErrorText(e) }], isError: true }
        }
      },
    )
  }

  if (ok('link_jira_issue_to_task')) {
    server.registerTool(
      'link_jira_issue_to_task',
      {
        description: 'Prepare linking an existing Jira issue to a Raavi task (jira.task.link).',
        inputSchema: {
          taskId: z.string().uuid(),
          connectorId: z.string().uuid(),
          issueKeyOrId: z.string().min(1).max(64),
          quote: quoteSchema,
        },
      },
      async (args) => {
        try {
          const data = await prepare(client, config, 'jira.task.link', args)
          return { content: [{ type: 'text', text: JSON.stringify({ success: true, data }, null, 2) }] }
        } catch (e) {
          return { content: [{ type: 'text', text: toolErrorText(e) }], isError: true }
        }
      },
    )
  }

  if (ok('unlink_jira_issue_from_task')) {
    server.registerTool(
      'unlink_jira_issue_from_task',
      {
        description: 'Prepare removing a Jira task link (jira.task.unlink). Does not delete the Jira issue.',
        inputSchema: {
          taskId: z.string().uuid(),
          linkId: z.string().uuid(),
        },
      },
      async (args) => {
        try {
          const data = await prepare(client, config, 'jira.task.unlink', args)
          return { content: [{ type: 'text', text: JSON.stringify({ success: true, data }, null, 2) }] }
        } catch (e) {
          return { content: [{ type: 'text', text: toolErrorText(e) }], isError: true }
        }
      },
    )
  }

  if (ok('create_jira_issue_for_task')) {
    server.registerTool(
      'create_jira_issue_for_task',
      {
        description:
          'Prepare creating a Jira issue and linking it to a Raavi task (jira.task.issue.create). Jira is mutated only after approval at commit.',
        inputSchema: {
          taskId: z.string().uuid(),
          connectorId: z.string().uuid(),
          projectKey: z.string().min(1).max(64),
          issueTypeId: z.string().min(1).max(64),
          summary: z.string().max(255).optional(),
          description: z.string().max(32000).optional(),
          appendSourceTemplate: z.boolean().optional(),
          quote: quoteSchema,
        },
      },
      async (args) => {
        try {
          const data = await prepare(client, config, 'jira.task.issue.create', args)
          return { content: [{ type: 'text', text: JSON.stringify({ success: true, data }, null, 2) }] }
        } catch (e) {
          return { content: [{ type: 'text', text: toolErrorText(e) }], isError: true }
        }
      },
    )
  }
}
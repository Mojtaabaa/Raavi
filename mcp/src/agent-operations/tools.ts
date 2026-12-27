import { z } from 'zod'
import type { McpServer } from '@modelcontextprotocol/sdk/server/mcp.js'
import type { McpConfig } from '../config.js'
import { toolErrorText } from '../errors.js'
import { RaaviClient } from '../raavi-client.js'

const CHANNEL = 'mcp'

export function registerAgentOperationTools(server: McpServer, client: RaaviClient, config: McpConfig, enabled: Set<string>): void {
  const ok = (name: string) => enabled.has(name)

  if (ok('prepare_agent_operation')) {
    server.registerTool(
      'prepare_agent_operation',
      {
        description:
          'Prepare a server-side agent operation (no mutation). Use the Raavi Approval Center or SPA to approve, then commit_agent_operation.',
        inputSchema: {
          operationType: z.string().min(1).max(64),
          arguments: z.record(z.unknown()).describe('Operation-specific JSON arguments'),
          clientId: z.string().max(128).optional(),
        },
      },
      async ({ operationType, arguments: args, clientId }) => {
        try {
          const data = await client.request<unknown>('POST', '/api/v1/agent-operations/prepare', {
            operationType,
            channel: CHANNEL,
            clientId: clientId ?? config.clientId,
            arguments: args,
          })
          return { content: [{ type: 'text', text: JSON.stringify({ success: true, data }, null, 2) }] }
        } catch (e) {
          return { content: [{ type: 'text', text: toolErrorText(e) }], isError: true }
        }
      },
    )
  }

  if (ok('get_agent_operation')) {
    server.registerTool(
      'get_agent_operation',
      {
        description: 'Get one pending/agent operation you requested.',
        inputSchema: { operationId: z.string().uuid() },
      },
      async ({ operationId }) => {
        try {
          const data = await client.request<unknown>('GET', `/api/v1/agent-operations/${operationId}`)
          return { content: [{ type: 'text', text: JSON.stringify({ success: true, data }, null, 2) }] }
        } catch (e) {
          return { content: [{ type: 'text', text: toolErrorText(e) }], isError: true }
        }
      },
    )
  }

  if (ok('commit_agent_operation')) {
    server.registerTool(
      'commit_agent_operation',
      {
        description: 'Commit an approved agent operation. Requires prior human approval in Raavi UI.',
        inputSchema: { operationId: z.string().uuid() },
      },
      async ({ operationId }) => {
        try {
          const data = await client.request<unknown>('POST', `/api/v1/agent-operations/${operationId}/commit`, {})
          return { content: [{ type: 'text', text: JSON.stringify({ success: true, data }, null, 2) }] }
        } catch (e) {
          return { content: [{ type: 'text', text: toolErrorText(e) }], isError: true }
        }
      },
    )
  }

  if (ok('cancel_agent_operation')) {
    server.registerTool(
      'cancel_agent_operation',
      {
        description: 'Cancel a pending or approved agent operation before commit.',
        inputSchema: { operationId: z.string().uuid() },
      },
      async ({ operationId }) => {
        try {
          const data = await client.request<unknown>('POST', `/api/v1/agent-operations/${operationId}/cancel`, {})
          return { content: [{ type: 'text', text: JSON.stringify({ success: true, data }, null, 2) }] }
        } catch (e) {
          return { content: [{ type: 'text', text: toolErrorText(e) }], isError: true }
        }
      },
    )
  }

  if (ok('update_page')) {
    server.registerTool(
      'update_page',
      {
        description:
          'Prepare updating a wiki page (wiki.page.update). Approve in Raavi, then commit_agent_operation. Page revision is bound at prepare time.',
        inputSchema: {
          pageId: z.string().uuid(),
          title: z.string().min(1).max(500),
          body: z.record(z.unknown()).describe('Raavi document JSON (raavi.doc schema)'),
          changeSummary: z.string().max(500).optional(),
        },
      },
      async ({ pageId, title, body, changeSummary }) => {
        try {
          const data = await client.request<unknown>('POST', '/api/v1/agent-operations/prepare', {
            operationType: 'wiki.page.update',
            channel: CHANNEL,
            clientId: config.clientId,
            arguments: { pageId, title, body, changeSummary: changeSummary ?? null },
          })
          return { content: [{ type: 'text', text: JSON.stringify({ success: true, data }, null, 2) }] }
        } catch (e) {
          return { content: [{ type: 'text', text: toolErrorText(e) }], isError: true }
        }
      },
    )
  }

  if (ok('move_page')) {
    server.registerTool(
      'move_page',
      {
        description: 'Prepare moving a wiki page (wiki.page.move). Revision is bound at prepare.',
        inputSchema: {
          pageId: z.string().uuid(),
          spaceKey: z.string().min(1).max(32).optional(),
          parentId: z.string().uuid().nullable().optional(),
          position: z.number().int().min(0).optional(),
        },
      },
      async ({ pageId, spaceKey, parentId, position }) => {
        try {
          const data = await client.request<unknown>('POST', '/api/v1/agent-operations/prepare', {
            operationType: 'wiki.page.move',
            channel: CHANNEL,
            clientId: config.clientId,
            arguments: { pageId, spaceKey: spaceKey ?? null, parentId: parentId ?? null, position: position ?? null },
          })
          return { content: [{ type: 'text', text: JSON.stringify({ success: true, data }, null, 2) }] }
        } catch (e) {
          return { content: [{ type: 'text', text: toolErrorText(e) }], isError: true }
        }
      },
    )
  }

  if (ok('add_page_label')) {
    server.registerTool(
      'add_page_label',
      {
        description: 'Prepare adding a label to a wiki page (wiki.page.label.add).',
        inputSchema: {
          pageId: z.string().uuid(),
          label: z.string().min(1).max(100),
        },
      },
      async ({ pageId, label }) => {
        try {
          const data = await client.request<unknown>('POST', '/api/v1/agent-operations/prepare', {
            operationType: 'wiki.page.label.add',
            channel: CHANNEL,
            clientId: config.clientId,
            arguments: { pageId, label },
          })
          return { content: [{ type: 'text', text: JSON.stringify({ success: true, data }, null, 2) }] }
        } catch (e) {
          return { content: [{ type: 'text', text: toolErrorText(e) }], isError: true }
        }
      },
    )
  }

  if (ok('set_page_custom_fields')) {
    server.registerTool(
      'set_page_custom_fields',
      {
        description: 'Prepare updating custom page field values (wiki.page.custom_fields.set).',
        inputSchema: {
          pageId: z.string().uuid(),
          values: z.record(z.unknown()).describe('Field key → JSON value'),
        },
      },
      async ({ pageId, values }) => {
        try {
          const data = await client.request<unknown>('POST', '/api/v1/agent-operations/prepare', {
            operationType: 'wiki.page.custom_fields.set',
            channel: CHANNEL,
            clientId: config.clientId,
            arguments: { pageId, values },
          })
          return { content: [{ type: 'text', text: JSON.stringify({ success: true, data }, null, 2) }] }
        } catch (e) {
          return { content: [{ type: 'text', text: toolErrorText(e) }], isError: true }
        }
      },
    )
  }

  if (ok('add_page_comment')) {
    server.registerTool(
      'add_page_comment',
      {
        description: 'Prepare adding a plain-text comment on a wiki page (wiki.page.comment.add).',
        inputSchema: {
          pageId: z.string().uuid(),
          text: z.string().min(1).max(8000),
        },
      },
      async ({ pageId, text }) => {
        try {
          const data = await client.request<unknown>('POST', '/api/v1/agent-operations/prepare', {
            operationType: 'wiki.page.comment.add',
            channel: CHANNEL,
            clientId: config.clientId,
            arguments: { pageId, text },
          })
          return { content: [{ type: 'text', text: JSON.stringify({ success: true, data }, null, 2) }] }
        } catch (e) {
          return { content: [{ type: 'text', text: toolErrorText(e) }], isError: true }
        }
      },
    )
  }

  if (ok('append_to_page')) {
    server.registerTool(
      'append_to_page',
      {
        description:
          'Prepare appending plain text to the end of a wiki page body (wiki.page.append). Title unchanged; approve then commit.',
        inputSchema: {
          pageId: z.string().uuid(),
          text: z.string().min(1).max(8000),
          changeSummary: z.string().max(500).optional(),
        },
      },
      async ({ pageId, text, changeSummary }) => {
        try {
          const data = await client.request<unknown>('POST', '/api/v1/agent-operations/prepare', {
            operationType: 'wiki.page.append',
            channel: CHANNEL,
            clientId: config.clientId,
            arguments: { pageId, text, changeSummary: changeSummary ?? null },
          })
          return { content: [{ type: 'text', text: JSON.stringify({ success: true, data }, null, 2) }] }
        } catch (e) {
          return { content: [{ type: 'text', text: toolErrorText(e) }], isError: true }
        }
      },
    )
  }

  if (ok('publish_page')) {
    server.registerTool(
      'publish_page',
      {
        description: 'Prepare publishing the current draft of a wiki page (wiki.page.publish). Requires CanPublish.',
        inputSchema: {
          pageId: z.string().uuid(),
          changeSummary: z.string().max(500).optional(),
        },
      },
      async ({ pageId, changeSummary }) => {
        try {
          const data = await client.request<unknown>('POST', '/api/v1/agent-operations/prepare', {
            operationType: 'wiki.page.publish',
            channel: CHANNEL,
            clientId: config.clientId,
            arguments: { pageId, changeSummary: changeSummary ?? null },
          })
          return { content: [{ type: 'text', text: JSON.stringify({ success: true, data }, null, 2) }] }
        } catch (e) {
          return { content: [{ type: 'text', text: toolErrorText(e) }], isError: true }
        }
      },
    )
  }

  if (ok('set_page_restrictions')) {
    const subject = z.object({
      subjectType: z.enum(['User', 'Group']),
      subjectId: z.string().uuid(),
    })
    server.registerTool(
      'set_page_restrictions',
      {
        description:
          'Prepare replacing page-level view/edit restrictions (wiki.page.restrictions.set). Requires CanRestrict on the page.',
        inputSchema: {
          pageId: z.string().uuid(),
          view: z.array(subject).max(50),
          edit: z.array(subject).max(50),
        },
      },
      async ({ pageId, view, edit }) => {
        try {
          const data = await client.request<unknown>('POST', '/api/v1/agent-operations/prepare', {
            operationType: 'wiki.page.restrictions.set',
            channel: CHANNEL,
            clientId: config.clientId,
            arguments: { pageId, view, edit },
          })
          return { content: [{ type: 'text', text: JSON.stringify({ success: true, data }, null, 2) }] }
        } catch (e) {
          return { content: [{ type: 'text', text: toolErrorText(e) }], isError: true }
        }
      },
    )
  }

  if (ok('create_page')) {
    server.registerTool(
      'create_page',
      {
        description: 'Prepare creating a wiki page (wiki.page.create). Approve in Raavi, then commit_agent_operation.',
        inputSchema: {
          spaceKey: z.string().min(1).max(32),
          title: z.string().min(1).max(500),
          parentId: z.string().uuid().optional(),
          publish: z.boolean().optional(),
        },
      },
      async ({ spaceKey, title, parentId, publish }) => {
        try {
          const data = await client.request<unknown>('POST', '/api/v1/agent-operations/prepare', {
            operationType: 'wiki.page.create',
            channel: CHANNEL,
            clientId: config.clientId,
            arguments: { spaceKey, title, parentId: parentId ?? null, publish: publish ?? false },
          })
          return { content: [{ type: 'text', text: JSON.stringify({ success: true, data }, null, 2) }] }
        } catch (e) {
          return { content: [{ type: 'text', text: toolErrorText(e) }], isError: true }
        }
      },
    )
  }
}
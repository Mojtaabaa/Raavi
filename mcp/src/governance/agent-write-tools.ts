import { z } from 'zod'
import type { McpServer } from '@modelcontextprotocol/sdk/server/mcp.js'
import type { McpConfig } from '../config.js'
import { toolErrorText } from '../errors.js'
import { RaaviClient } from '../raavi-client.js'

const CHANNEL = 'mcp'

const relationshipTypes = z.enum([
  'RelatedTo',
  'References',
  'DependsOn',
  'Documents',
  'Implements',
  'Supersedes',
])

async function prepare(client: RaaviClient, config: McpConfig, operationType: string, args: Record<string, unknown>) {
  return client.request<unknown>('POST', '/api/v1/agent-operations/prepare', {
    operationType,
    channel: CHANNEL,
    clientId: config.clientId,
    arguments: args,
  })
}

export function registerGovernanceAgentWriteTools(
  server: McpServer,
  client: RaaviClient,
  config: McpConfig,
  enabled: Set<string>,
): void {
  const ok = (name: string) => enabled.has(name)

  if (ok('create_knowledge_relation')) {
    server.registerTool(
      'create_knowledge_relation',
      {
        description:
          'Prepare a manual knowledge link between two pages (content.relationship.create). Requires edit on source and view on target.',
        inputSchema: {
          sourceContentId: z.string().uuid(),
          targetContentId: z.string().uuid(),
          relationshipType: relationshipTypes,
        },
      },
      async (args) => {
        try {
          const data = await prepare(client, config, 'content.relationship.create', args)
          return { content: [{ type: 'text', text: JSON.stringify({ success: true, data }, null, 2) }] }
        } catch (e) {
          return { content: [{ type: 'text', text: toolErrorText(e) }], isError: true }
        }
      },
    )
  }

  if (ok('remove_knowledge_relation')) {
    server.registerTool(
      'remove_knowledge_relation',
      {
        description: 'Prepare removing a manual outgoing knowledge relationship (content.relationship.remove).',
        inputSchema: {
          sourceContentId: z.string().uuid(),
          relationshipId: z.string().uuid(),
        },
      },
      async (args) => {
        try {
          const data = await prepare(client, config, 'content.relationship.remove', args)
          return { content: [{ type: 'text', text: JSON.stringify({ success: true, data }, null, 2) }] }
        } catch (e) {
          return { content: [{ type: 'text', text: toolErrorText(e) }], isError: true }
        }
      },
    )
  }

  if (ok('update_page_governance')) {
    server.registerTool(
      'update_page_governance',
      {
        description:
          'Prepare updating page governance metadata (content.governance.update). At least one field required. Requires page edit.',
        inputSchema: {
          pageId: z.string().uuid(),
          ownerUserId: z.string().uuid().optional(),
          reviewOwnerUserId: z.string().uuid().optional(),
          clearReviewOwner: z.boolean().optional(),
          reviewAt: z.string().datetime().optional(),
          clearReviewAt: z.boolean().optional(),
          classification: z.string().max(32).optional(),
          lifecycleStatus: z.string().max(32).optional(),
          markReviewed: z.boolean().optional(),
        },
      },
      async (args) => {
        try {
          const data = await prepare(client, config, 'content.governance.update', args)
          return { content: [{ type: 'text', text: JSON.stringify({ success: true, data }, null, 2) }] }
        } catch (e) {
          return { content: [{ type: 'text', text: toolErrorText(e) }], isError: true }
        }
      },
    )
  }
}
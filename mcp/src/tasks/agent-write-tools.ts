import { z } from 'zod'
import type { McpServer } from '@modelcontextprotocol/sdk/server/mcp.js'
import type { McpConfig } from '../config.js'
import { toolErrorText } from '../errors.js'
import { RaaviClient } from '../raavi-client.js'

const CHANNEL = 'mcp'

const isoDate = z.string().regex(/^\d{4}-\d{2}-\d{2}$/).optional()

const assigneeWrite = z.object({
  userId: z.string().uuid(),
  role: z.string().max(32).optional(),
  isPrimary: z.boolean().optional(),
})

async function prepare(
  client: RaaviClient,
  config: McpConfig,
  operationType: string,
  args: Record<string, unknown>,
) {
  return client.request<unknown>('POST', '/api/v1/agent-operations/prepare', {
    operationType,
    channel: CHANNEL,
    clientId: config.clientId,
    arguments: args,
  })
}

export function registerTaskAgentWriteTools(
  server: McpServer,
  client: RaaviClient,
  config: McpConfig,
  enabled: Set<string>,
): void {
  const ok = (name: string) => enabled.has(name)

  if (ok('create_task')) {
    server.registerTool(
      'create_task',
      {
        description: 'Prepare creating a task (task.create). Approve in Raavi, then commit_agent_operation.',
        inputSchema: {
          spaceKey: z.string().min(1).max(64),
          title: z.string().min(1).max(500),
          notes: z.string().max(8000).optional(),
          assigneeId: z.string().uuid().optional(),
          assignees: z.array(assigneeWrite).max(50).optional(),
          dueDate: isoDate,
          startDate: isoDate,
          parentTaskId: z.string().uuid().optional(),
          contentId: z.string().uuid().optional(),
          priority: z.string().max(32).optional(),
          originalEstimateMinutes: z.number().int().min(0).optional(),
          remainingEstimateMinutes: z.number().int().min(0).optional(),
          progressPercent: z.number().int().min(0).max(100).optional(),
        },
      },
      async (args) => {
        try {
          const data = await prepare(client, config, 'task.create', args)
          return { content: [{ type: 'text', text: JSON.stringify({ success: true, data }, null, 2) }] }
        } catch (e) {
          return { content: [{ type: 'text', text: toolErrorText(e) }], isError: true }
        }
      },
    )
  }

  if (ok('update_task')) {
    server.registerTool(
      'update_task',
      {
        description: 'Prepare updating task fields (task.update). Revision bound at prepare.',
        inputSchema: {
          taskId: z.string().uuid(),
          title: z.string().min(1).max(500).optional(),
          notes: z.string().max(8000).optional(),
          assigneeId: z.string().uuid().nullable().optional(),
          dueDate: isoDate,
          startDate: isoDate,
          parentTaskId: z.string().uuid().nullable().optional(),
          contentId: z.string().uuid().nullable().optional(),
          priority: z.string().max(32).optional(),
          originalEstimateMinutes: z.number().int().min(0).optional(),
          remainingEstimateMinutes: z.number().int().min(0).optional(),
          progressPercent: z.number().int().min(0).max(100).optional(),
        },
      },
      async (args) => {
        try {
          const data = await prepare(client, config, 'task.update', args)
          return { content: [{ type: 'text', text: JSON.stringify({ success: true, data }, null, 2) }] }
        } catch (e) {
          return { content: [{ type: 'text', text: toolErrorText(e) }], isError: true }
        }
      },
    )
  }

  if (ok('assign_task')) {
    server.registerTool(
      'assign_task',
      {
        description: 'Prepare assignment changes (task.assign).',
        inputSchema: {
          taskId: z.string().uuid(),
          assigneeId: z.string().uuid().nullable().optional(),
          assignees: z.array(assigneeWrite).max(50).optional(),
        },
      },
      async ({ taskId, assigneeId, assignees }) => {
        try {
          const data = await prepare(client, config, 'task.assign', { taskId, assigneeId: assigneeId ?? null, assignees })
          return { content: [{ type: 'text', text: JSON.stringify({ success: true, data }, null, 2) }] }
        } catch (e) {
          return { content: [{ type: 'text', text: toolErrorText(e) }], isError: true }
        }
      },
    )
  }

  if (ok('change_task_status')) {
    server.registerTool(
      'change_task_status',
      {
        description: 'Prepare a workflow status transition (task.transition).',
        inputSchema: {
          taskId: z.string().uuid(),
          transitionKey: z.string().max(64).optional(),
          toStatusId: z.string().uuid().optional(),
        },
      },
      async (args) => {
        try {
          const data = await prepare(client, config, 'task.transition', args)
          return { content: [{ type: 'text', text: JSON.stringify({ success: true, data }, null, 2) }] }
        } catch (e) {
          return { content: [{ type: 'text', text: toolErrorText(e) }], isError: true }
        }
      },
    )
  }

  if (ok('add_task_comment')) {
    server.registerTool(
      'add_task_comment',
      {
        description: 'Prepare adding a task comment (task.comment.add).',
        inputSchema: {
          taskId: z.string().uuid(),
          text: z.string().min(1).max(8000).optional(),
          body: z.record(z.unknown()).optional(),
        },
      },
      async (args) => {
        try {
          const data = await prepare(client, config, 'task.comment.add', args)
          return { content: [{ type: 'text', text: JSON.stringify({ success: true, data }, null, 2) }] }
        } catch (e) {
          return { content: [{ type: 'text', text: toolErrorText(e) }], isError: true }
        }
      },
    )
  }

  if (ok('log_task_time')) {
    server.registerTool(
      'log_task_time',
      {
        description: 'Prepare logging task time (task.time.log).',
        inputSchema: {
          taskId: z.string().uuid(),
          durationMinutes: z.number().int().min(1).max(24 * 60),
          workDate: isoDate,
          description: z.string().max(500).optional(),
          userId: z.string().uuid().optional(),
        },
      },
      async (args) => {
        try {
          const data = await prepare(client, config, 'task.time.log', args)
          return { content: [{ type: 'text', text: JSON.stringify({ success: true, data }, null, 2) }] }
        } catch (e) {
          return { content: [{ type: 'text', text: toolErrorText(e) }], isError: true }
        }
      },
    )
  }
}
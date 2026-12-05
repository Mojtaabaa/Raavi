import { z } from 'zod'
import type { McpServer } from '@modelcontextprotocol/sdk/server/mcp.js'
import type { McpConfig } from '../config.js'
import { toolErrorText } from '../errors.js'
import type { RaaviClient } from '../raavi-client.js'

const isoDate = z.string().regex(/^\d{4}-\d{2}-\d{2}$/, 'ISO date YYYY-MM-DD')

function setOpt(params: URLSearchParams, key: string, value: string | undefined | null): void {
  if (value != null && value !== '') params.set(key, value)
}

export function registerTaskTools(
  server: McpServer,
  client: RaaviClient,
  _config: McpConfig,
  enabled: Set<string>,
): void {
  const ok = (name: string) => enabled.has(name)

  if (ok('search_tasks')) {
    server.registerTool(
      'search_tasks',
      {
        description:
          'Search and filter tasks on a space task board (permissions + Tasks feature required).',
        inputSchema: {
          spaceKey: z.string().min(1).max(64),
          q: z.string().max(500).optional(),
          status: z.string().max(64).optional(),
          assignee: z.string().uuid().optional(),
          priority: z.string().max(32).optional(),
          dueBefore: isoDate.optional(),
          dueAfter: isoDate.optional(),
          includeArchived: z.boolean().optional(),
        },
      },
      async ({ spaceKey, q, status, assignee, priority, dueBefore, dueAfter, includeArchived }) => {
        try {
          const params = new URLSearchParams()
          setOpt(params, 'q', q)
          setOpt(params, 'status', status)
          setOpt(params, 'assignee', assignee)
          setOpt(params, 'priority', priority)
          setOpt(params, 'dueBefore', dueBefore)
          setOpt(params, 'dueAfter', dueAfter)
          if (includeArchived === true) params.set('archived', 'true')
          const qs = params.toString()
          const path = `/api/v1/spaces/${encodeURIComponent(spaceKey)}/tasks/board${qs ? `?${qs}` : ''}`
          const data = await client.request<unknown>('GET', path)
          return { content: [{ type: 'text', text: JSON.stringify({ success: true, data }, null, 2) }] }
        } catch (e) {
          return { content: [{ type: 'text', text: toolErrorText(e) }], isError: true }
        }
      },
    )
  }

  if (ok('get_task')) {
    server.registerTool(
      'get_task',
      {
        description: 'Get a single task by id (404 if you lack access).',
        inputSchema: { taskId: z.string().uuid() },
      },
      async ({ taskId }) => {
        try {
          const data = await client.request<unknown>('GET', `/api/v1/tasks/${taskId}`)
          return { content: [{ type: 'text', text: JSON.stringify({ success: true, data }, null, 2) }] }
        } catch (e) {
          return { content: [{ type: 'text', text: toolErrorText(e) }], isError: true }
        }
      },
    )
  }

  if (ok('get_my_tasks')) {
    server.registerTool(
      'get_my_tasks',
      {
        description: 'List tasks assigned to you (optional inbox feed).',
        inputSchema: {
          status: z.string().max(64).optional(),
          inbox: z.boolean().optional().default(false),
          sourceKind: z.string().max(64).optional(),
        },
      },
      async ({ status, inbox, sourceKind }) => {
        try {
          const params = new URLSearchParams()
          setOpt(params, 'status', status)
          setOpt(params, 'sourceKind', sourceKind)
          const qs = params.toString()
          const base = inbox ? '/api/v1/tasks/mine/inbox' : '/api/v1/tasks/mine'
          const data = await client.request<unknown>('GET', `${base}${qs ? `?${qs}` : ''}`)
          return { content: [{ type: 'text', text: JSON.stringify({ success: true, data }, null, 2) }] }
        } catch (e) {
          return { content: [{ type: 'text', text: toolErrorText(e) }], isError: true }
        }
      },
    )
  }

  if (ok('get_task_subtasks')) {
    server.registerTool(
      'get_task_subtasks',
      {
        description: 'List direct child tasks under a parent task.',
        inputSchema: { taskId: z.string().uuid() },
      },
      async ({ taskId }) => {
        try {
          const data = await client.request<unknown>('GET', `/api/v1/tasks/${taskId}/children`)
          return { content: [{ type: 'text', text: JSON.stringify({ success: true, data }, null, 2) }] }
        } catch (e) {
          return { content: [{ type: 'text', text: toolErrorText(e) }], isError: true }
        }
      },
    )
  }

  if (ok('get_task_dependencies')) {
    server.registerTool(
      'get_task_dependencies',
      {
        description: 'List task dependency links for a task.',
        inputSchema: { taskId: z.string().uuid() },
      },
      async ({ taskId }) => {
        try {
          const data = await client.request<unknown>('GET', `/api/v1/tasks/${taskId}/dependencies`)
          return { content: [{ type: 'text', text: JSON.stringify({ success: true, data }, null, 2) }] }
        } catch (e) {
          return { content: [{ type: 'text', text: toolErrorText(e) }], isError: true }
        }
      },
    )
  }

  if (ok('get_task_time_entries')) {
    server.registerTool(
      'get_task_time_entries',
      {
        description: 'List time entries logged on a task.',
        inputSchema: {
          taskId: z.string().uuid(),
          userId: z.string().uuid().optional(),
          from: isoDate.optional(),
          to: isoDate.optional(),
        },
      },
      async ({ taskId, userId, from, to }) => {
        try {
          const params = new URLSearchParams()
          setOpt(params, 'userId', userId)
          setOpt(params, 'from', from)
          setOpt(params, 'to', to)
          const qs = params.toString()
          const data = await client.request<unknown>(
            'GET',
            `/api/v1/tasks/${taskId}/time${qs ? `?${qs}` : ''}`,
          )
          return { content: [{ type: 'text', text: JSON.stringify({ success: true, data }, null, 2) }] }
        } catch (e) {
          return { content: [{ type: 'text', text: toolErrorText(e) }], isError: true }
        }
      },
    )
  }

  if (ok('get_task_workload')) {
    server.registerTool(
      'get_task_workload',
      {
        description: 'Space workload summary for a date range (default bucket week).',
        inputSchema: {
          spaceKey: z.string().min(1).max(64),
          from: isoDate,
          to: isoDate,
          bucket: z.enum(['day', 'week']).optional(),
          userIds: z.array(z.string().uuid()).max(50).optional(),
          includeArchived: z.boolean().optional(),
        },
      },
      async ({ spaceKey, from, to, bucket, userIds, includeArchived }) => {
        try {
          const params = new URLSearchParams({ from, to })
          if (bucket) params.set('bucket', bucket)
          if (userIds?.length) for (const id of userIds) params.append('userIds', id)
          if (includeArchived === true) params.set('archived', 'true')
          const data = await client.request<unknown>(
            'GET',
            `/api/v1/spaces/${encodeURIComponent(spaceKey)}/workload?${params}`,
          )
          return { content: [{ type: 'text', text: JSON.stringify({ success: true, data }, null, 2) }] }
        } catch (e) {
          return { content: [{ type: 'text', text: toolErrorText(e) }], isError: true }
        }
      },
    )
  }
}
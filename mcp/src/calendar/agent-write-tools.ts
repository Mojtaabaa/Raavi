import { z } from 'zod'
import type { McpServer } from '@modelcontextprotocol/sdk/server/mcp.js'
import type { McpConfig } from '../config.js'
import { toolErrorText } from '../errors.js'
import { RaaviClient } from '../raavi-client.js'

const CHANNEL = 'mcp'

const isoDate = z.string().regex(/^\d{4}-\d{2}-\d{2}$/)

const recurrenceSchema = z
  .object({
    frequency: z.enum(['None', 'Daily', 'Weekly', 'Monthly', 'Yearly']),
    interval: z.number().int().min(1).max(99).optional(),
    weekDays: z.array(z.number().int().min(0).max(6)).max(7).optional(),
    calendar: z.enum(['Gregorian', 'Persian']).optional(),
    until: isoDate.optional(),
    count: z.number().int().min(1).max(1000).optional(),
    monthWeek: z.number().int().optional(),
  })
  .optional()

const attendeeSchema = z.object({
  userId: z.string().uuid(),
  optional: z.boolean().optional(),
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

export function registerCalendarAgentWriteTools(
  server: McpServer,
  client: RaaviClient,
  config: McpConfig,
  enabled: Set<string>,
): void {
  const ok = (name: string) => enabled.has(name)

  if (ok('create_calendar_event')) {
    server.registerTool(
      'create_calendar_event',
      {
        description: 'Prepare creating a calendar event (calendar.event.create). Approve in Raavi, then commit_agent_operation.',
        inputSchema: {
          spaceKey: z.string().min(1).max(64).optional(),
          calendarId: z.string().uuid().optional(),
          title: z.string().min(1).max(200),
          description: z.string().max(4000).optional(),
          location: z.string().max(200).optional(),
          allDay: z.boolean().optional(),
          startDate: isoDate,
          startTime: z.string().max(16).optional(),
          endDate: isoDate.optional(),
          endTime: z.string().max(16).optional(),
          timeZone: z.string().max(64).optional(),
          type: z.string().max(64).optional(),
          recurrence: recurrenceSchema,
          attendees: z.array(attendeeSchema).max(100).optional(),
          linkedPageId: z.string().uuid().optional(),
          linkedWhiteboardId: z.string().uuid().optional(),
          isPrivate: z.boolean().optional(),
          onlineUrl: z.string().max(500).optional(),
        },
      },
      async (args) => {
        try {
          const data = await prepare(client, config, 'calendar.event.create', args)
          return { content: [{ type: 'text', text: JSON.stringify({ success: true, data }, null, 2) }] }
        } catch (e) {
          return { content: [{ type: 'text', text: toolErrorText(e) }], isError: true }
        }
      },
    )
  }

  if (ok('update_calendar_event')) {
    server.registerTool(
      'update_calendar_event',
      {
        description: 'Prepare updating a calendar event (calendar.event.update). Revision bound at prepare.',
        inputSchema: {
          eventId: z.string().uuid(),
          title: z.string().min(1).max(200).optional(),
          description: z.string().max(4000).nullable().optional(),
          location: z.string().max(200).nullable().optional(),
          allDay: z.boolean().optional(),
          startDate: isoDate.optional(),
          startTime: z.string().max(16).nullable().optional(),
          endDate: isoDate.optional(),
          endTime: z.string().max(16).nullable().optional(),
          timeZone: z.string().max(64).optional(),
          type: z.string().max(64).optional(),
          editScope: z.enum(['EntireSeries', 'ThisOccurrence', 'ThisAndFollowing']).optional(),
          occurrenceDate: isoDate.optional(),
          recurrence: recurrenceSchema,
          attendees: z.array(attendeeSchema).max(100).optional(),
        },
      },
      async (args) => {
        try {
          const data = await prepare(client, config, 'calendar.event.update', args)
          return { content: [{ type: 'text', text: JSON.stringify({ success: true, data }, null, 2) }] }
        } catch (e) {
          return { content: [{ type: 'text', text: toolErrorText(e) }], isError: true }
        }
      },
    )
  }

  if (ok('cancel_calendar_event')) {
    server.registerTool(
      'cancel_calendar_event',
      {
        description:
          'Prepare cancelling or deleting a calendar event (calendar.event.cancel). Pass occurrenceDate to cancel one recurrence instance; omit to delete the series/event.',
        inputSchema: {
          eventId: z.string().uuid(),
          occurrenceDate: isoDate.optional(),
        },
      },
      async (args) => {
        try {
          const data = await prepare(client, config, 'calendar.event.cancel', args)
          return { content: [{ type: 'text', text: JSON.stringify({ success: true, data }, null, 2) }] }
        } catch (e) {
          return { content: [{ type: 'text', text: toolErrorText(e) }], isError: true }
        }
      },
    )
  }
}
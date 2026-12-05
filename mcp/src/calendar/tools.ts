import { z } from 'zod'
import type { McpServer } from '@modelcontextprotocol/sdk/server/mcp.js'
import type { McpConfig } from '../config.js'
import { toolErrorText } from '../errors.js'
import type { RaaviClient } from '../raavi-client.js'

const isoDate = z.string().regex(/^\d{4}-\d{2}-\d{2}$/, 'ISO date YYYY-MM-DD')

function setOpt(params: URLSearchParams, key: string, value: string | undefined | null): void {
  if (value != null && value !== '') params.set(key, value)
}

function defaultScheduleWindow(): { from: string; to: string } {
  const start = new Date()
  const end = new Date(start)
  end.setUTCDate(end.getUTCDate() + 14)
  const fmt = (d: Date) => d.toISOString().slice(0, 10)
  return { from: fmt(start), to: fmt(end) }
}

export function registerCalendarTools(
  server: McpServer,
  client: RaaviClient,
  _config: McpConfig,
  enabled: Set<string>,
): void {
  const ok = (name: string) => enabled.has(name)

  if (ok('get_calendar_events')) {
    server.registerTool(
      'get_calendar_events',
      {
        description:
          'List calendar occurrences in a date window (tenant-wide or one space). Requires Calendar feature.',
        inputSchema: {
          from: isoDate,
          to: isoDate,
          spaceKey: z.string().min(1).max(64).optional(),
          calendarIds: z.array(z.string().uuid()).max(50).optional(),
          q: z.string().max(500).optional(),
          type: z.string().max(64).optional(),
          sourceKind: z.string().max(64).optional(),
        },
      },
      async ({ from, to, spaceKey, calendarIds, q, type, sourceKind }) => {
        try {
          const params = new URLSearchParams({ from, to })
          if (calendarIds?.length) params.set('calendarIds', calendarIds.join(','))
          setOpt(params, 'q', q)
          setOpt(params, 'type', type)
          setOpt(params, 'sourceKind', sourceKind)
          const qs = params.toString()
          const path = spaceKey
            ? `/api/v1/spaces/${encodeURIComponent(spaceKey)}/calendar/occurrences?${qs}`
            : `/api/v1/calendar/occurrences?${qs}`
          const data = await client.request<unknown>('GET', path)
          return { content: [{ type: 'text', text: JSON.stringify({ success: true, data }, null, 2) }] }
        } catch (e) {
          return { content: [{ type: 'text', text: toolErrorText(e) }], isError: true }
        }
      },
    )
  }

  if (ok('get_my_schedule')) {
    server.registerTool(
      'get_my_schedule',
      {
        description:
          'Your calendar preferences plus occurrence list (default window: today through 14 days ahead).',
        inputSchema: {
          from: isoDate.optional(),
          to: isoDate.optional(),
          calendarIds: z.array(z.string().uuid()).max(50).optional(),
          q: z.string().max(500).optional(),
        },
      },
      async ({ from, to, calendarIds, q }) => {
        try {
          const win = defaultScheduleWindow()
          const fromDate = from ?? win.from
          const toDate = to ?? win.to
          const prefs = await client.request<unknown>('GET', '/api/v1/calendar/preferences')
          const params = new URLSearchParams({ from: fromDate, to: toDate })
          if (calendarIds?.length) params.set('calendarIds', calendarIds.join(','))
          setOpt(params, 'q', q)
          const occurrences = await client.request<unknown>('GET', `/api/v1/calendar/occurrences?${params}`)
          return {
            content: [
              {
                type: 'text',
                text: JSON.stringify({ success: true, data: { preferences: prefs, occurrences } }, null, 2),
              },
            ],
          }
        } catch (e) {
          return { content: [{ type: 'text', text: toolErrorText(e) }], isError: true }
        }
      },
    )
  }

  if (ok('get_meeting_details')) {
    server.registerTool(
      'get_meeting_details',
      {
        description: 'Get a calendar event / meeting by id.',
        inputSchema: { eventId: z.string().uuid() },
      },
      async ({ eventId }) => {
        try {
          const data = await client.request<unknown>('GET', `/api/v1/calendar/events/${eventId}`)
          return { content: [{ type: 'text', text: JSON.stringify({ success: true, data }, null, 2) }] }
        } catch (e) {
          return { content: [{ type: 'text', text: toolErrorText(e) }], isError: true }
        }
      },
    )
  }

  if (ok('check_availability')) {
    server.registerTool(
      'check_availability',
      {
        description:
          'Find meeting slots for attendees via the scheduling assistant (Calendar feature).',
        inputSchema: {
          attendeeIds: z.array(z.string().uuid()).min(1).max(50),
          durationMinutes: z.number().int().min(5).max(24 * 60),
          windowFrom: isoDate,
          windowTo: isoDate,
        },
      },
      async ({ attendeeIds, durationMinutes, windowFrom, windowTo }) => {
        try {
          const data = await client.request<unknown>('POST', '/api/v1/calendar/scheduling-assistant', {
            attendeeIds,
            durationMinutes,
            windowFrom,
            windowTo,
          })
          return { content: [{ type: 'text', text: JSON.stringify({ success: true, data }, null, 2) }] }
        } catch (e) {
          return { content: [{ type: 'text', text: toolErrorText(e) }], isError: true }
        }
      },
    )
  }
}
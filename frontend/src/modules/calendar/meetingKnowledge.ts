import type { RouteLocationRaw } from 'vue-router'
import type { CalendarEvent } from '@/core/api/calendar'

export function meetingMinutesCreateRoute(spaceKey: string, event: CalendarEvent): RouteLocationRaw {
  const date = event.startDate
  const title = event.title.trim()
  const captureTitle = date ? `${title} (${date})` : title
  return {
    name: 'page-create',
    params: { key: spaceKey },
    query: {
      systemTemplate: 'meeting-minutes',
      captureTitle: captureTitle.slice(0, 500),
      calendarEventId: event.id,
    },
  }
}
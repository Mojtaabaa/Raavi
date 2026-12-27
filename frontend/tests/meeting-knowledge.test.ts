import { describe, expect, it } from 'vitest'
import { meetingMinutesCreateRoute } from '@/modules/calendar/meetingKnowledge'
import type { CalendarEvent } from '@/core/api/calendar'

describe('meeting knowledge routes', () => {
  it('opens page create with meeting-minutes template and calendar link', () => {
    const event = {
      id: 'ev-1',
      title: ' Sprint planning ',
      startDate: '2026-09-10',
    } as CalendarEvent
    const route = meetingMinutesCreateRoute('ENG', event)
    expect(route).toEqual({
      name: 'page-create',
      params: { key: 'ENG' },
      query: {
        systemTemplate: 'meeting-minutes',
        captureTitle: 'Sprint planning (2026-09-10)',
        calendarEventId: 'ev-1',
      },
    })
  })
})
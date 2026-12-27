import { describe, expect, it } from 'vitest'
import {
  combineHandoffText,
  docToPlainText,
  docFragmentToPlainText,
  assertHandoffContentLength,
  taskToHandoffText,
  calendarEventToHandoffText,
  calendarOccurrencesToHandoffText,
  blogPostToHandoffText,
  blogPostListToHandoffText,
  searchHitsToHandoffText,
  whiteboardToHandoffText,
  databaseTableToHandoffText,
  slideToHandoffText,
  slidesDeckToHandoffText,
} from '@/modules/handoff/services/contentPrep'
import type { BoardElement } from '@/core/api/whiteboards'
import type { RaaviDoc } from '@/core/api/wiki'

describe('handoff content preparation', () => {
  it('combines instructions and content', () => {
    const out = combineHandoffText('Review risks', 'سلام\nworld', 'Spec')
    expect(out).toContain('Instructions:')
    expect(out).toContain('Review risks')
    expect(out).toContain('Source: Spec')
    expect(out).toContain('سلام')
    expect(out).toContain('world')
  })

  it('extracts plain text from doc json', () => {
    const doc: RaaviDoc = {
      schema: 'raavi.doc',
      schemaVersion: 1,
      doc: {
        type: 'doc',
        content: [
          { type: 'paragraph', content: [{ type: 'text', text: 'Title' }] },
          { type: 'paragraph', content: [{ type: 'text', text: 'Body' }] },
        ],
      },
    }
    expect(docToPlainText(doc)).toContain('Title')
    expect(docToPlainText(doc)).toContain('Body')
  })

  it('enforces max length', () => {
    expect(assertHandoffContentLength('abc', 10).ok).toBe(true)
    const long = assertHandoffContentLength('x'.repeat(11), 10)
    expect(long.ok).toBe(false)
  })

  it('extracts a single block fragment', () => {
    expect(
      docFragmentToPlainText({
        type: 'heading',
        attrs: { level: 2 },
        content: [{ type: 'text', text: 'بخش' }],
      }),
    ).toBe('بخش')
  })

  it('formats blog posts and calendar ranges', () => {
    expect(blogPostToHandoffText({ title: 'Hello', createdByName: 'Ali', bodyText: 'متن' })).toContain('متن')
    expect(blogPostListToHandoffText('News', [{ title: 'A', createdAt: '2026-11-24', featured: true }])).toContain('[featured]')
    const range = calendarOccurrencesToHandoffText('Nov 2026', [
      { startDate: '2026-11-24', startTime: '09:00', title: 'Standup', location: 'Room 1' },
    ])
    expect(range).toContain('Standup')
    expect(range).toContain('Room 1')
  })

  it('formats calendar events', () => {
    const text = calendarEventToHandoffText({
      title: 'Sync',
      description: 'Prep agenda',
      startDate: '2026-11-24',
      startTime: '10:00',
      endDate: '2026-11-24',
      endTime: '11:00',
      location: 'Room A',
      attendees: [{ name: 'Sam', optional: false }],
    })
    expect(text).toContain('Sync')
    expect(text).toContain('Prep agenda')
    expect(text).toContain('Room A')
    expect(text).toContain('Sam')
  })

  it('formats task and search bundles', () => {
    expect(taskToHandoffText({ title: 'Fix API', notes: 'Check auth' })).toContain('Fix API')
    expect(taskToHandoffText({ title: 'Fix API', notes: 'Check auth' })).toContain('Check auth')
    const search = searchHitsToHandoffText('policy', [{ title: 'Rules', spaceKey: 'HR', snippet: 'line one' }])
    expect(search).toContain('Query: policy')
    expect(search).toContain('Rules')
  })

  it('formats whiteboard and database bundles', () => {
    const el: BoardElement = {
      id: '1',
      type: 'Sticky',
      x: 0,
      y: 0,
      w: 1,
      h: 1,
      rotation: 0,
      stroke: '#000',
      fill: '#ff0',
      strokeWidth: 1,
      text: 'ایده',
      fontSize: 14,
      rtl: true,
      points: [],
    }
    expect(whiteboardToHandoffText({ title: 'Plan', elements: [el] })).toContain('ایده')
    const shape: BoardElement = { ...el, id: '2', type: 'Rect', text: '' }
    expect(whiteboardToHandoffText({ title: 'Plan', elements: [shape] })).toContain('[Rect]')
    const table = databaseTableToHandoffText('Ops', [{ id: 'a', name: 'Name', type: 'Text' }], [{ values: { a: 'x' } }], (_, v) => String(v ?? ''))
    expect(table).toContain('Name')
    expect(table).toContain('x')
  })

  it('formats slide decks', () => {
    expect(slideToHandoffText({ title: 'Intro', body: 'Hello', notes: 'speak slow' })).toContain('speak slow')
    expect(slidesDeckToHandoffText('Deck', [{ title: 'A', body: 'b', notes: '' }])).toContain('--- 1 ---')
  })
})
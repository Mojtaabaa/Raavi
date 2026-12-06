import { describe, expect, it } from 'vitest'
import { filterCaptures } from '@/modules/capture/knowledgeQueueFilters'
import type { QuickCapture } from '@/modules/capture/quickCaptureStorage'

const base = (overrides: Partial<QuickCapture> = {}): QuickCapture => ({
  id: '1',
  kind: 'note',
  title: 'Title',
  body: 'Body text',
  createdAt: '2026-01-01T00:00:00Z',
  spaceKey: null,
  ...overrides,
})

describe('filterCaptures', () => {
  const items = [
    base({ id: 'n', kind: 'note', title: 'Meeting notes', body: 'Discuss roadmap' }),
    base({ id: 'w', kind: 'web', title: 'Article', body: 'https://example.com/page' }),
    base({ id: 't', kind: 'task', title: 'Fix bug', body: 'login broken' }),
  ]

  it('returns all when no filters', () => {
    expect(filterCaptures(items, 'all', '').length).toBe(3)
  })

  it('filters by kind', () => {
    expect(filterCaptures(items, 'web', '').map((c) => c.id)).toEqual(['w'])
  })

  it('filters by query across title and body', () => {
    expect(filterCaptures(items, 'all', 'roadmap').map((c) => c.id)).toEqual(['n'])
    expect(filterCaptures(items, 'all', 'example.com').map((c) => c.id)).toEqual(['w'])
  })
})
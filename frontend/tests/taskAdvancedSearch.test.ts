import { describe, expect, it } from 'vitest'
import { matchesTaskAdvanced, parseTaskAdvancedQuery } from '@/modules/tasks/taskAdvancedSearch'
import type { Task } from '@/core/api/tasks'

const base = {
  id: '1',
  attachmentCount: 2,
  isOverdue: true,
  dueDate: '2026-12-20',
  notes: 'x',
  priority: 'High',
  visibility: 'Organizational',
  slaBreachedAt: null,
  openChildCount: 0,
  assignees: [],
  assigneeId: null,
  title: 'Ship',
  displayNumber: 'TASK-1',
} as unknown as Task

describe('taskAdvancedSearch', () => {
  it('parses attachment token', () => {
    expect(parseTaskAdvancedQuery('attachment:yes').hasAttachment).toBe(true)
  })

  it('filters overdue with attachment', () => {
    const q = parseTaskAdvancedQuery('overdue attachment:yes')
    expect(matchesTaskAdvanced(base, q, '2026-12-20')).toBe(true)
    expect(matchesTaskAdvanced({ ...base, attachmentCount: 0 }, q, '2026-12-20')).toBe(false)
  })
})
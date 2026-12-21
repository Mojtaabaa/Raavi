import { describe, expect, it } from 'vitest'
import { computeTaskListMetrics } from '@/modules/tasks/taskListMetrics'
import type { Task } from '@/core/api/tasks'

const base = (over: Partial<Task> = {}): Task => ({
  id: 't1',
  number: 1,
  displayNumber: 'TASK-1',
  visibility: 'Organizational',
  primaryCategoryId: null,
  categoryPath: [],
  spaceKey: 'ENG',
  spaceName: 'Eng',
  contentId: null,
  title: 'T',
  notes: null,
  status: 'Open',
  workflowStatus: null,
  priority: 'Normal',
  assigneeId: null,
  assigneeName: null,
  assignees: [],
  dueDate: null,
  startDate: null,
  parentTaskId: null,
  originalEstimateMinutes: null,
  remainingEstimateMinutes: null,
  actualSpentMinutes: null,
  progressPercent: null,
  blockCompleteWhenOpenChildren: true,
  blockCompleteWhenMandatoryIncomplete: true,
  childCount: 0,
  openChildCount: 0,
  checklistProgressPercent: null,
  attachmentCount: 0,
  isOverdue: false,
  slaResolveBy: null,
  slaBreachedAt: null,
  completedAt: null,
  archivedAt: null,
  createdAt: '2026-01-01',
  createdByName: null,
  revision: 1,
  rights: { canEdit: true, canComplete: true, canReopen: true, canDelete: true },
  ...over,
})

describe('taskListMetrics', () => {
  it('counts attachments and open tasks in one pass', () => {
    const m = computeTaskListMetrics(
      [base({ attachmentCount: 2 }), base({ id: 't2', status: 'Done' }), base({ id: 't3', isOverdue: true })],
      '2026-12-21',
    )
    expect(m.open).toBe(2)
    expect(m.done).toBe(1)
    expect(m.withAttachments).toBe(1)
    expect(m.overdue).toBe(1)
  })
})
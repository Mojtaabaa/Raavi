import type { Task, TaskAssignee, TaskInput } from '@/core/api/tasks'

/** PUT /tasks/{id} body from an existing task row plus optional assignee override. */
export function taskUpdateBody(task: Task, assignees?: TaskAssignee[]): TaskInput {
  const list = assignees ?? task.assignees ?? []
  const primary = list.find((a) => a.role === 'Responsible')
  return {
    title: task.title,
    notes: task.notes,
    assigneeId: primary?.userId ?? null,
    dueDate: task.dueDate,
    startDate: task.startDate,
    contentId: task.contentId,
    priority: task.priority,
    progressPercent: task.progressPercent,
    originalEstimateMinutes: task.originalEstimateMinutes,
    remainingEstimateMinutes: task.remainingEstimateMinutes,
    parentTaskId: task.parentTaskId,
    blockCompleteWhenOpenChildren: task.blockCompleteWhenOpenChildren,
    blockCompleteWhenMandatoryIncomplete: task.blockCompleteWhenMandatoryIncomplete,
    primaryCategoryId: task.primaryCategoryId,
    setPrimaryCategory: true,
    visibility: task.visibility,
    setVisibility: false,
    assignees: list.map((a) => ({
      userId: a.userId,
      role: a.role,
      isPrimary: a.role === 'Responsible',
    })),
  }
}
import { ApiError, api, apiRequest, apiUpload } from './http'
import { prefixed } from '@/core/runtime/base'
import type { RaaviDoc } from './wiki'

export type TaskPriority = 'Lowest' | 'Low' | 'Normal' | 'High' | 'Highest'

export type TaskAssigneeRole = 'Responsible' | 'Contributor' | 'Reviewer' | 'Approver' | 'Observer'

export interface TaskAssignee {
  userId: string
  name: string | null
  role: TaskAssigneeRole | string
  isPrimary: boolean
  assignedAt?: string | null
  removedAt?: string | null
  assignedBy?: string | null
  assignedByName?: string | null
}

export interface TaskChecklistItem {
  id: string
  title: string
  isDone: boolean
  isRequired: boolean
  sortOrder: number
  doneAt: string | null
  doneBy: string | null
  doneByName: string | null
}

export interface TaskChecklist {
  id: string
  title: string
  sortOrder: number
  items: TaskChecklistItem[]
}

export interface TaskComment {
  id: string
  threadId: string
  parentId: string | null
  body: RaaviDoc
  isDeleted: boolean
  authorId: string
  authorName: string | null
  createdAt: string
  editedAt: string | null
  revision: number
  canEdit: boolean
  canDelete: boolean
}

export interface TaskCommentsPage {
  items: TaskComment[]
  total: number
  canComment: boolean
  watching: boolean
  sort: string
}

export interface TaskAttachment {
  id: string
  taskId: string
  commentId: string | null
  fileName: string
  mediaType: string
  size: number
  isImage: boolean
  createdAt: string
  createdBy: string
  createdByName: string | null
}

export interface TaskWatcher {
  userId: string
  name: string | null
  state: string
  updatedAt: string
}

export interface TaskWatchers {
  items: TaskWatcher[]
  watching: boolean
  canManage: boolean
}

export interface TaskActivity {
  id: string
  kind: string
  actorId: string
  actorName: string | null
  title: string
  occurredAt: string
}

export interface TaskTimeEntry {
  id: string
  taskId: string
  userId: string
  userName: string | null
  workDate: string
  durationMinutes: number
  description: string | null
  isOpeningBalance: boolean
  createdAt: string
  updatedAt: string
  revision: number
  canEdit: boolean
  canDelete: boolean
}

export interface TaskTimeSummary {
  totalMinutes: number
  entryMinutes: number
  openingBalanceMinutes: number
  actualSpentMinutes: number | null
  originalEstimateMinutes: number | null
  remainingEstimateMinutes: number | null
  /** False when cached ActualSpentMinutes diverges from the sum of active time entries. */
  actualSpentMatchesEntries: boolean
  byUser: { userId: string; userName: string | null; durationMinutes: number }[]
  items: TaskTimeEntry[]
  canLog: boolean
  canManageOthers: boolean
}

export interface TaskTransitionOption {
  toStatusId: string
  key: string | null
  name: string
}

export interface TaskTransitions {
  fromStatusId: string
  allowed: TaskTransitionOption[]
}

export interface TaskWorkflowStatus {
  id: string
  key: string
  name: string
  category: string
  color: string | null
}

export interface TaskWorkflowDraftStatus {
  key: string
  name: string
  category: string
  color: string | null
  sortOrder: number
  isInitial: boolean
  requiresCompleteGuards: boolean
}

export interface TaskWorkflowDraftTransition {
  fromKey: string
  toKey: string
  key: string | null
  name: string
  requiredPermission: string
  sortOrder: number
}

export interface TaskWorkflowDraftDocument {
  statuses: TaskWorkflowDraftStatus[]
  transitions: TaskWorkflowDraftTransition[]
}

export interface TaskWorkflowVersionSummary {
  version: number
  publishedAt: string
  publishedBy: string
}

export interface TaskWorkflowMigrateResult {
  migratedCount: number
  targetVersion: number
}

export interface TaskWorkflowDefinition {
  id: string
  spaceKey: string
  name: string
  isEnabled: boolean
  latestPublishedVersion: number
  revision: number
  draft: TaskWorkflowDraftDocument | null
  published: { definitionId: string; version: number; statuses: TaskWorkflowStatus[]; transitions: unknown[] } | null
}

export interface TaskBoardColumn {
  status: TaskWorkflowStatus
  total: number
  items: Task[]
  nextCursor: string | null
}

export interface TaskTimelineItem {
  id: string
  title: string
  startDate: string | null
  dueDate: string | null
  progressPercent: number | null
  parentTaskId: string | null
  status: 'Open' | 'Done'
  workflowStatus: TaskWorkflowStatus | null
  canEdit: boolean
  openChildCount: number
}

export interface TaskTimelineNode {
  item: TaskTimelineItem
  children: TaskTimelineNode[]
}

export interface TaskTimelineDependency {
  id: string
  predecessorTaskId: string
  successorTaskId: string
  type: string
}

export interface TaskTimeline {
  from: string
  to: string
  roots: TaskTimelineNode[]
  undated: TaskTimelineItem[]
  dependencies: TaskTimelineDependency[]
}

export interface TaskEstimateAllocation {
  userId: string
  userName: string | null
  roleSnapshot: string
  allocatedMinutes: number
  revision: number
  updatedAt: string
}

export interface TaskWorkloadContribution {
  taskId: string
  title: string
  allocatedMinutes: number
}

export interface TaskWorkloadBucket {
  periodStart: string
  periodEnd: string
  capacityMinutes: number
  allocatedMinutes: number
  actualMinutes: number
  overloaded: boolean
  contributions: TaskWorkloadContribution[]
}

export interface TaskWorkloadUser {
  userId: string
  userName: string | null
  buckets: TaskWorkloadBucket[]
  totalCapacityMinutes: number
  totalAllocatedMinutes: number
  totalActualMinutes: number
  overloaded: boolean
}

export interface TaskWorkload {
  from: string
  to: string
  bucket: string
  users: TaskWorkloadUser[]
}

export interface TaskAnalyticsCount {
  key: string
  label: string | null
  count: number
}

export interface TaskAnalyticsSummary {
  spaceKey: string
  spaceName: string
  includeArchived: boolean
  openCount: number
  doneCount: number
  archivedCount: number
  overdueCount: number
  slaBreachedCount: number
  dueNext7Days: number
  completedLast30Days: number
  unassignedOpenCount: number
  byPriority: TaskAnalyticsCount[]
  byWorkflowStatus: TaskAnalyticsCount[]
  byCategory: TaskAnalyticsCount[]
  topAssignees: TaskAnalyticsCount[]
}

export interface TaskContentLink {
  id: string
  contentId: string
  title: string
  spaceKey: string
  slug: string
  relationshipType: string
  isPrimary: boolean
  createdAt: string
  canEdit: boolean
}

export interface TaskReminderRow {
  minutesBefore: number
  inApp: boolean
  email: boolean
}

export interface TaskRecurrence {
  active: boolean
  anchorDate: string
  dueOffsetDays: number
  frequency: string
  interval: number
  weekDays: number
  calendar: string
  until: string | null
  count: number | null
  monthWeek: number
  lastMaterializedOccurrence: string | null
}

export interface TaskRecurrenceInstance {
  taskId: string
  occurrence: string
  dueDate: string | null
  status: string
}

export interface TaskTemplateSummary {
  id: string
  name: string
  description: string | null
  primaryCategoryId: string | null
  createdAt: string
  updatedAt: string
}

export interface TaskDependencyRow {
  id: string
  predecessorTaskId: string
  successorTaskId: string
  type: string
  createdAt: string
}

export interface TaskBoard {
  workflowDefinitionId: string
  workflowVersion: number
  columns: TaskBoardColumn[]
}

export type TaskInboxSourceKind = 'Native' | 'Jira' | 'All'

export interface TaskInboxExternal {
  linkId: string
  taskId: string
  taskTitle: string | null
  issueKey: string
  summary: string | null
  status: string | null
  issueUrl: string | null
  connectorName: string
  isDone: boolean
}

export interface TaskInboxItem {
  sourceKind: TaskInboxSourceKind | string
  task: Task | null
  external: TaskInboxExternal | null
}

export type TaskVisibility = 'Organizational' | 'Confidential'

export interface Task {
  id: string
  number: number
  displayNumber: string
  visibility: TaskVisibility
  primaryCategoryId: string | null
  categoryPath: string[]
  spaceKey: string
  spaceName: string
  contentId: string | null
  title: string
  notes: string | null
  status: 'Open' | 'Done'
  workflowStatus: TaskWorkflowStatus | null
  priority: TaskPriority
  assigneeId: string | null
  assigneeName: string | null
  assignees: TaskAssignee[]
  /** yyyy-MM-dd (a calendar date, no time zone). */
  dueDate: string | null
  startDate: string | null
  parentTaskId: string | null
  originalEstimateMinutes: number | null
  remainingEstimateMinutes: number | null
  actualSpentMinutes: number | null
  progressPercent: number | null
  blockCompleteWhenOpenChildren: boolean
  blockCompleteWhenMandatoryIncomplete: boolean
  childCount: number
  openChildCount: number
  checklistProgressPercent: number | null
  attachmentCount: number
  isOverdue: boolean
  slaResolveBy: string | null
  slaBreachedAt: string | null
  completedAt: string | null
  archivedAt: string | null
  createdAt: string
  createdByName: string | null
  revision: number
  rights: { canEdit: boolean; canComplete: boolean; canReopen: boolean; canDelete: boolean }
}

export interface TaskInput {
  title: string
  notes: string | null
  assigneeId: string | null
  dueDate: string | null
  startDate?: string | null
  contentId: string | null
  priority?: TaskPriority
  parentTaskId?: string | null
  progressPercent?: number | null
  originalEstimateMinutes?: number | null
  remainingEstimateMinutes?: number | null
  blockCompleteWhenOpenChildren?: boolean | null
  blockCompleteWhenMandatoryIncomplete?: boolean | null
  assignees?: { userId: string; role: string; isPrimary: boolean }[] | null
  slaResolveBy?: string | null
  clearSlaResolveBy?: boolean | null
  primaryCategoryId?: string | null
  setPrimaryCategory?: boolean
  visibility?: TaskVisibility | null
  setVisibility?: boolean
}

export interface TaskCategoryTreeNode {
  id: string
  parentCategoryId: string | null
  name: string
  code: string | null
  isActive: boolean
  allowTaskCreation: boolean
  sortOrder: number
  directTaskCount: number
  subtreeHasTasks: boolean
  children: TaskCategoryTreeNode[]
}

export interface TaskCategory {
  id: string
  parentCategoryId: string | null
  name: string
  code: string | null
  description: string | null
  sortOrder: number
  isActive: boolean
  isArchived: boolean
  allowTaskCreation: boolean
  defaultAssigneeUserId: string | null
  defaultWorkflowDefinitionId: string | null
  defaultPriority: TaskPriority | string | null
  revision: number
  updatedAt: string
}

export interface TaskCategoryAssignmentPreview {
  categoryId: string
  categoryPath: string[]
  assigneeUserId: string | null
  assigneeName: string | null
  assignmentSource: 'Manual' | 'CategoryDirect' | 'CategoryInherited' | 'Unassigned' | string
  sourceCategoryId: string | null
  inheritedFromParent: boolean
  defaultPriority: string | null
  defaultWorkflowDefinitionId: string | null
}

export interface TaskBulkResult {
  results: { taskId: string; ok: boolean; errorCode: string | null; message: string | null }[]
  succeeded: number
  failed: number
}

const enc = encodeURIComponent

export const tasksApi = {
  one: (id: string) => api<Task>('GET', `/tasks/${enc(id)}`),
  mine: (status?: 'Open' | 'Done') => api<Task[]>('GET', `/tasks/mine${status ? `?status=${status}` : ''}`),
  forContent: (contentId: string, status?: 'Open' | 'Done', opts?: { archived?: boolean }) => {
    const q = new URLSearchParams()
    if (status) q.set('status', status)
    if (opts?.archived) q.set('archived', 'true')
    const qs = q.toString()
    return api<Task[]>('GET', `/content/${enc(contentId)}/tasks${qs ? `?${qs}` : ''}`)
  },
  assignees: (id: string, history = false) => api<TaskAssignee[]>('GET', `/tasks/${enc(id)}/assignees${history ? '?history=true' : ''}`),
  children: (id: string) => api<Task[]>('GET', `/tasks/${enc(id)}/children`),
  promote: (id: string) => api<Task>('POST', `/tasks/${enc(id)}/promote`),
  checklists: (id: string) => api<TaskChecklist[]>('GET', `/tasks/${enc(id)}/checklists`),
  createChecklist: (taskId: string, title: string) => api<TaskChecklist>('POST', `/tasks/${enc(taskId)}/checklists`, { title }),
  deleteChecklist: (id: string) => api<void>('DELETE', `/task-checklists/${enc(id)}`),
  addChecklistItem: (checklistId: string, body: { title: string; isRequired?: boolean }) =>
    api<TaskChecklistItem>('POST', `/task-checklists/${enc(checklistId)}/items`, body),
  updateChecklistItem: (id: string, body: { title?: string; isRequired?: boolean; isDone?: boolean; sortOrder?: number }) =>
    api<TaskChecklistItem>('PUT', `/task-checklist-items/${enc(id)}`, body),
  deleteChecklistItem: (id: string) => api<void>('DELETE', `/task-checklist-items/${enc(id)}`),
  reorderChecklistItems: (checklistId: string, orderedIds: string[]) =>
    api<void>('PUT', `/task-checklists/${enc(checklistId)}/reorder`, orderedIds),
  comments: (id: string, opts?: { skip?: number; take?: number; sort?: 'asc' | 'desc' }) => {
    const q = new URLSearchParams()
    if (opts?.skip != null) q.set('skip', String(opts.skip))
    if (opts?.take != null) q.set('take', String(opts.take))
    if (opts?.sort) q.set('sort', opts.sort)
    const qs = q.toString()
    return api<TaskCommentsPage>(`GET`, `/tasks/${enc(id)}/comments${qs ? `?${qs}` : ''}`)
  },
  createComment: (taskId: string, body: RaaviDoc, parentId?: string) =>
    api<TaskComment>('POST', `/tasks/${enc(taskId)}/comments${parentId ? `?parentId=${enc(parentId)}` : ''}`, { body }),
  editComment: (comment: TaskComment, body: RaaviDoc) =>
    apiRequest<TaskComment>('PUT', `/task-comments/${enc(comment.id)}`, { body }, { ifMatch: `"r${comment.revision}"` }).then((r) => r.data),
  deleteComment: (id: string) => api<void>('DELETE', `/task-comments/${enc(id)}`),
  attachments: (id: string) => api<TaskAttachment[]>('GET', `/tasks/${enc(id)}/attachments`),
  uploadAttachment: (taskId: string, file: File, commentId?: string) => {
    const q = commentId ? `?commentId=${enc(commentId)}` : ''
    const form = new FormData()
    form.append('file', file)
    return apiUpload<TaskAttachment>(`/tasks/${enc(taskId)}/attachments${q}`, form)
  },
  attachmentUrl: (id: string) => prefixed(`/api/v1/task-attachments/${enc(id)}`),
  attachmentPreviewUrl: (id: string) => prefixed(`/api/v1/task-attachments/${enc(id)}/preview`),
  attachmentOfficePreviewUrl: (id: string) => prefixed(`/api/v1/task-attachments/${enc(id)}/preview/office`),
  deleteAttachment: (id: string) => api<void>('DELETE', `/task-attachments/${enc(id)}`),
  watchers: (id: string) => api<TaskWatchers>('GET', `/tasks/${enc(id)}/watchers`),
  setWatch: (id: string, watching: boolean) => api<TaskWatchers>('PUT', `/tasks/${enc(id)}/watch`, { watching }),
  addWatcher: (id: string, userId: string) => api<TaskWatchers>('POST', `/tasks/${enc(id)}/watchers`, { userId }),
  activity: (id: string, limit?: number) =>
    api<TaskActivity[]>('GET', `/tasks/${enc(id)}/activity${limit != null ? `?limit=${limit}` : ''}`),
  time: (id: string, opts?: { userId?: string; from?: string; to?: string }) => {
    const q = new URLSearchParams()
    if (opts?.userId) q.set('userId', opts.userId)
    if (opts?.from) q.set('from', opts.from)
    if (opts?.to) q.set('to', opts.to)
    const qs = q.toString()
    return api<TaskTimeSummary>('GET', `/tasks/${enc(id)}/time${qs ? `?${qs}` : ''}`)
  },
  logTime: (taskId: string, body: { userId?: string | null; workDate: string; durationMinutes: number; description?: string | null }) =>
    api<TaskTimeEntry>('POST', `/tasks/${enc(taskId)}/time`, body),
  updateTime: (entry: TaskTimeEntry, body: { workDate?: string; durationMinutes?: number; description?: string | null }) =>
    apiRequest<TaskTimeEntry>('PUT', `/task-time/${enc(entry.id)}`, body, { ifMatch: `"r${entry.revision}"` }).then((r) => r.data),
  deleteTime: (id: string) => api<void>('DELETE', `/task-time/${enc(id)}`),
  list: (spaceKey: string, status?: 'Open' | 'Done', opts?: { archived?: boolean; category?: string }) => {
    const q = new URLSearchParams()
    if (status) q.set('status', status)
    if (opts?.archived) q.set('archived', 'true')
    if (opts?.category) q.set('category', opts.category)
    const qs = q.toString()
    return api<Task[]>('GET', `/spaces/${enc(spaceKey)}/tasks${qs ? `?${qs}` : ''}`)
  },
  inbox: (
    spaceKey: string,
    opts?: { status?: 'Open' | 'Done'; sourceKind?: TaskInboxSourceKind; archived?: boolean },
  ) => {
    const q = new URLSearchParams()
    if (opts?.status) q.set('status', opts.status)
    if (opts?.sourceKind) q.set('sourceKind', opts.sourceKind)
    if (opts?.archived) q.set('archived', 'true')
    const qs = q.toString()
    return api<TaskInboxItem[]>('GET', `/spaces/${enc(spaceKey)}/tasks/inbox${qs ? `?${qs}` : ''}`)
  },
  mineInbox: (opts?: { status?: 'Open' | 'Done'; sourceKind?: TaskInboxSourceKind }) => {
    const q = new URLSearchParams()
    if (opts?.status) q.set('status', opts.status)
    if (opts?.sourceKind) q.set('sourceKind', opts.sourceKind)
    const qs = q.toString()
    return api<TaskInboxItem[]>('GET', `/tasks/mine/inbox${qs ? `?${qs}` : ''}`)
  },
  board: (
    spaceKey: string,
    opts?: { status?: 'Open' | 'Done'; assignee?: string; category?: string; priority?: TaskPriority; dueBefore?: string; dueAfter?: string; q?: string; archived?: boolean },
  ) => {
    const q = new URLSearchParams()
    if (opts?.status) q.set('status', opts.status)
    if (opts?.assignee) q.set('assignee', opts.assignee)
    if (opts?.category) q.set('category', opts.category)
    if (opts?.priority) q.set('priority', opts.priority)
    if (opts?.dueBefore) q.set('dueBefore', opts.dueBefore)
    if (opts?.dueAfter) q.set('dueAfter', opts.dueAfter)
    if (opts?.q) q.set('q', opts.q)
    if (opts?.archived) q.set('archived', 'true')
    const qs = q.toString()
    return api<TaskBoard>('GET', `/spaces/${enc(spaceKey)}/tasks/board${qs ? `?${qs}` : ''}`)
  },
  boardColumn: (
    spaceKey: string,
    statusId: string,
    opts?: {
      cursor?: string
      status?: 'Open' | 'Done'
      assignee?: string
      category?: string
      priority?: TaskPriority
      dueBefore?: string
      dueAfter?: string
      q?: string
      archived?: boolean
    },
  ) => {
    const q = new URLSearchParams()
    if (opts?.cursor) q.set('cursor', opts.cursor)
    if (opts?.status) q.set('status', opts.status)
    if (opts?.assignee) q.set('assignee', opts.assignee)
    if (opts?.category) q.set('category', opts.category)
    if (opts?.priority) q.set('priority', opts.priority)
    if (opts?.dueBefore) q.set('dueBefore', opts.dueBefore)
    if (opts?.dueAfter) q.set('dueAfter', opts.dueAfter)
    if (opts?.q) q.set('q', opts.q)
    if (opts?.archived) q.set('archived', 'true')
    const qs = q.toString()
    return api<TaskBoardColumn>('GET', `/spaces/${enc(spaceKey)}/tasks/board/columns/${enc(statusId)}${qs ? `?${qs}` : ''}`)
  },
  syncExternalTodos: () =>
    api<{ linksChecked: number; raaviTasksUpdated: number }>('POST', '/tasks/sync-external-todos', {}),
  listTransitions: (id: string) => api<TaskTransitions>('GET', `/tasks/${enc(id)}/transitions`),
  transition: (id: string, body: { toStatusId?: string; transitionKey?: string }, revision: number) =>
    apiRequest<void>('POST', `/tasks/${enc(id)}/transitions`, body, { ifMatch: `"r${revision}"` }).then(() => undefined),
  timeline: (spaceKey: string, from: string, to: string, opts?: { status?: 'Open' | 'Done'; root?: string; archived?: boolean }) => {
    const q = new URLSearchParams({ from, to })
    if (opts?.status) q.set('status', opts.status)
    if (opts?.root) q.set('root', opts.root)
    if (opts?.archived) q.set('archived', 'true')
    return api<TaskTimeline>('GET', `/spaces/${enc(spaceKey)}/tasks/timeline?${q}`)
  },
  contentLinks: (taskId: string) => api<TaskContentLink[]>('GET', `/tasks/${enc(taskId)}/content-links`),
  addContentLink: (taskId: string, body: { contentId: string; relationshipType?: string }) =>
    api<TaskContentLink>('POST', `/tasks/${enc(taskId)}/content-links`, body),
  makeContentLinkPrimary: (task: Task, linkId: string) =>
    apiRequest<Task>('POST', `/tasks/${enc(task.id)}/content-links/${enc(linkId)}/make-primary`, {}, { ifMatch: `"r${task.revision}"` }).then(
      (r) => r.data,
    ),
  removeContentLink: (linkId: string) => api<void>('DELETE', `/task-content-links/${enc(linkId)}`),
  reminders: (taskId: string) => api<TaskReminderRow[]>('GET', `/tasks/${enc(taskId)}/reminders`),
  replaceReminders: (taskId: string, rows: TaskReminderRow[], dueDate?: string | null) =>
    api<TaskReminderRow[]>('PUT', `/tasks/${enc(taskId)}/reminders`, {
      reminders: rows,
      ...(dueDate ? { dueDate } : {}),
    }),
  recurrence: (taskId: string) => api<TaskRecurrence | null>('GET', `/tasks/${enc(taskId)}/recurrence`),
  upsertRecurrence: (taskId: string, body: Record<string, unknown>) =>
    api<TaskRecurrence>('PUT', `/tasks/${enc(taskId)}/recurrence`, body),
  removeRecurrence: (taskId: string) => api<void>('DELETE', `/tasks/${enc(taskId)}/recurrence`),
  recurrenceInstances: (taskId: string) => api<TaskRecurrenceInstance[]>('GET', `/tasks/${enc(taskId)}/recurrence/instances`),
  taskTemplates: (spaceKey: string) => api<TaskTemplateSummary[]>('GET', `/spaces/${enc(spaceKey)}/task-templates`),
  createFromTemplate: (spaceKey: string, templateId: string, body?: { title?: string }) =>
    api<Task>('POST', `/spaces/${enc(spaceKey)}/tasks/from-template/${enc(templateId)}`, body ?? {}),
  saveAsTemplate: (taskId: string, body: { name?: string; description?: string }) =>
    api<TaskTemplateSummary>('POST', `/tasks/${enc(taskId)}/save-as-template`, body),
  pushMicrosoftTodo: (taskId: string) =>
    api<{ listId: string; taskId: string; webUrl: string | null }>('POST', `/tasks/${enc(taskId)}/push-microsoft-todo`, {}),
  pushGoogleTasks: (taskId: string) =>
    api<{ listId: string; taskId: string; webUrl: string | null }>('POST', `/tasks/${enc(taskId)}/push-google-tasks`, {}),
  dependencies: (taskId: string) => api<TaskDependencyRow[]>('GET', `/tasks/${enc(taskId)}/dependencies`),
  addDependency: (taskId: string, predecessorTaskId: string) =>
    api<TaskDependencyRow>('POST', `/tasks/${enc(taskId)}/dependencies`, { predecessorTaskId }),
  removeDependency: (dependencyId: string) => api<void>('DELETE', `/task-dependencies/${enc(dependencyId)}`),
  allocations: (taskId: string) => api<TaskEstimateAllocation[]>('GET', `/tasks/${enc(taskId)}/allocations`),
  replaceAllocations: (task: Task, rows: { userId: string; allocatedMinutes: number }[]) =>
    apiRequest<TaskEstimateAllocation[]>('PUT', `/tasks/${enc(task.id)}/allocations`, rows, { ifMatch: `"r${task.revision}"` }).then(
      (r) => r.data,
    ),
  workload: (spaceKey: string, from: string, to: string, opts?: { bucket?: 'day' | 'week'; userIds?: string[]; archived?: boolean }) => {
    const q = new URLSearchParams({ from, to, bucket: opts?.bucket ?? 'week' })
    if (opts?.userIds?.length) for (const id of opts.userIds) q.append('userIds', id)
    if (opts?.archived) q.set('archived', 'true')
    return api<TaskWorkload>('GET', `/spaces/${enc(spaceKey)}/workload?${q}`)
  },
  create: (spaceKey: string, body: TaskInput) => api<Task>('POST', `/spaces/${enc(spaceKey)}/tasks`, body),
  bulk: (spaceKey: string, body: { operation: string; taskIds: string[]; priority?: string; toStatusId?: string; transitionKey?: string }) =>
    api<TaskBulkResult>('POST', `/spaces/${enc(spaceKey)}/tasks/bulk`, body),
  update: (task: Task, body: TaskInput) => apiRequest<Task>('PUT', `/tasks/${enc(task.id)}`, body, { ifMatch: `"r${task.revision}"` }).then((r) => r.data),
  complete: (id: string, body: RaaviDoc) => api<Task>('POST', `/tasks/${enc(id)}/complete`, { body }),
  reopen: (id: string) => api<Task>('POST', `/tasks/${enc(id)}/reopen`),
  archive: (id: string) => api<Task>('POST', `/tasks/${enc(id)}/archive`),
  restore: (id: string) => api<Task>('POST', `/tasks/${enc(id)}/restore`),
  remove: (id: string) => api<void>('DELETE', `/tasks/${enc(id)}`),
  exportUrl: (spaceKey: string) => prefixed(`/api/v1/spaces/${enc(spaceKey)}/tasks/export`),
  analytics: (spaceKey: string, opts?: { archived?: boolean; categoryId?: string }) => {
    const q = new URLSearchParams()
    if (opts?.archived) q.set('archived', 'true')
    if (opts?.categoryId) q.set('category', opts.categoryId)
    const qs = q.toString()
    return api<TaskAnalyticsSummary>('GET', `/spaces/${enc(spaceKey)}/tasks/analytics${qs ? `?${qs}` : ''}`)
  },
  analyticsExportUrl: (spaceKey: string, opts?: { archived?: boolean; categoryId?: string }) => {
    const q = new URLSearchParams()
    if (opts?.archived) q.set('archived', 'true')
    if (opts?.categoryId) q.set('category', opts.categoryId)
    const qs = q.toString()
    return prefixed(`/api/v1/spaces/${enc(spaceKey)}/tasks/analytics/export${qs ? `?${qs}` : ''}`)
  },
  spaceWorkflow: async (spaceKey: string) => {
    const rows = await api<TaskWorkflowDefinition[]>('GET', `/spaces/${enc(spaceKey)}/task-workflows`)
    if (!rows[0]) {
      throw new ApiError(404, 'task.workflow.not_found', 'Task workflow was not found.')
    }
    return rows[0]
  },
  saveWorkflowDraft: (def: TaskWorkflowDefinition, draft: TaskWorkflowDraftDocument) =>
    apiRequest<TaskWorkflowDefinition>('PUT', `/task-workflows/${enc(def.id)}`, draft, { ifMatch: `"r${def.revision}"` }).then((r) => r.data),
  publishWorkflow: (def: TaskWorkflowDefinition) =>
    apiRequest<TaskWorkflowDefinition>('POST', `/task-workflows/${enc(def.id)}/publish`, {}, { ifMatch: `"r${def.revision}"` }).then((r) => r.data),
  listWorkflowVersions: (definitionId: string) => api<TaskWorkflowVersionSummary[]>('GET', `/task-workflows/${enc(definitionId)}/versions`),
  enableWorkflow: (def: TaskWorkflowDefinition) =>
    apiRequest<TaskWorkflowDefinition>('POST', `/task-workflows/${enc(def.id)}/enable`, {}, { ifMatch: `"r${def.revision}"` }).then((r) => r.data),
  disableWorkflow: (def: TaskWorkflowDefinition) =>
    apiRequest<TaskWorkflowDefinition>('POST', `/task-workflows/${enc(def.id)}/disable`, {}, { ifMatch: `"r${def.revision}"` }).then((r) => r.data),
  migrateTasksToLatest: (spaceKey: string) => api<TaskWorkflowMigrateResult>('POST', `/spaces/${enc(spaceKey)}/task-workflows/migrate-tasks`),
}

export const taskCategoriesApi = {
  tree: (includeInactive = false) =>
    api<TaskCategoryTreeNode[]>('GET', `/task-categories/tree${includeInactive ? '?includeInactive=true' : ''}`),
  one: (id: string) => api<TaskCategory>('GET', `/task-categories/${enc(id)}`),
  create: (body: { name: string; code?: string | null; description?: string | null; parentCategoryId?: string | null; sortOrder?: number }) =>
    api<TaskCategory>('POST', '/task-categories', body),
  update: (
    cat: TaskCategory,
    body: {
      name: string
      code?: string | null
      description?: string | null
      isActive?: boolean | null
      allowTaskCreation?: boolean | null
      defaultAssigneeUserId?: string | null
      setDefaultAssignee?: boolean
      setDefaultPriority?: boolean
      defaultPriority?: string | null
      sortOrder?: number | null
    },
  ) => apiRequest<void>('PUT', `/task-categories/${enc(cat.id)}`, body, { ifMatch: `"r${cat.revision}"` }).then(() => undefined),
  archive: (cat: TaskCategory) =>
    apiRequest<void>('POST', `/task-categories/${enc(cat.id)}/archive`, {}, { ifMatch: `"r${cat.revision}"` }).then(() => undefined),
  move: (cat: TaskCategory, parentCategoryId: string | null, insertIndex: number) =>
    apiRequest<TaskCategory>('POST', `/task-categories/${enc(cat.id)}/move`, { parentCategoryId, insertIndex }, {
      ifMatch: `"r${cat.revision}"`,
    }).then((r) => r.data),
  resolveAssignment: (body: { spaceKey: string; categoryId: string; manualAssigneeUserId?: string | null }) =>
    api<TaskCategoryAssignmentPreview>('POST', '/task-categories/resolve-assignment', body),
}

/** Flat selectable categories for dropdowns (path labels). */
export type TaskSecurityCatalog = {
  permissions: { key: string; description: string }[]
  builtinRoles: { key: string; name: string; description: string }[]
}

export type TaskCustomRole = {
  id: string
  name: string
  description: string | null
  permissions: string[]
  revision: number
}

export type TaskRoleAssignment = {
  id: string
  userId: string
  roleKind: 'Builtin' | 'Custom'
  builtinRoleKey: string | null
  customRoleId: string | null
  scope: 'Tenant' | 'CategorySubtree'
  categoryId: string | null
  createdAt: string
}

export const taskSecurityApi = {
  catalog: () => api<TaskSecurityCatalog>('GET', '/task-security/catalog'),
  listRoles: () => api<TaskCustomRole[]>('GET', '/task-security/roles'),
  createRole: (body: { name: string; description?: string | null; permissions: string[] }) =>
    api<TaskCustomRole>('POST', '/task-security/roles', body),
  updateRole: (role: TaskCustomRole, body: { name: string; description?: string | null; permissions: string[] }) =>
    apiRequest<TaskCustomRole>('PUT', `/task-security/roles/${enc(role.id)}`, body, { ifMatch: `"r${role.revision}"` }).then((r) => r.data),
  deleteRole: (id: string) => api<void>('DELETE', `/task-security/roles/${enc(id)}`),
  listAssignments: () => api<TaskRoleAssignment[]>('GET', '/task-security/assignments'),
  assign: (body: {
    userId: string
    roleKind: 'Builtin' | 'Custom'
    builtinRoleKey?: string | null
    customRoleId?: string | null
    scope: 'Tenant' | 'CategorySubtree'
    categoryId?: string | null
  }) => api<TaskRoleAssignment>('POST', '/task-security/assignments', body),
  unassign: (id: string) => api<void>('DELETE', `/task-security/assignments/${enc(id)}`),
}

/** Category ids for a node and all descendants (for template/list filtering). */
export function collectTaskCategorySubtreeIds(nodes: TaskCategoryTreeNode[], rootId: string): Set<string> {
  function collect(node: TaskCategoryTreeNode, into: Set<string>) {
    into.add(node.id)
    for (const c of node.children) collect(c, into)
  }

  function find(node: TaskCategoryTreeNode): Set<string> | null {
    if (node.id === rootId) {
      const s = new Set<string>()
      collect(node, s)
      return s
    }
    for (const c of node.children) {
      const found = find(c)
      if (found) return found
    }
    return null
  }

  for (const n of nodes) {
    const found = find(n)
    if (found) return found
  }
  return new Set([rootId])
}

export function flattenTaskCategoryOptions(
  nodes: TaskCategoryTreeNode[],
  prefix = '',
): { value: string; label: string; disabled: boolean }[] {
  const out: { value: string; label: string; disabled: boolean }[] = []
  const sorted = [...nodes].sort((a, b) => a.sortOrder - b.sortOrder || a.name.localeCompare(b.name))
  for (const n of sorted) {
    const label = `${prefix}${n.name}`
    out.push({ value: n.id, label, disabled: !n.isActive || !n.allowTaskCreation })
    if (n.children.length) out.push(...flattenTaskCategoryOptions(n.children, `${label} / `))
  }
  return out
}

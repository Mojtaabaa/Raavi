import type { Task } from '@/core/api/tasks'

export type TaskAdvTokens = {
  text: string
  overdue?: boolean
  dueToday?: boolean
  dueWeek?: boolean
  noDue?: boolean
  unassigned?: boolean
  hasAttachment?: boolean
  hasNotes?: boolean
  highPriority?: boolean
  confidential?: boolean
  slaBreached?: boolean
  openChildren?: boolean
}

const TOKEN_MAP: Record<string, keyof Omit<TaskAdvTokens, 'text'>> = {
  overdue: 'overdue',
  عقب‌افتاده: 'overdue',
  due: 'dueToday',
  today: 'dueToday',
  امروز: 'dueToday',
  due7: 'dueWeek',
  week: 'dueWeek',
  هفته: 'dueWeek',
  nodue: 'noDue',
  'no-due': 'noDue',
  بدون‌موعد: 'noDue',
  unassigned: 'unassigned',
  'no-assignee': 'unassigned',
  'بدون-مسئول': 'unassigned',
  attachment: 'hasAttachment',
  attachments: 'hasAttachment',
  ضمیمه: 'hasAttachment',
  notes: 'hasNotes',
  یادداشت: 'hasNotes',
  priority: 'highPriority',
  important: 'highPriority',
  اولویت: 'highPriority',
  confidential: 'confidential',
  محرمانه: 'confidential',
  sla: 'slaBreached',
  subtasks: 'openChildren',
  children: 'openChildren',
  زیروظیفه: 'openChildren',
}

export function parseTaskAdvancedQuery(raw: string): TaskAdvTokens {
  const tokens: TaskAdvTokens = { text: '' }
  const textParts: string[] = []
  for (const part of raw.trim().split(/\s+/).filter(Boolean)) {
    const colon = part.match(/^([^:]+):(.+)$/) ?? part.match(/^([^:]+)$/)
    if (!colon) continue
    const key = colon[1]!.toLowerCase()
    const val = (colon[2] ?? 'yes').toLowerCase()
    const mapped = TOKEN_MAP[key]
    if (mapped && (val === 'yes' || val === '1' || val === 'true' || val === '*')) {
      tokens[mapped] = true
    } else if (!part.includes(':')) {
      textParts.push(part)
    } else {
      textParts.push(part)
    }
  }

  tokens.text = textParts.join(' ').trim()
  return tokens
}

function addDaysIso(iso: string, days: number) {
  const [ys, ms, ds] = iso.split('-')
  const y = Number(ys)
  const m = Number(ms)
  const d = Number(ds)
  const dt = new Date(Date.UTC(y, m - 1, d))
  dt.setUTCDate(dt.getUTCDate() + days)
  return `${dt.getUTCFullYear()}-${String(dt.getUTCMonth() + 1).padStart(2, '0')}-${String(dt.getUTCDate()).padStart(2, '0')}`
}

export function matchesTaskAdvanced(task: Task, q: TaskAdvTokens, todayIso: string): boolean {
  if (q.text) {
    const hay = `${task.title} ${task.notes ?? ''} ${task.displayNumber}`.toLowerCase()
    if (!hay.includes(q.text.toLowerCase())) return false
  }

  if (q.overdue && !task.isOverdue) return false
  if (q.dueToday && task.dueDate !== todayIso) return false
  if (q.dueWeek) {
    const end = addDaysIso(todayIso, 7)
    if (!task.dueDate || task.dueDate < todayIso || task.dueDate > end) return false
  }
  if (q.noDue && task.dueDate) return false
  if (q.unassigned) {
    const hasResponsible = task.assignees?.some((a) => a.role === 'Responsible') || task.assigneeId
    if (hasResponsible) return false
  }

  if (q.hasAttachment && (task.attachmentCount ?? 0) < 1) return false
  if (q.hasNotes && !task.notes?.trim()) return false
  if (q.highPriority && task.priority !== 'High' && task.priority !== 'Highest') return false
  if (q.confidential && task.visibility !== 'Confidential') return false
  if (q.slaBreached && !task.slaBreachedAt) return false
  if (q.openChildren && (task.openChildCount ?? 0) < 1) return false
  return true
}
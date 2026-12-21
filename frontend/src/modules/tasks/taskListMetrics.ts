import type { Task } from '@/core/api/tasks'

export type TaskListMetrics = {
  total: number
  open: number
  done: number
  overdue: number
  dueToday: number
  dueWeek: number
  unassigned: number
  sla: number
  high: number
  withAttachments: number
  avgProgress: number | null
  priority: Record<'Highest' | 'High' | 'Normal' | 'Low' | 'Lowest', number>
  statusOpenPct: number
}

function addDays(iso: string, days: number) {
  const [ys, ms, ds] = iso.split('-')
  const y = Number(ys)
  const m = Number(ms)
  const d = Number(ds)
  const dt = new Date(Date.UTC(y, m - 1, d))
  dt.setUTCDate(dt.getUTCDate() + days)
  return `${dt.getUTCFullYear()}-${String(dt.getUTCMonth() + 1).padStart(2, '0')}-${String(dt.getUTCDate()).padStart(2, '0')}`
}

export function computeTaskListMetrics(tasks: Task[], todayIso: string): TaskListMetrics {
  const weekEnd = addDays(todayIso, 7)
  const priority: TaskListMetrics['priority'] = { Highest: 0, High: 0, Normal: 0, Low: 0, Lowest: 0 }
  let open = 0
  let done = 0
  let overdue = 0
  let dueToday = 0
  let dueWeek = 0
  let unassigned = 0
  let sla = 0
  let high = 0
  let withAttachments = 0
  let progressSum = 0
  let progressN = 0

  for (const t of tasks) {
    const p = (t.priority || 'Normal') as keyof typeof priority
    if (p in priority) priority[p]++

    if (t.status === 'Done') {
      done++
      continue
    }
    open++
    if (t.isOverdue) overdue++
    if (t.dueDate === todayIso) dueToday++
    if (t.dueDate && t.dueDate >= todayIso && t.dueDate <= weekEnd) dueWeek++
    if (!t.assigneeId && !(t.assignees?.some((a) => a.role === 'Responsible'))) unassigned++
    if (t.slaBreachedAt) sla++
    if (t.priority === 'High' || t.priority === 'Highest') high++
    if ((t.attachmentCount ?? 0) > 0) withAttachments++
    if (t.progressPercent != null) {
      progressSum += t.progressPercent
      progressN++
    }
  }

  const total = tasks.length
  return {
    total,
    open,
    done,
    overdue,
    dueToday,
    dueWeek,
    unassigned,
    sla,
    high,
    withAttachments,
    avgProgress: progressN ? Math.round(progressSum / progressN) : null,
    priority,
    statusOpenPct: total ? Math.round((open / total) * 100) : 0,
  }
}
import type { Router } from 'vue-router'
import type { AppNotification } from '@/core/api/comments'
import type { Approval } from '@/core/api/approvals'
import type { AgentOperation } from '@/core/api/agent-operations'
import type { TaskInboxItem } from '@/core/api/tasks'

/** Deep links for unified inbox rows (same rules as NotificationBell where applicable). */
export async function openNotification(router: Router, n: AppNotification, markRead?: () => Promise<void>) {
  if (markRead) await markRead().catch(() => undefined)
  if (n.kind.startsWith('agent.')) await router.push({ name: 'agent-approvals' })
  else if (n.spaceKey && n.contentId) {
    await router.push({
      name: 'page',
      params: { key: n.spaceKey, id: n.contentId },
      hash: n.commentId ? `#comment-${n.commentId}` : '',
    })
  } else if (n.kind === 'calendar.reminder') await router.push({ name: 'calendar' }).catch(() => undefined)
}

export async function openApproval(router: Router, a: Approval) {
  await router.push({ name: 'page', params: { key: a.spaceKey, id: a.contentId } })
}

export async function openAgentOp(router: Router, _op: AgentOperation) {
  await router.push({ name: 'agent-approvals' })
}

export async function openTaskInboxItem(router: Router, row: TaskInboxItem) {
  if (row.task) {
    await router.push({ name: 'tasks', query: { task: row.task.id } })
    return
  }
  const url = row.external?.issueUrl
  if (url) window.open(url, '_blank', 'noopener,noreferrer')
  else if (row.external?.taskId) await router.push({ name: 'tasks', query: { task: row.external.taskId } })
}
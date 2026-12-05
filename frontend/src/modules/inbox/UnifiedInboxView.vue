<script setup lang="ts">
import { computed, onBeforeUnmount, onMounted, ref, watch } from 'vue'
import { useI18n } from 'vue-i18n'
import { useRoute, useRouter } from 'vue-router'
import Button from 'primevue/button'
import SelectButton from 'primevue/selectbutton'
import Tag from 'primevue/tag'
import Message from 'primevue/message'
import Checkbox from 'primevue/checkbox'
import UserAvatar from '@/app/UserAvatar.vue'
import { notificationsApi, type AppNotification } from '@/core/api/comments'
import { approvalsApi, type Approval } from '@/core/api/approvals'
import { agentOperationsApi, type AgentOperation } from '@/core/api/agent-operations'
import { tasksApi, type TaskInboxItem } from '@/core/api/tasks'
import { useFeatureStore } from '@/stores/features'
import { useNotificationsStore } from '@/stores/notifications'
import { useHostStore } from '@/stores/host'
import { useAuthStore } from '@/stores/auth'
import { formatDate } from '@/core/i18n/locales'
import { useLocaleStore } from '@/stores/locale'
import { errorMessage } from '@/core/api/errors'
import { openAgentOp, openApproval, openNotification, openTaskInboxItem } from './useInboxNavigation'
import { listCaptures, type QuickCapture } from '@/modules/capture/quickCaptureStorage'
import { removeCaptureRemote, syncCaptures } from '@/modules/capture/captureSync'
import { openQuickCapture } from './useCaptureInboxActions'
import { getInboxStates, isRowHidden, mergeInboxRowState, snoozeUntilFromDays, type InboxRowState } from './inboxStateStorage'
import { patchInboxStateRemote, syncInboxStates } from './inboxStateSync'
import { loadInboxUiPrefs, saveInboxUiPrefs } from './inboxUiSync'

type FilterKey = 'all' | 'notifications' | 'approvals' | 'agents' | 'tasks' | 'captures'

type Row =
  | { key: string; dedupeKey: string; at: string; unread: boolean; kind: 'notifications'; notification: AppNotification }
  | { key: string; dedupeKey: string; at: string; unread: boolean; kind: 'approvals'; approval: Approval }
  | { key: string; dedupeKey: string; at: string; unread: boolean; kind: 'agents'; agent: AgentOperation }
  | { key: string; dedupeKey: string; at: string; unread: boolean; kind: 'tasks'; taskRow: TaskInboxItem }
  | { key: string; dedupeKey: string; at: string; unread: boolean; kind: 'captures'; capture: QuickCapture }

const { t, te } = useI18n()
const router = useRouter()
const route = useRoute()
const locale = useLocaleStore()
const features = useFeatureStore()
const notifStore = useNotificationsStore()
const host = useHostStore()
const auth = useAuthStore()

const filter = ref<FilterKey>('all')
const showArchived = ref(false)
const loading = ref(true)
const error = ref<unknown>(null)
const notifications = ref<AppNotification[]>([])
const approvals = ref<Approval[]>([])
const agents = ref<AgentOperation[]>([])
const taskInbox = ref<TaskInboxItem[]>([])
const captures = ref<QuickCapture[]>([])
const rowStates = ref<Record<string, InboxRowState>>({})

async function reloadStates() {
  try {
    rowStates.value = await syncInboxStates(host.tenant?.slug, auth.me?.id)
  } catch {
    rowStates.value = getInboxStates(host.tenant?.slug, auth.me?.id)
  }
}

const filterOptions = computed(() => {
  const opts: { value: FilterKey; label: string }[] = [{ value: 'all', label: t('inbox.filters.all') }]
  opts.push({ value: 'notifications', label: t('inbox.filters.notifications') })
  if (features.on('Tasks')) {
    opts.push({ value: 'approvals', label: t('inbox.filters.approvals') })
    opts.push({ value: 'tasks', label: t('inbox.filters.tasks') })
  } else {
    opts.push({ value: 'approvals', label: t('inbox.filters.approvals') })
  }
  opts.push({ value: 'agents', label: t('inbox.filters.agents') })
  opts.push({ value: 'captures', label: t('inbox.filters.captures') })
  return opts
})

function reloadCaptures() {
  captures.value = listCaptures(host.tenant?.slug, auth.me?.id)
}

function dedupeNotifications(list: Row[]): Row[] {
  const seen = new Set<string>()
  const out: Row[] = []
  for (const row of list) {
    if (row.kind !== 'notifications') {
      out.push(row)
      continue
    }
    const dk = row.dedupeKey
    if (seen.has(dk)) continue
    seen.add(dk)
    out.push(row)
  }
  return out
}

const rawRows = computed(() => {
  const list: Row[] = []
  for (const n of notifications.value) {
    const dedupeKey = `n:${n.kind}:${n.contentId ?? n.title}`
    list.push({ key: `n-${n.id}`, dedupeKey, at: n.createdAt, unread: !n.readAt, kind: 'notifications', notification: n })
  }
  for (const a of approvals.value) {
    list.push({ key: `a-${a.id}`, dedupeKey: `a:${a.id}`, at: a.requestedAt, unread: true, kind: 'approvals', approval: a })
  }
  for (const op of agents.value) {
    list.push({ key: `g-${op.id}`, dedupeKey: `g:${op.id}`, at: op.createdAt, unread: true, kind: 'agents', agent: op })
  }
  for (const ti of taskInbox.value) {
    const taskId = ti.task?.id ?? ti.external?.linkId
    const at = ti.task?.createdAt ?? new Date().toISOString()
    list.push({
      key: `t-${taskId}`,
      dedupeKey: `t:${taskId}`,
      at,
      unread: Boolean(ti.task?.isOverdue),
      kind: 'tasks',
      taskRow: ti,
    })
  }
  for (const c of captures.value) {
    list.push({
      key: `c-${c.id}`,
      dedupeKey: `c:${c.id}`,
      at: c.createdAt,
      unread: true,
      kind: 'captures',
      capture: c,
    })
  }
  list.sort((a, b) => b.at.localeCompare(a.at))
  return dedupeNotifications(list)
})

const rows = computed(() => {
  let list = rawRows.value
  if (filter.value !== 'all') list = list.filter((r) => r.kind === filter.value)
  return list.filter((r) => {
    const st = rowStates.value[r.key]
    if (showArchived.value) return Boolean(st?.archivedAt)
    if (isRowHidden(st)) return false
    return true
  })
})

const archivedCount = computed(() => rawRows.value.filter((r) => rowStates.value[r.key]?.archivedAt).length)

const unreadCount = computed(() => rows.value.filter((r) => r.unread && !showArchived.value).length)

function notificationText(n: AppNotification) {
  const key = `notifications.kind.${n.kind.replaceAll('.', '_')}`
  if (te(key)) {
    return t(key, { name: n.actorName ?? t('wiki.unknownUser'), title: n.title })
  }
  return n.title
}

function rowTitle(row: Row): string {
  if (row.kind === 'notifications') return notificationText(row.notification)
  if (row.kind === 'approvals') return t('inbox.approvalTitle', { title: row.approval.contentTitle })
  if (row.kind === 'agents') return row.agent.summary
  if (row.kind === 'captures') return row.capture.title
  if (row.kind === 'tasks') {
    if (row.taskRow.task) return row.taskRow.task.title
    return row.taskRow.external?.summary ?? row.taskRow.external?.issueKey ?? t('inbox.externalTask')
  }
  return ''
}

function rowSubtitle(row: Row): string | null {
  if (row.kind === 'captures') return t(`capture.kinds.${row.capture.kind}`)
  if (row.kind === 'tasks' && row.taskRow.task) return t('inbox.taskSpace', { name: row.taskRow.task.spaceName })
  if (row.kind === 'approvals') return row.approval.spaceKey
  if (row.kind === 'notifications' && row.notification.excerpt) return row.notification.excerpt
  return null
}

const icons: Record<string, string> = {
  notifications: 'pi pi-bell',
  approvals: 'pi pi-verified',
  agents: 'pi pi-android',
  tasks: 'pi pi-check-square',
  captures: 'pi pi-bookmark',
}

async function load() {
  loading.value = true
  error.value = null
  await reloadStates()
  await syncCaptures(host.tenant?.slug, auth.me?.id)
  reloadCaptures()
  try {
    const jobs: Promise<void>[] = [
      notificationsApi.list().then((r) => {
        notifications.value = r.items
      }),
    ]
    jobs.push(
      approvalsApi
        .list('inbox')
        .then((r) => {
          approvals.value = r
        })
        .catch(() => {
          approvals.value = []
        }),
    )
    jobs.push(
      agentOperationsApi
        .list('PendingApproval', 0, 50)
        .then((r) => {
          agents.value = r.items
        })
        .catch(() => {
          agents.value = []
        }),
    )
    if (features.on('Tasks')) {
      jobs.push(
        tasksApi
          .mineInbox({ status: 'Open' })
          .then((r) => {
            taskInbox.value = r
          })
          .catch(() => {
            taskInbox.value = []
          }),
      )
    }
    await Promise.all(jobs)
  } catch (e) {
    error.value = e
  } finally {
    loading.value = false
  }
}

onMounted(async () => {
  const prefs = await loadInboxUiPrefs()
  if (prefs) {
    filter.value = prefs.filter
    showArchived.value = prefs.showArchived
  } else if (route.query.filter === 'captures') {
    filter.value = 'captures'
  }
  void load()
  window.addEventListener('raavi:capture-saved', reloadCaptures)
})
onBeforeUnmount(() => window.removeEventListener('raavi:capture-saved', reloadCaptures))
watch(showArchived, () => reloadStates())

watch([filter, showArchived], ([f, archived]) => {
  void saveInboxUiPrefs(f, archived)
})

async function archiveRow(row: Row, e: Event) {
  e.stopPropagation()
  e.preventDefault()
  const next = mergeInboxRowState(host.tenant?.slug, auth.me?.id, row.key, { archivedAt: new Date().toISOString() })
  try {
    await patchInboxStateRemote(host.tenant?.slug, auth.me?.id, row.key, next)
  } catch {
    /* local cache already updated */
  }
  rowStates.value = getInboxStates(host.tenant?.slug, auth.me?.id)
}

async function snoozeRow(row: Row, days: number, e: Event) {
  e.stopPropagation()
  e.preventDefault()
  const next = mergeInboxRowState(host.tenant?.slug, auth.me?.id, row.key, { snoozeUntil: snoozeUntilFromDays(days) })
  try {
    await patchInboxStateRemote(host.tenant?.slug, auth.me?.id, row.key, next)
  } catch {
    /* local cache already updated */
  }
  rowStates.value = getInboxStates(host.tenant?.slug, auth.me?.id)
}

async function restoreRow(row: Row, e: Event) {
  e.stopPropagation()
  e.preventDefault()
  mergeInboxRowState(host.tenant?.slug, auth.me?.id, row.key, null)
  try {
    await patchInboxStateRemote(host.tenant?.slug, auth.me?.id, row.key, null)
  } catch {
    /* local cache already updated */
  }
  rowStates.value = getInboxStates(host.tenant?.slug, auth.me?.id)
}

async function deleteCaptureRow(row: Row, e: Event) {
  if (row.kind !== 'captures') return
  e.stopPropagation()
  e.preventDefault()
  await removeCaptureRemote(host.tenant?.slug, auth.me?.id, row.capture.id)
  reloadCaptures()
}

async function openRow(row: Row) {
  if (row.kind === 'captures') {
    openQuickCapture(router, row.capture, host.tenant?.slug, auth.me?.id)
    reloadCaptures()
    return
  }
  if (row.kind === 'notifications') {
    await openNotification(router, row.notification, () => notifStore.markRead(row.notification))
    void load()
    return
  }
  if (row.kind === 'approvals') return openApproval(router, row.approval)
  if (row.kind === 'agents') return openAgentOp(router, row.agent)
  if (row.kind === 'tasks') return openTaskInboxItem(router, row.taskRow)
}

function openQuickCaptureDialog() {
  window.dispatchEvent(new CustomEvent('raavi:quick-capture'))
}

async function markAllNotificationsRead() {
  await notifStore.markAllRead()
  notifications.value = notifications.value.map((n) => ({ ...n, readAt: n.readAt ?? new Date().toISOString() }))
}
</script>

<template>
  <section class="inbox-page" data-testid="unified-inbox">
    <header class="head">
      <h1>{{ t('inbox.title') }}</h1>
      <p class="muted">{{ t('inbox.intro') }}</p>
    </header>

    <Message v-if="error" severity="error" :closable="false">{{ errorMessage(error, t, te) }}</Message>

    <div class="toolbar">
      <div class="filter-scroll">
        <SelectButton v-model="filter" :options="filterOptions" option-label="label" option-value="value" :allow-empty="false" data-testid="inbox-filter" />
      </div>
      <div class="actions">
        <label v-if="archivedCount" class="archived-toggle">
          <Checkbox v-model="showArchived" binary input-id="inbox-show-archived" />
          <span>{{ t('inbox.showArchived', { n: archivedCount }) }}</span>
        </label>
        <Tag v-if="unreadCount && !showArchived" severity="warn" :value="t('inbox.unreadBadge', { n: unreadCount })" />
        <Button
          v-if="notifications.some((n) => !n.readAt) && !showArchived"
          text
          size="small"
          :label="t('notifications.markAllRead')"
          data-testid="inbox-mark-all"
          @click="markAllNotificationsRead"
        />
        <Button
          text
          size="small"
          icon="pi pi-bookmark"
          :label="t('capture.button')"
          data-testid="inbox-new-capture"
          @click="openQuickCaptureDialog"
        />
        <Button text size="small" icon="pi pi-refresh" :loading="loading" :aria-label="t('inbox.refresh')" @click="load" />
      </div>
    </div>

    <p v-if="!loading && rows.length === 0" class="empty muted">{{ showArchived ? t('inbox.emptyArchived') : t('inbox.empty') }}</p>

    <ul v-else class="list">
      <li v-for="row in rows" :key="row.key">
        <button type="button" class="row" :class="{ unread: row.unread && !showArchived }" @click="openRow(row)">
          <UserAvatar
            v-if="row.kind === 'notifications' && row.notification.actorId"
            :user-id="row.notification.actorId"
            :name="row.notification.actorName"
            :size="32"
          />
          <i v-else :class="icons[row.kind]" class="icon" aria-hidden="true" />
          <span class="body">
            <span class="title" dir="auto">{{ rowTitle(row) }}</span>
            <span v-if="rowSubtitle(row)" class="subtitle muted" dir="auto">{{ rowSubtitle(row) }}</span>
            <time :datetime="row.at" class="when muted">{{
              formatDate(row.at, locale.locale, { dateStyle: 'medium', timeStyle: 'short' })
            }}</time>
          </span>
          <Tag :value="t(`inbox.source.${row.kind}`)" class="source" />
          <span class="row-actions" role="group" :aria-label="t('inbox.rowActions')">
            <template v-if="showArchived">
              <Button
                text
                rounded
                size="small"
                icon="pi pi-replay"
                :aria-label="t('inbox.restore')"
                @click="restoreRow(row, $event)"
              />
            </template>
            <template v-else-if="row.kind === 'captures'">
              <Button
                text
                rounded
                size="small"
                icon="pi pi-trash"
                :aria-label="t('capture.delete')"
                @click="deleteCaptureRow(row, $event)"
              />
            </template>
            <template v-else>
              <Button
                text
                rounded
                size="small"
                icon="pi pi-clock"
                :aria-label="t('inbox.snoozeTomorrow')"
                :title="t('inbox.snoozeTomorrow')"
                @click="snoozeRow(row, 1, $event)"
              />
              <Button
                text
                rounded
                size="small"
                icon="pi pi-calendar"
                :aria-label="t('inbox.snoozeWeek')"
                :title="t('inbox.snoozeWeek')"
                @click="snoozeRow(row, 7, $event)"
              />
              <Button
                text
                rounded
                size="small"
                icon="pi pi-inbox"
                :aria-label="t('inbox.archive')"
                @click="archiveRow(row, $event)"
              />
            </template>
          </span>
        </button>
      </li>
    </ul>
  </section>
</template>

<style scoped>
.inbox-page {
  max-inline-size: var(--raavi-content-max);
  margin-inline: auto;
  display: grid;
  gap: var(--raavi-space-3);
}
.head h1 {
  margin: 0;
  font-size: 1.5rem;
}
.muted {
  color: var(--raavi-text-muted);
}
.toolbar {
  display: flex;
  flex-wrap: wrap;
  align-items: center;
  justify-content: space-between;
  gap: var(--raavi-space-2);
}
.actions {
  display: flex;
  align-items: center;
  flex-wrap: wrap;
  gap: var(--raavi-space-2);
}
.archived-toggle {
  display: flex;
  align-items: center;
  gap: var(--raavi-space-2);
  cursor: pointer;
  font-size: 0.9rem;
}
.list {
  list-style: none;
  margin: 0;
  padding: 0;
  display: grid;
  gap: var(--raavi-space-1);
  border: 1px solid var(--p-content-border-color);
  border-radius: var(--p-border-radius-md);
}
.row {
  all: unset;
  box-sizing: border-box;
  display: flex;
  align-items: flex-start;
  gap: var(--raavi-space-2);
  padding: var(--raavi-space-3);
  cursor: pointer;
  inline-size: 100%;
  border-block-end: 1px solid var(--p-content-border-color);
}
.row:last-child {
  border-block-end: none;
}
.row:hover,
.row:focus-visible {
  background: var(--p-content-hover-background, #f4f4f5);
}
.row:focus-visible {
  outline: 2px solid var(--p-primary-color);
}
.row.unread {
  background: color-mix(in srgb, var(--p-primary-color, #6366f1) 6%, transparent);
  font-weight: 600;
}
.body {
  flex: 1;
  display: grid;
  gap: 0.15rem;
  min-inline-size: 0;
}
.title {
  font-weight: inherit;
}
.subtitle {
  font-weight: 400;
  overflow: hidden;
  text-overflow: ellipsis;
  white-space: nowrap;
}
.when {
  font-size: 0.85rem;
  font-weight: 400;
}
.icon {
  font-size: 1.25rem;
  margin-block-start: 0.15rem;
  color: var(--p-primary-color);
}
.source {
  flex-shrink: 0;
  display: none;
}
@media (min-width: 640px) {
  .source {
    display: inline-flex;
  }
}
.row-actions {
  display: flex;
  align-items: center;
  gap: 0;
  flex-shrink: 0;
}
.empty {
  text-align: center;
  padding: var(--raavi-space-4);
}
.filter-scroll {
  max-inline-size: 100%;
  overflow-x: auto;
  -webkit-overflow-scrolling: touch;
}
@media (max-width: 640px) {
  .toolbar {
    flex-direction: column;
    align-items: stretch;
  }
  .actions {
    justify-content: flex-start;
  }
  .row {
    flex-wrap: wrap;
    align-items: flex-start;
  }
  .row .icon {
    margin-block-start: 0.1rem;
  }
  .row-actions {
    inline-size: 100%;
    justify-content: flex-end;
    padding-block-start: var(--raavi-space-2);
    margin-block-start: var(--raavi-space-1);
    border-block-start: 1px solid var(--p-content-border-color);
  }
  .subtitle {
    white-space: normal;
  }
}
</style>
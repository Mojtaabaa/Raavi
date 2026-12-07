<script setup lang="ts">
import { computed, onMounted, ref, watch } from 'vue'
import { useI18n } from 'vue-i18n'
import { useToast } from 'primevue/usetoast'
import Button from 'primevue/button'
import DataTable from 'primevue/datatable'
import Column from 'primevue/column'
import Tag from 'primevue/tag'
import Select from 'primevue/select'
import { agentOperationsApi, type AgentOperation } from '@/core/api/agent-operations'
import { errorMessage } from '@/core/api/errors'
import { formatDate } from '@/core/i18n/locales'
import { useLocaleStore } from '@/stores/locale'

const { t, te } = useI18n()
const localeStore = useLocaleStore()
const toast = useToast()
const loading = ref(true)
const items = ref<AgentOperation[]>([])
const total = ref(0)
const skip = ref(0)
const take = 50
const statusFilter = ref<string | null>('PendingApproval')

const statusOptions = computed(() => [
  { value: null, label: t('agentApprovals.filterAll') },
  { value: 'PendingApproval', label: t('agentApprovals.statusPendingApproval') },
  { value: 'Approved', label: t('agentApprovals.statusApproved') },
  { value: 'Rejected', label: t('agentApprovals.statusRejected') },
  { value: 'Expired', label: t('agentApprovals.statusExpired') },
  { value: 'Committed', label: t('agentApprovals.statusCommitted') },
  { value: 'Failed', label: t('agentApprovals.statusFailed') },
  { value: 'Cancelled', label: t('agentApprovals.statusCancelled') },
])

function statusSeverity(status: string): 'success' | 'info' | 'warn' | 'danger' | 'secondary' | 'contrast' {
  switch (status) {
    case 'PendingApproval':
    case 'Approved':
      return 'warn'
    case 'Committed':
      return 'success'
    case 'Rejected':
    case 'Failed':
      return 'danger'
    case 'Expired':
    case 'Cancelled':
      return 'secondary'
    default:
      return 'info'
  }
}

async function refresh() {
  loading.value = true
  try {
    const res = await agentOperationsApi.list(statusFilter.value ?? undefined, skip.value, take)
    items.value = res.items
    total.value = res.total
  } catch (e) {
    toast.add({ severity: 'error', summary: t('agentApprovals.loadFailed'), detail: errorMessage(e, t, te), life: 6000 })
  } finally {
    loading.value = false
  }
}

watch(statusFilter, () => {
  skip.value = 0
  void refresh()
})

function nextPage() {
  if (skip.value + take < total.value) {
    skip.value += take
    void refresh()
  }
}

function prevPage() {
  skip.value = Math.max(0, skip.value - take)
  void refresh()
}

async function approve(id: string) {
  try {
    await agentOperationsApi.approve(id)
    toast.add({ severity: 'success', summary: t('agentApprovals.approved'), life: 3000 })
    await refresh()
  } catch (e) {
    toast.add({ severity: 'error', summary: t('agentApprovals.approveFailed'), detail: errorMessage(e, t, te), life: 6000 })
  }
}

async function reject(id: string) {
  try {
    await agentOperationsApi.reject(id)
    toast.add({ severity: 'info', summary: t('agentApprovals.rejected'), life: 3000 })
    await refresh()
  } catch (e) {
    toast.add({ severity: 'error', summary: t('agentApprovals.rejectFailed'), detail: errorMessage(e, t, te), life: 6000 })
  }
}

function isPageUpdatePreview(preview: unknown): preview is { title?: { before?: string; after?: string }; bodyPlainText?: { before?: string; after?: string }; expectedRevision?: number; spaceKey?: string } {
  return typeof preview === 'object' && preview !== null && 'title' in preview && typeof (preview as { title?: unknown }).title === 'object'
}

function isMovePreview(preview: unknown): preview is { from?: { spaceKey?: string; parentTitle?: string }; to?: { spaceKey?: string; parentTitle?: string }; title?: string } {
  return typeof preview === 'object' && preview !== null && 'from' in preview && 'to' in preview
}

function isLabelPreview(preview: unknown): preview is { label?: string; title?: string; alreadyPresent?: boolean } {
  return typeof preview === 'object' && preview !== null && 'label' in preview
}

function isTaskCreatePreview(preview: unknown): preview is { spaceKey?: string; title?: string; dueDate?: string; notes?: string } {
  return typeof preview === 'object' && preview !== null && 'spaceKey' in preview && 'title' in preview && !('taskId' in preview)
}

function isTaskUpdatePreview(preview: unknown): preview is { taskId?: string; title?: { before?: string; after?: string }; expectedRevision?: number } {
  return typeof preview === 'object' && preview !== null && 'taskId' in preview && 'title' in preview && typeof (preview as { title?: unknown }).title === 'object'
}

function isTaskAssignPreview(preview: unknown): preview is { title?: string; assignees?: { before?: unknown; after?: unknown } } {
  return typeof preview === 'object' && preview !== null && 'assignees' in preview
}

function isTaskTransitionPreview(preview: unknown): preview is { title?: string; fromStatus?: string; toStatus?: string } {
  return typeof preview === 'object' && preview !== null && 'fromStatus' in preview && 'toStatus' in preview
}

function isTaskCommentPreview(preview: unknown): preview is { title?: string; commentPlainText?: string } {
  return typeof preview === 'object' && preview !== null && 'commentPlainText' in preview && 'title' in preview && !('pageTitle' in preview)
}

function isPageCommentPreview(preview: unknown): preview is { pageTitle?: string; commentPlainText?: string; spaceKey?: string } {
  return typeof preview === 'object' && preview !== null && 'commentPlainText' in preview && 'pageTitle' in preview
}

function isPageCustomFieldsPreview(preview: unknown): preview is { pageTitle?: string; spaceKey?: string; expectedRevision?: number; changes?: Record<string, { before?: unknown; after?: unknown }> } {
  return typeof preview === 'object' && preview !== null && 'changes' in preview && 'pageTitle' in preview
}

function isPageAppendPreview(preview: unknown): preview is { pageTitle?: string; spaceKey?: string; expectedRevision?: number; appendedPlainText?: string; bodyPlainText?: { before?: string; after?: string } } {
  return typeof preview === 'object' && preview !== null && 'appendedPlainText' in preview && 'pageTitle' in preview
}

function isTaskTimePreview(preview: unknown): preview is { title?: string; durationMinutes?: number; workDate?: string; description?: string } {
  return typeof preview === 'object' && preview !== null && 'durationMinutes' in preview
}

function isCalendarCreatePreview(preview: unknown): preview is { spaceKey?: string; title?: string; startDate?: string; startTime?: string; type?: string; attendeeCount?: number } {
  return typeof preview === 'object' && preview !== null && 'title' in preview && 'startDate' in preview && !('eventId' in preview)
}

function isCalendarUpdatePreview(preview: unknown): preview is { eventId?: string; title?: { before?: string; after?: string }; expectedRevision?: number } {
  return typeof preview === 'object' && preview !== null && 'eventId' in preview && 'title' in preview && typeof (preview as { title?: unknown }).title === 'object'
}

function isCalendarCancelPreview(preview: unknown): preview is { eventId?: string; title?: string; cancelMode?: string; occurrenceDate?: string } {
  return typeof preview === 'object' && preview !== null && 'eventId' in preview && 'cancelMode' in preview
}

function isRelationshipCreatePreview(preview: unknown): preview is { sourceTitle?: string; targetTitle?: string; relationshipType?: string; sourceSpaceKey?: string; targetSpaceKey?: string } {
  return typeof preview === 'object' && preview !== null && 'sourceContentId' in preview && 'targetContentId' in preview && 'relationshipType' in preview
}

function isRelationshipRemovePreview(preview: unknown): preview is { sourceTitle?: string; targetTitle?: string; relationshipType?: string; relationshipId?: string } {
  return typeof preview === 'object' && preview !== null && 'relationshipId' in preview
}

function isRelationshipCreatePreviewOnly(preview: unknown): boolean {
  return isRelationshipCreatePreview(preview) && !isRelationshipRemovePreview(preview)
}

function isGovernanceUpdatePreview(preview: unknown): preview is { title?: string; spaceKey?: string; changes?: Record<string, { before?: unknown; after?: unknown }> } {
  return typeof preview === 'object' && preview !== null && 'changes' in preview && 'title' in preview
}

function jiraTargetTitle(preview: { pageTitle?: string; taskTitle?: string }): string | undefined {
  return preview.pageTitle ?? preview.taskTitle
}

function isJiraCreatePreview(preview: unknown): preview is { action?: string; spaceKey?: string; pageTitle?: string; taskTitle?: string; projectKey?: string; issueTypeId?: string; summary?: string; description?: string; connectorName?: string } {
  return typeof preview === 'object' && preview !== null && (preview as { action?: string }).action === 'create'
}

function isJiraLinkPreview(preview: unknown): preview is { action?: string; pageTitle?: string; taskTitle?: string; issueKey?: string; summary?: string; connectorName?: string; projectKey?: string } {
  return typeof preview === 'object' && preview !== null && (preview as { action?: string }).action === 'link'
}

function isJiraUnlinkPreview(preview: unknown): preview is { action?: string; pageTitle?: string; taskTitle?: string; issueKey?: string; summary?: string; connectorName?: string } {
  return typeof preview === 'object' && preview !== null && (preview as { action?: string }).action === 'unlink'
}

function restrictionSubjects(list: unknown): string {
  if (!Array.isArray(list)) return '—'
  return list
    .map((s) => {
      if (typeof s !== 'object' || s === null) return '?'
      const row = s as { subjectType?: string; name?: string; subjectId?: string }
      const label = row.name ?? row.subjectId ?? '?'
      return `${row.subjectType ?? '?'}: ${label}`
    })
    .join(', ') || '—'
}

function isPagePublishPreview(preview: unknown): preview is { pageTitle?: string; spaceKey?: string; expectedDraftRevision?: number; changeSummary?: string | null } {
  return typeof preview === 'object' && preview !== null && 'expectedDraftRevision' in preview && 'pageTitle' in preview && !('changes' in preview) && !('before' in preview)
}

function isPageRestrictionsPreview(preview: unknown): preview is { pageTitle?: string; spaceKey?: string; before?: { view?: unknown; edit?: unknown }; after?: { view?: unknown; edit?: unknown } } {
  return typeof preview === 'object' && preview !== null && 'before' in preview && 'after' in preview && 'pageTitle' in preview
}

onMounted(refresh)
</script>

<template>
  <div class="page-stack">
    <h1>{{ t('agentApprovals.title') }}</h1>
    <p class="muted">{{ t('agentApprovals.intro') }}</p>
    <div class="toolbar">
      <Select v-model="statusFilter" :options="statusOptions" option-label="label" option-value="value" :placeholder="t('agentApprovals.filterStatus')" class="status-filter" data-testid="agent-status-filter" />
      <div class="pager">
        <Button size="small" text :disabled="skip === 0" icon="pi pi-chevron-left" :aria-label="t('agentApprovals.prevPage')" @click="prevPage" />
        <span class="muted small">{{ t('agentApprovals.pageOf', { from: total === 0 ? 0 : skip + 1, to: Math.min(skip + take, total), total }) }}</span>
        <Button size="small" text :disabled="skip + take >= total" icon="pi pi-chevron-right" :aria-label="t('agentApprovals.nextPage')" @click="nextPage" />
      </div>
    </div>
    <DataTable :value="items" :loading="loading" data-key="id" striped-rows>
      <Column field="summary" :header="t('agentApprovals.summary')" />
      <Column field="operationType" :header="t('agentApprovals.type')" />
      <Column field="clientId" :header="t('agentApprovals.client')" />
      <Column field="channel" :header="t('agentApprovals.channel')" />
      <Column :header="t('agentApprovals.requested')">
        <template #body="{ data }">{{ formatDate(data.createdAt, localeStore.locale) }}</template>
      </Column>
      <Column :header="t('agentApprovals.preview')">
        <template #body="{ data }">
          <div v-if="isPageUpdatePreview(data.preview)" class="preview-diff">
            <p v-if="data.preview.spaceKey" class="preview-meta">{{ t('agentApprovals.space') }}: {{ data.preview.spaceKey }} · {{ t('agentApprovals.revision') }} {{ data.preview.expectedRevision }}</p>
            <p v-if="data.preview.title?.before !== data.preview.title?.after">
              <strong>{{ t('agentApprovals.titleChange') }}</strong>
              {{ data.preview.title?.before }} → {{ data.preview.title?.after }}
            </p>
            <details v-if="data.preview.bodyPlainText">
              <summary>{{ t('agentApprovals.bodyChange') }}</summary>
              <p class="preview-label">{{ t('agentApprovals.before') }}</p>
              <pre class="preview-text">{{ data.preview.bodyPlainText.before }}</pre>
              <p class="preview-label">{{ t('agentApprovals.after') }}</p>
              <pre class="preview-text">{{ data.preview.bodyPlainText.after }}</pre>
            </details>
          </div>
          <div v-else-if="isMovePreview(data.preview)" class="preview-diff">
            <p><strong>{{ data.preview.title }}</strong></p>
            <p>{{ data.preview.from?.spaceKey }} / {{ data.preview.from?.parentTitle ?? t('agentApprovals.topLevel') }}</p>
            <p>→ {{ data.preview.to?.spaceKey }} / {{ data.preview.to?.parentTitle ?? t('agentApprovals.topLevel') }}</p>
          </div>
          <div v-else-if="isLabelPreview(data.preview)" class="preview-diff">
            <p>{{ data.preview.title }} · <strong>{{ data.preview.label }}</strong></p>
            <p v-if="data.preview.alreadyPresent" class="muted small">{{ t('agentApprovals.labelAlreadyPresent') }}</p>
          </div>
          <div v-else-if="isTaskCreatePreview(data.preview)" class="preview-diff">
            <p class="preview-meta">{{ t('agentApprovals.space') }}: {{ data.preview.spaceKey }}</p>
            <p><strong>{{ data.preview.title }}</strong></p>
            <p v-if="data.preview.dueDate" class="muted small">{{ t('agentApprovals.taskDue') }}: {{ data.preview.dueDate }}</p>
            <p v-if="data.preview.notes" class="preview-text">{{ data.preview.notes }}</p>
          </div>
          <div v-else-if="isTaskUpdatePreview(data.preview)" class="preview-diff">
            <p class="preview-meta">{{ t('agentApprovals.task') }} #{{ data.preview.taskId }} · {{ t('agentApprovals.revision') }} {{ data.preview.expectedRevision }}</p>
            <p v-if="data.preview.title?.before !== data.preview.title?.after">
              <strong>{{ t('agentApprovals.titleChange') }}</strong>
              {{ data.preview.title?.before }} → {{ data.preview.title?.after }}
            </p>
          </div>
          <div v-else-if="isTaskAssignPreview(data.preview)" class="preview-diff">
            <p><strong>{{ data.preview.title }}</strong></p>
            <p>{{ t('agentApprovals.taskAssignees') }}</p>
            <pre class="preview-text">{{ JSON.stringify(data.preview.assignees, null, 2) }}</pre>
          </div>
          <div v-else-if="isTaskTransitionPreview(data.preview)" class="preview-diff">
            <p><strong>{{ data.preview.title }}</strong></p>
            <p>{{ data.preview.fromStatus }} → {{ data.preview.toStatus }}</p>
          </div>
          <div v-else-if="isPageAppendPreview(data.preview)" class="preview-diff">
            <p class="preview-meta">{{ t('agentApprovals.space') }}: {{ data.preview.spaceKey }} · {{ t('agentApprovals.revision') }} {{ data.preview.expectedRevision }}</p>
            <p><strong>{{ data.preview.pageTitle }}</strong></p>
            <p class="preview-label">{{ t('agentApprovals.appendBlock') }}</p>
            <pre class="preview-text">{{ data.preview.appendedPlainText }}</pre>
            <details v-if="data.preview.bodyPlainText">
              <summary>{{ t('agentApprovals.bodyChange') }}</summary>
              <p class="preview-label">{{ t('agentApprovals.before') }}</p>
              <pre class="preview-text">{{ data.preview.bodyPlainText.before }}</pre>
              <p class="preview-label">{{ t('agentApprovals.after') }}</p>
              <pre class="preview-text">{{ data.preview.bodyPlainText.after }}</pre>
            </details>
          </div>
          <div v-else-if="isPageCommentPreview(data.preview)" class="preview-diff">
            <p v-if="data.preview.spaceKey" class="preview-meta">{{ t('agentApprovals.space') }}: {{ data.preview.spaceKey }}</p>
            <p><strong>{{ data.preview.pageTitle }}</strong></p>
            <pre class="preview-text">{{ data.preview.commentPlainText }}</pre>
          </div>
          <div v-else-if="isPageCustomFieldsPreview(data.preview)" class="preview-diff">
            <p class="preview-meta">{{ t('agentApprovals.space') }}: {{ data.preview.spaceKey }} · {{ t('agentApprovals.revision') }} {{ data.preview.expectedRevision }}</p>
            <p><strong>{{ data.preview.pageTitle }}</strong></p>
            <ul class="gov-changes">
              <li v-for="(chg, field) in data.preview.changes" :key="field">
                {{ field }}: {{ chg.before ?? '—' }} → {{ chg.after ?? '—' }}
              </li>
            </ul>
          </div>
          <div v-else-if="isTaskCommentPreview(data.preview)" class="preview-diff">
            <p><strong>{{ data.preview.title }}</strong></p>
            <pre class="preview-text">{{ data.preview.commentPlainText }}</pre>
          </div>
          <div v-else-if="isTaskTimePreview(data.preview)" class="preview-diff">
            <p><strong>{{ data.preview.title }}</strong></p>
            <p>{{ t('agentApprovals.taskTime', { minutes: data.preview.durationMinutes, date: data.preview.workDate ?? '—' }) }}</p>
            <p v-if="data.preview.description" class="preview-text">{{ data.preview.description }}</p>
          </div>
          <div v-else-if="isCalendarCreatePreview(data.preview)" class="preview-diff">
            <p v-if="data.preview.spaceKey" class="preview-meta">{{ t('agentApprovals.space') }}: {{ data.preview.spaceKey }}</p>
            <p><strong>{{ data.preview.title }}</strong></p>
            <p class="muted small">{{ data.preview.startDate }} {{ data.preview.startTime ?? '' }} · {{ data.preview.type ?? t('agentApprovals.calendarEvent') }}</p>
            <p v-if="data.preview.attendeeCount" class="muted small">{{ t('agentApprovals.calendarAttendees', { count: data.preview.attendeeCount }) }}</p>
          </div>
          <div v-else-if="isCalendarUpdatePreview(data.preview)" class="preview-diff">
            <p class="preview-meta">{{ t('agentApprovals.calendarEvent') }} #{{ data.preview.eventId }} · {{ t('agentApprovals.revision') }} {{ data.preview.expectedRevision }}</p>
            <p v-if="data.preview.title?.before !== data.preview.title?.after">
              <strong>{{ t('agentApprovals.titleChange') }}</strong>
              {{ data.preview.title?.before }} → {{ data.preview.title?.after }}
            </p>
          </div>
          <div v-else-if="isCalendarCancelPreview(data.preview)" class="preview-diff">
            <p><strong>{{ data.preview.title }}</strong></p>
            <p v-if="data.preview.cancelMode === 'occurrence'">{{ t('agentApprovals.calendarCancelOccurrence', { date: data.preview.occurrenceDate }) }}</p>
            <p v-else>{{ t('agentApprovals.calendarCancelDelete') }}</p>
          </div>
          <div v-else-if="isRelationshipCreatePreviewOnly(data.preview)" class="preview-diff">
            <p class="preview-meta">{{ data.preview.sourceSpaceKey }} → {{ data.preview.targetSpaceKey }}</p>
            <p><strong>{{ data.preview.sourceTitle }}</strong> → <strong>{{ data.preview.targetTitle }}</strong></p>
            <p class="muted small">{{ t('agentApprovals.relationshipType') }}: {{ data.preview.relationshipType }}</p>
          </div>
          <div v-else-if="isRelationshipRemovePreview(data.preview)" class="preview-diff">
            <p><strong>{{ data.preview.sourceTitle }}</strong> → {{ data.preview.targetTitle ?? '—' }}</p>
            <p class="muted small">{{ t('agentApprovals.relationshipRemove', { type: data.preview.relationshipType }) }}</p>
          </div>
          <div v-else-if="isGovernanceUpdatePreview(data.preview)" class="preview-diff">
            <p class="preview-meta">{{ t('agentApprovals.space') }}: {{ data.preview.spaceKey }}</p>
            <p><strong>{{ data.preview.title }}</strong></p>
            <ul class="gov-changes">
              <li v-for="(chg, field) in data.preview.changes" :key="field">
                {{ field }}: {{ chg.before ?? '—' }} → {{ chg.after ?? '—' }}
              </li>
            </ul>
          </div>
          <div v-else-if="isJiraCreatePreview(data.preview)" class="preview-diff">
            <p class="preview-meta">{{ t('agentApprovals.space') }}: {{ data.preview.spaceKey }} · {{ data.preview.connectorName }}</p>
            <p><strong>{{ jiraTargetTitle(data.preview) }}</strong></p>
            <p>{{ t('agentApprovals.jiraCreate', { project: data.preview.projectKey, type: data.preview.issueTypeId, summary: data.preview.summary }) }}</p>
            <p v-if="data.preview.description" class="preview-text">{{ data.preview.description }}</p>
          </div>
          <div v-else-if="isJiraLinkPreview(data.preview)" class="preview-diff">
            <p class="preview-meta">{{ data.preview.connectorName }} · {{ data.preview.projectKey }}</p>
            <p><strong>{{ jiraTargetTitle(data.preview) }}</strong> → {{ data.preview.issueKey }}</p>
            <p v-if="data.preview.summary" class="muted small">{{ data.preview.summary }}</p>
          </div>
          <div v-else-if="isJiraUnlinkPreview(data.preview)" class="preview-diff">
            <p><strong>{{ jiraTargetTitle(data.preview) }}</strong></p>
            <p>{{ t('agentApprovals.jiraUnlink', { key: data.preview.issueKey }) }}</p>
          </div>
          <div v-else-if="isPagePublishPreview(data.preview)" class="preview-diff">
            <p class="preview-meta">{{ t('agentApprovals.space') }}: {{ data.preview.spaceKey }} · {{ t('agentApprovals.revision') }} {{ data.preview.expectedDraftRevision }}</p>
            <p>{{ t('agentApprovals.pagePublish', { title: data.preview.pageTitle ?? '—', revision: data.preview.expectedDraftRevision ?? '—' }) }}</p>
            <p v-if="data.preview.changeSummary" class="preview-text">{{ t('agentApprovals.pagePublishSummary') }}: {{ data.preview.changeSummary }}</p>
          </div>
          <div v-else-if="isPageRestrictionsPreview(data.preview)" class="preview-diff">
            <p class="preview-meta">{{ t('agentApprovals.space') }}: {{ data.preview.spaceKey }}</p>
            <p><strong>{{ data.preview.pageTitle }}</strong></p>
            <p class="preview-label">{{ t('agentApprovals.pageRestrictionsView') }}</p>
            <p class="muted small">{{ t('agentApprovals.before') }}: {{ restrictionSubjects(data.preview.before?.view) }}</p>
            <p class="muted small">{{ t('agentApprovals.after') }}: {{ restrictionSubjects(data.preview.after?.view) }}</p>
            <p class="preview-label">{{ t('agentApprovals.pageRestrictionsEdit') }}</p>
            <p class="muted small">{{ t('agentApprovals.before') }}: {{ restrictionSubjects(data.preview.before?.edit) }}</p>
            <p class="muted small">{{ t('agentApprovals.after') }}: {{ restrictionSubjects(data.preview.after?.edit) }}</p>
          </div>
          <pre v-else class="preview-json">{{ JSON.stringify(data.preview, null, 2) }}</pre>
        </template>
      </Column>
      <Column :header="t('agentApprovals.expires')">
        <template #body="{ data }">{{ formatDate(data.expiresAt, localeStore.locale) }}</template>
      </Column>
      <Column :header="t('agentApprovals.status')">
        <template #body="{ data }">
          <Tag :value="t(`agentApprovals.statuses.${data.status}`, data.status)" :severity="statusSeverity(data.status)" />
          <p v-if="data.errorCode" class="muted small">{{ data.errorCode }}</p>
        </template>
      </Column>
      <Column :header="t('agentApprovals.outcome')">
        <template #body="{ data }">
          <span v-if="data.committedAt" class="muted small">{{ formatDate(data.committedAt, localeStore.locale) }}</span>
          <span v-else-if="data.rejectedAt" class="muted small">{{ formatDate(data.rejectedAt, localeStore.locale) }}</span>
        </template>
      </Column>
      <Column :header="t('agentApprovals.actions')">
        <template #body="{ data }">
          <div v-if="data.status === 'PendingApproval'" class="action-row">
            <Button size="small" :label="t('agentApprovals.approve')" @click="approve(data.id)" />
            <Button size="small" severity="secondary" :label="t('agentApprovals.reject')" @click="reject(data.id)" />
          </div>
        </template>
      </Column>
    </DataTable>
  </div>
</template>

<style scoped>
.page-stack {
  display: flex;
  flex-direction: column;
  gap: var(--raavi-space-4);
  max-inline-size: 72rem;
}
.toolbar {
  display: flex;
  flex-wrap: wrap;
  align-items: center;
  justify-content: space-between;
  gap: var(--raavi-space-3);
}
.status-filter { min-inline-size: 14rem; }
.pager { display: flex; align-items: center; gap: var(--raavi-space-2); }
.muted {
  color: var(--raavi-text-muted);
}
.small { font-size: 0.8125rem; }
.action-row {
  display: flex;
  flex-wrap: wrap;
  gap: var(--raavi-space-2);
}
.preview-json {
  margin: 0;
  max-inline-size: 28rem;
  max-block-size: 8rem;
  overflow: auto;
  font-size: 0.8125rem;
  white-space: pre-wrap;
}
.preview-diff { max-inline-size: 28rem; font-size: 0.875rem; }
.preview-meta { margin: 0 0 var(--raavi-space-2); color: var(--raavi-text-muted); }
.preview-label { margin: var(--raavi-space-2) 0 var(--raavi-space-1); font-size: 0.75rem; color: var(--raavi-text-muted); }
.preview-text { margin: 0; max-block-size: 6rem; overflow: auto; white-space: pre-wrap; font-size: 0.8125rem; }
</style>
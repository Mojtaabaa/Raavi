<script setup lang="ts">
import { useI18n } from 'vue-i18n'
import DataTable from 'primevue/datatable'
import Column from 'primevue/column'
import Button from 'primevue/button'
import Checkbox from 'primevue/checkbox'
import Tag from 'primevue/tag'
import UserAvatar from '@/app/UserAvatar.vue'
import type { Task } from '@/core/api/tasks'

defineProps<{
  loading?: boolean
  tasks: Task[]
  variant: 'inbox' | 'space'
  bulkMode?: boolean
  bulkIds?: string[]
  canToggleDone: (task: Task) => boolean
  dueLabel: (d: string | null) => string
  primaryName: (task: Task) => string | null
}>()

const emit = defineEmits<{
  rowClick: [task: Task, event: Event]
  open: [task: Task]
  toggle: [task: Task]
  handoff: [task: Task]
  moveBoard: [task: Task]
  addChild: [task: Task]
  archive: [task: Task]
  remove: [task: Task]
  toggleBulk: [id: string]
}>()

const { t } = useI18n()

function onRowClick(event: { data: Task; originalEvent: Event }) {
  const target = event.originalEvent.target
  if (target instanceof Element && target.closest('button, a, input, .p-checkbox, .p-checkbox-box, .p-button')) return
  emit('rowClick', event.data, event.originalEvent)
}
</script>

<template>
  <DataTable
    :value="tasks"
    :loading="loading"
    data-key="id"
    striped-rows
    size="small"
    row-hover
    scrollable
    scroll-height="min(52vh, 32rem)"
    paginator
    :rows="25"
    :rows-per-page-options="[15, 25, 50]"
    class="task-grid"
    data-testid="task-inbox-grid"
    @row-click="onRowClick"
  >
    <Column v-if="bulkMode" style="width: 2.5rem">
      <template #body="{ data }">
        <Checkbox
          v-if="!data.archivedAt"
          :model-value="bulkIds?.includes(data.id)"
          binary
          :aria-label="t('tasks.bulkSelect')"
          data-testid="task-bulk-pick"
          @update:model-value="emit('toggleBulk', data.id)"
          @click.stop
        />
      </template>
    </Column>
    <Column :header="t('tasks.columnDone')" style="width: 3rem" :sortable="false">
      <template #body="{ data }">
        <Checkbox
          :model-value="data.status === 'Done'"
          binary
          :disabled="!canToggleDone(data)"
          :input-id="`t-${data.id}`"
          :aria-label="t(data.status === 'Done' ? 'tasks.reopen' : 'tasks.complete', { title: data.title })"
          v-tooltip.bottom="data.status === 'Open' ? t('tasks.tipComplete') : t('tasks.tipReopen')"
          @update:model-value="emit('toggle', data)"
          @click.stop
        />
      </template>
    </Column>
    <Column field="attachmentCount" :header="t('tasks.columnAttachments')" sortable style="width: 3.25rem">
      <template #body="{ data }">
        <span v-if="data.attachmentCount > 0" class="attach-cell" v-tooltip.bottom="t('tasks.attachmentsCount', { n: data.attachmentCount })">
          <i class="pi pi-paperclip" aria-hidden="true" />
          <span class="attach-n">{{ data.attachmentCount }}</span>
        </span>
        <span v-else class="muted">—</span>
      </template>
    </Column>
    <Column field="displayNumber" :header="t('tasks.number')" sortable style="width: 7.25rem">
      <template #body="{ data }">
        <span class="task-key" dir="ltr" :title="data.displayNumber">{{ data.displayNumber }}</span>
      </template>
    </Column>
    <Column field="title" :header="t('tasks.title')" sortable>
      <template #body="{ data }">
        <button
          type="button"
          class="title title-open"
          dir="auto"
          :data-testid="variant === 'space' ? 'task-open' : 'task'"
          :aria-label="t('tasks.openTask', { title: data.title })"
          @click.stop="emit('open', data)"
        >
          {{ data.title }}
        </button>
        <p v-if="data.notes" class="notes grid-notes" dir="auto">{{ data.notes }}</p>
      </template>
    </Column>
    <Column v-if="variant === 'inbox'" field="spaceName" :header="t('tasks.space')" sortable>
      <template #body="{ data }">
        <RouterLink :to="{ name: 'space-tasks', params: { key: data.spaceKey } }" @click.stop>{{ data.spaceName }}</RouterLink>
      </template>
    </Column>
    <Column v-if="variant === 'space'" :header="t('tasks.categories.board')" sortable sort-field="categoryPath">
      <template #body="{ data }">
        <span v-if="data.categoryPath?.length" dir="auto">{{ data.categoryPath.join(' / ') }}</span>
        <span v-else class="muted">—</span>
      </template>
    </Column>
    <Column :header="t('tasks.assignee')" sortable sort-field="assigneeName">
      <template #body="{ data }">
        <span v-if="primaryName(data)" class="who">
          <UserAvatar :user-id="data.assigneeId ?? data.assignees?.[0]?.userId" :name="primaryName(data)!" :size="22" />
          {{ primaryName(data) }}
        </span>
        <span v-else class="muted">—</span>
      </template>
    </Column>
    <Column field="priority" :header="t('tasks.priority')" sortable>
      <template #body="{ data }">
        <Tag :value="t(`tasks.priority${data.priority || 'Normal'}`)" :severity="data.priority === 'Highest' || data.priority === 'High' ? 'warn' : 'secondary'" />
      </template>
    </Column>
    <Column field="dueDate" :header="t('tasks.dueDate')" sortable>
      <template #body="{ data }">
        <span v-if="data.dueDate" :class="{ overdue: data.isOverdue }">{{ dueLabel(data.dueDate) }}</span>
        <span v-else class="muted">—</span>
      </template>
    </Column>
    <Column :header="t('tasks.progressLabel')" sortable sort-field="progressPercent" style="width: 5rem">
      <template #body="{ data }">
        <span v-if="data.progressPercent != null">{{ data.progressPercent }}%</span>
        <span v-else class="muted">—</span>
      </template>
    </Column>
    <Column :header="t('tasks.status')" sortable sort-field="status">
      <template #body="{ data }">
        <Tag v-if="data.isOverdue" severity="danger" :value="t('tasks.overdue')" />
        <Tag v-else-if="data.slaBreachedAt" severity="danger" :value="t('tasks.slaBreached')" />
        <Tag v-else-if="data.status === 'Done'" severity="success" :value="t('tasks.filterDone')" />
        <Tag v-else-if="data.workflowStatus" :value="data.workflowStatus.name" severity="info" />
        <Tag v-else severity="info" :value="t('tasks.filterOpen')" />
      </template>
    </Column>
    <Column :header="t('common.actions')" style="width: 6.5rem">
      <template #body="{ data }">
        <Button v-tooltip.bottom="t('tasks.tipView')" text rounded size="small" icon="pi pi-eye" :aria-label="t('tasks.tipView')" @click.stop="emit('open', data)" />
        <Button v-tooltip.bottom="t('handoff.taskAria')" text rounded size="small" icon="pi pi-external-link" :aria-label="t('handoff.taskAria')" @click.stop="emit('handoff', data)" />
        <Button
          v-if="variant === 'space' && data.rights.canEdit"
          v-tooltip.bottom="t('tasks.tipMoveBoard')"
          text
          rounded
          size="small"
          icon="pi pi-arrow-right-arrow-left"
          :aria-label="t('tasks.moveBoard')"
          data-testid="move-task-board"
          @click.stop="emit('moveBoard', data)"
        />
        <Button
          v-if="variant === 'space' && data.rights.canEdit"
          v-tooltip.bottom="t('tasks.tipAddChild')"
          text
          rounded
          size="small"
          icon="pi pi-sitemap"
          :aria-label="t('tasks.addChild')"
          data-testid="add-child"
          @click.stop="emit('addChild', data)"
        />
        <Button
          v-if="data.rights.canEdit"
          v-tooltip.bottom="t(data.archivedAt ? 'tasks.tipRestore' : 'tasks.tipArchive')"
          text
          rounded
          size="small"
          :icon="data.archivedAt ? 'pi pi-replay' : 'pi pi-inbox'"
          :aria-label="t(data.archivedAt ? 'tasks.restore' : 'tasks.archive')"
          data-testid="archive-task"
          @click.stop="emit('archive', data)"
        />
        <Button
          v-if="data.rights.canDelete"
          v-tooltip.bottom="t('tasks.tipDelete')"
          text
          rounded
          size="small"
          severity="danger"
          icon="pi pi-trash"
          :aria-label="t('common.delete')"
          @click.stop="emit('remove', data)"
        />
      </template>
    </Column>
  </DataTable>
</template>

<style scoped>
.task-grid {
  font-size: 0.92rem;
}
.task-grid :deep(.p-datatable-tbody > tr) {
  cursor: pointer;
}
.grid-notes {
  margin: 0.2rem 0 0;
  font-size: 0.85rem;
  color: var(--raavi-text-muted);
  overflow-wrap: anywhere;
}
.title-open {
  display: inline;
  border: 0;
  padding: 0;
  margin: 0;
  background: none;
  font: inherit;
  color: inherit;
  text-align: start;
  cursor: pointer;
  overflow-wrap: anywhere;
}
.title-open:hover {
  color: var(--p-primary-color);
}
.overdue {
  color: var(--p-red-600, #dc2626);
  font-weight: 600;
}
.who {
  display: inline-flex;
  align-items: center;
  gap: 0.35rem;
}
.muted {
  color: var(--raavi-text-muted);
}
.attach-cell {
  display: inline-flex;
  align-items: center;
  gap: 0.2rem;
  color: var(--raavi-text-muted);
}
.attach-cell .pi {
  font-size: 0.85rem;
}
.attach-n {
  font-size: 0.8rem;
  font-weight: 600;
}
.task-key {
  display: inline-block;
  font-size: 0.78rem;
  font-weight: 700;
  font-variant-numeric: tabular-nums;
  letter-spacing: 0.02em;
  padding: 0.15rem 0.4rem;
  border-radius: var(--raavi-radius-sm);
  border: 1px solid var(--raavi-border);
  background: var(--raavi-hover);
  color: var(--raavi-text);
  max-inline-size: 100%;
  overflow: hidden;
  text-overflow: ellipsis;
  white-space: nowrap;
}
</style>
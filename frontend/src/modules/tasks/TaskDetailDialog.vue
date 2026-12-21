<script setup lang="ts">
import { computed, ref, watch } from 'vue'
import { useI18n } from 'vue-i18n'
import Dialog from 'primevue/dialog'
import Button from 'primevue/button'
import Tag from 'primevue/tag'
import TabView from 'primevue/tabview'
import TabPanel from 'primevue/tabpanel'
import UserAvatar from '@/app/UserAvatar.vue'
import TaskRemindersPanel from '@/modules/tasks/TaskRemindersPanel.vue'
import TaskRecurrencePanel from '@/modules/tasks/TaskRecurrencePanel.vue'
import TaskRelatedPagesPanel from '@/modules/tasks/TaskRelatedPagesPanel.vue'
import TaskLinkedJiraPanel from '@/modules/tasks/TaskLinkedJiraPanel.vue'
import TaskAttachmentsPanel from '@/modules/tasks/TaskAttachmentsPanel.vue'
import TaskCollaborationPanel from '@/modules/tasks/TaskCollaborationPanel.vue'
import TaskWorkflowPanel from '@/modules/tasks/TaskWorkflowPanel.vue'
import TaskTimePanel from '@/modules/tasks/TaskTimePanel.vue'
import { formatDate } from '@/core/i18n/locales'
import { useLocaleStore } from '@/stores/locale'
import { formatDuration } from '@/modules/tasks/duration'
import type { Task, TaskChecklist } from '@/core/api/tasks'

const props = defineProps<{
  task: Task | null
  spaceKey: string | null
  children: Task[]
  checklists: TaskChecklist[]
  detailLoading: boolean
}>()

const emit = defineEmits<{
  close: []
  edit: []
  handoff: []
  complete: [done: boolean]
  refreshed: [task: Task]
}>()

const visible = defineModel<boolean>('visible', { required: true })

const { t, te } = useI18n()
const locale = useLocaleStore()
const tab = ref(0)
const attachMounted = ref(false)
const moreMounted = ref(false)
const liveAttachmentCount = ref<number | null>(null)

watch(
  () => [visible.value, props.task?.id, tab.value] as const,
  ([open, id, idx]) => {
    if (open && id && idx === 4) attachMounted.value = true
    if (open && id && idx === 5) moreMounted.value = true
  },
)

watch(visible, (open) => {
  if (!open) {
    tab.value = 0
    attachMounted.value = false
    moreMounted.value = false
    liveAttachmentCount.value = null
  }
})

function attachmentCountDisplay(task: Task) {
  return liveAttachmentCount.value ?? task.attachmentCount
}

function attachmentTabHeader(task: Task) {
  const n = attachmentCountDisplay(task)
  if (n > 0) return t('tasks.tabAttachmentsCount', { n })
  return t('tasks.tabAttachments')
}

const headerTitle = computed(() => (props.task ? props.task.title : ''))

function dueLabel(d: string | null) {
  return d ? formatDate(`${d}T00:00:00Z`, locale.locale, { dateStyle: 'medium', timeZone: 'UTC' }) : '—'
}

function people(task: Task) {
  return task.assignees?.length
    ? task.assignees
    : task.assigneeId
      ? [{ userId: task.assigneeId, name: task.assigneeName, role: 'Responsible', isPrimary: true }]
      : []
}
</script>

<template>
  <Dialog
    v-model:visible="visible"
    modal
    class="task-detail-dialog"
    data-testid="task-detail-dialog"
    :style="{ inlineSize: 'min(44rem, 96vw)' }"
    @hide="emit('close')"
  >
    <template #header>
      <div v-if="task" class="hdr">
        <div class="hdr-identity">
          <span class="hdr-number" dir="ltr" :title="t('tasks.number')">{{ task.displayNumber }}</span>
          <h2 class="hdr-title" dir="auto">{{ headerTitle }}</h2>
        </div>
        <div class="hdr-tags">
          <Tag
            v-if="task.workflowStatus"
            :value="task.workflowStatus.name"
            :style="task.workflowStatus.color ? { background: task.workflowStatus.color, color: '#fff' } : undefined"
            severity="info"
          />
          <Tag v-if="task.isOverdue" severity="danger" :value="t('tasks.overdue')" />
          <Tag v-else-if="task.status === 'Done'" severity="success" :value="t('tasks.filterDone')" />
          <Tag v-else severity="info" :value="t('tasks.filterOpen')" />
          <Tag :value="t(`tasks.priority${task.priority || 'Normal'}`)" :severity="task.priority === 'Highest' || task.priority === 'High' ? 'warn' : 'secondary'" />
        </div>
      </div>
    </template>

    <div v-if="task" class="body">
      <ul class="kpi-strip" data-testid="task-detail-kpi">
        <li>
          <span class="n">{{ task.progressPercent ?? 0 }}%</span>
          <span class="l">{{ t('tasks.progressLabel') }}</span>
        </li>
        <li>
          <span class="n">{{ dueLabel(task.dueDate) }}</span>
          <span class="l">{{ t('tasks.dueDate') }}</span>
        </li>
        <li>
          <span class="n">{{ task.openChildCount }}/{{ task.childCount }}</span>
          <span class="l">{{ t('tasks.kpiSubtasksOpen') }}</span>
        </li>
        <li v-if="task.checklistProgressPercent != null">
          <span class="n">{{ task.checklistProgressPercent }}%</span>
          <span class="l">{{ t('tasks.kpiChecklist') }}</span>
        </li>
        <li v-if="task.actualSpentMinutes != null">
          <span class="n">{{ formatDuration(task.actualSpentMinutes, t) }}</span>
          <span class="l">{{ t('tasks.kpiTimeSpent') }}</span>
        </li>
        <li v-if="attachmentCountDisplay(task) > 0">
          <button type="button" class="kpi-link" @click="tab = 4">
            <span class="n"><i class="pi pi-paperclip" aria-hidden="true" /> {{ attachmentCountDisplay(task) }}</span>
            <span class="l">{{ t('tasks.columnAttachments') }}</span>
          </button>
        </li>
      </ul>

      <TabView v-model:active-index="tab" class="detail-tabs" data-testid="task-detail-tabs">
        <TabPanel value="overview" :header="t('tasks.tabOverview')">
          <TaskWorkflowPanel :task="task" :can-edit="task.rights.canEdit" @refreshed="(t) => emit('refreshed', t)" @fail="() => undefined" />
          <dl class="fields">
            <dt>{{ t('tasks.title') }}</dt>
            <dd dir="auto">{{ task.title }}</dd>
            <dt>{{ t('tasks.notes') }}</dt>
            <dd dir="auto" class="pre">{{ task.notes || '—' }}</dd>
            <template v-if="task.categoryPath?.length">
              <dt>{{ t('tasks.categories.board') }}</dt>
              <dd>{{ task.categoryPath.join(' / ') }}</dd>
            </template>
            <dt>{{ t('tasks.visibility.label') }}</dt>
            <dd>{{ t(`tasks.visibility.${task.visibility || 'Organizational'}`) }}</dd>
            <dt>{{ t('tasks.priority') }}</dt>
            <dd>{{ t(`tasks.priority${task.priority || 'Normal'}`) }}</dd>
            <dt v-if="task.spaceName">{{ t('tasks.space') }}</dt>
            <dd v-if="task.spaceName">{{ task.spaceName }}</dd>
            <dt>{{ t('tasks.progressLabel') }}</dt>
            <dd>{{ task.progressPercent ?? '—' }}{{ task.progressPercent != null ? '%' : '' }}</dd>
          </dl>
        </TabPanel>

        <TabPanel value="schedule" :header="t('tasks.tabSchedule')">
          <dl class="fields">
            <dt>{{ t('tasks.startDate') }}</dt>
            <dd>{{ dueLabel(task.startDate) }}</dd>
            <dt>{{ t('tasks.dueDate') }}</dt>
            <dd>{{ dueLabel(task.dueDate) }}</dd>
          </dl>
          <TaskRemindersPanel :task-id="task.id" :can-edit="false" :due-date="task.dueDate" />
          <TaskRecurrencePanel :task-id="task.id" :can-edit="false" :due-date="task.dueDate" :start-date="task.startDate" />
        </TabPanel>

        <TabPanel value="people" :header="t('tasks.tabPeople')">
          <ul v-if="people(task).length" class="people">
            <li v-for="a in people(task)" :key="`${a.userId}-${a.role}`" data-testid="task-detail-assignee">
              <UserAvatar :user-id="a.userId" :name="a.name" :size="28" />
              <span>{{ a.name }}</span>
              <Tag severity="secondary" :value="te(`tasks.role${a.role}`) ? t(`tasks.role${a.role}`) : a.role" />
            </li>
          </ul>
          <p v-else class="muted">{{ t('tasks.detailUnassigned') }}</p>
        </TabPanel>

        <TabPanel value="work" :header="t('tasks.tabWork')">
          <p v-if="detailLoading" class="muted">{{ t('common.loading') }}</p>
          <template v-else>
            <h3>{{ t('tasks.subtasks') }}</h3>
            <ul v-if="children.length" class="simple-list">
              <li v-for="c in children" :key="c.id" dir="auto">
                {{ c.title }}
                <Tag v-if="c.status === 'Done'" severity="success" :value="t('tasks.filterDone')" />
              </li>
            </ul>
            <p v-else class="muted">{{ t('tasks.noSubtasks') }}</p>
            <h3>{{ t('tasks.checklists') }}</h3>
            <div v-for="list in checklists" :key="list.id" class="checklist">
              <strong dir="auto">{{ list.title }}</strong>
              <ul>
                <li v-for="item in list.items" :key="item.id" :class="{ done: item.isDone }">
                  <i :class="item.isDone ? 'pi pi-check-circle' : 'pi pi-circle'" aria-hidden="true" />
                  <span dir="auto">{{ item.title }}</span>
                </li>
              </ul>
            </div>
            <p v-if="!checklists.length" class="muted">{{ t('tasks.noChecklists') }}</p>
          </template>
        </TabPanel>

        <TabPanel value="attachments" :header="attachmentTabHeader(task)">
          <TaskAttachmentsPanel
            v-if="attachMounted || tab === 4"
            :task-id="task.id"
            :can-edit="false"
            @refreshed="(t) => emit('refreshed', t)"
            @loaded="(n) => (liveAttachmentCount = n)"
          />
          <p v-else class="muted">{{ t('common.loading') }}</p>
        </TabPanel>

        <TabPanel value="more" :header="t('tasks.tabMore')">
          <template v-if="moreMounted || tab === 5">
            <TaskRelatedPagesPanel
              v-if="spaceKey || task.spaceKey"
              :task="task"
              :space-key="spaceKey || task.spaceKey"
              @refreshed="(t) => emit('refreshed', t)"
            />
            <TaskLinkedJiraPanel :task-id="task.id" :can-edit="false" :default-summary="task.title" />
            <TaskTimePanel :task-id="task.id" />
            <TaskCollaborationPanel :task-id="task.id" :task-title="task.title" :space-key="task.spaceKey" :can-edit="false" />
          </template>
          <p v-else class="muted">{{ t('common.loading') }}</p>
        </TabPanel>
      </TabView>
    </div>

    <template #footer>
      <div v-if="task" class="foot">
        <div class="foot-start">
          <Button type="button" text :label="t('common.close')" @click="visible = false" />
          <Button
            type="button"
            text
            icon="pi pi-external-link"
            :label="t('handoff.button')"
            :aria-label="t('handoff.taskAria')"
            @click="emit('handoff')"
          />
        </div>
        <div class="foot-end">
          <Button
            v-if="task.rights.canEdit"
            type="button"
            icon="pi pi-pencil"
            :label="t('common.edit')"
            data-testid="task-detail-edit"
            @click="emit('edit')"
          />
          <Button
            v-if="task.rights.canComplete && task.status === 'Open'"
            type="button"
            severity="success"
            icon="pi pi-check"
            :label="t('tasks.markDone')"
            data-testid="task-detail-complete"
            @click="emit('complete', true)"
          />
          <Button
            v-else-if="task.rights.canReopen && task.status === 'Done'"
            type="button"
            icon="pi pi-replay"
            :label="t('tasks.reopenShort')"
            @click="emit('complete', false)"
          />
        </div>
      </div>
    </template>
  </Dialog>
</template>

<style scoped>
.hdr {
  display: grid;
  gap: 0.5rem;
  min-inline-size: 0;
}
.hdr-identity {
  display: flex;
  flex-wrap: wrap;
  align-items: baseline;
  gap: 0.5rem 0.65rem;
}
.hdr-number {
  flex-shrink: 0;
  font-size: 0.8rem;
  font-weight: 700;
  font-variant-numeric: tabular-nums;
  letter-spacing: 0.02em;
  padding: 0.2rem 0.55rem;
  border-radius: var(--raavi-radius-sm);
  border: 1px solid var(--p-primary-200, var(--raavi-border));
  background: var(--p-primary-50, var(--raavi-hover));
  color: var(--p-primary-700, var(--raavi-text));
}
.hdr-title {
  margin: 0;
  font-size: 1.15rem;
  font-weight: 600;
  overflow-wrap: anywhere;
  flex: 1;
  min-inline-size: 8rem;
}
.hdr-tags {
  display: flex;
  flex-wrap: wrap;
  gap: 0.35rem;
}
.kpi-strip {
  list-style: none;
  margin: 0 0 var(--raavi-space-3);
  padding: 0;
  display: grid;
  gap: var(--raavi-space-2);
  grid-template-columns: repeat(auto-fill, minmax(6.5rem, 1fr));
}
.kpi-link {
  all: unset;
  display: grid;
  gap: 0.1rem;
  text-align: center;
  cursor: pointer;
  inline-size: 100%;
}
.kpi-link:hover .n {
  color: var(--p-primary-color);
}
.kpi-strip li {
  padding: var(--raavi-space-2);
  border: 1px solid var(--raavi-border);
  border-radius: var(--raavi-radius-sm);
  background: var(--raavi-hover);
  display: grid;
  gap: 0.1rem;
  text-align: center;
}
.kpi-strip .n {
  font-weight: 700;
  font-size: 0.95rem;
}
.kpi-strip .l {
  font-size: 0.72rem;
  color: var(--raavi-text-muted);
}
.detail-tabs :deep(.p-tabview-panels) {
  padding: var(--raavi-space-3) 0 0;
  max-block-size: min(50vh, 26rem);
  overflow: auto;
}
.fields {
  display: grid;
  grid-template-columns: minmax(6rem, 8rem) 1fr;
  gap: 0.35rem 1rem;
  margin: 0;
}
.fields dt {
  color: var(--raavi-text-muted);
  font-size: 0.88rem;
}
.fields dd {
  margin: 0;
  overflow-wrap: anywhere;
}
.pre {
  white-space: pre-wrap;
}
.people {
  list-style: none;
  margin: 0;
  padding: 0;
  display: grid;
  gap: var(--raavi-space-2);
}
.people li {
  display: flex;
  flex-wrap: wrap;
  align-items: center;
  gap: var(--raavi-space-2);
}
.simple-list {
  margin: 0 0 var(--raavi-space-2);
  padding-inline-start: 1.2rem;
}
.checklist {
  margin-block-end: var(--raavi-space-2);
}
.checklist ul {
  margin: 0.35rem 0 0;
  padding: 0;
  list-style: none;
  display: grid;
  gap: 0.25rem;
}
.checklist li {
  display: flex;
  gap: 0.4rem;
  align-items: flex-start;
}
.checklist li.done {
  color: var(--raavi-text-muted);
  text-decoration: line-through;
}
.muted {
  color: var(--raavi-text-muted);
}
h3 {
  margin: var(--raavi-space-2) 0 0.35rem;
  font-size: 0.95rem;
}
.foot {
  display: flex;
  flex-wrap: wrap;
  align-items: center;
  justify-content: space-between;
  gap: var(--raavi-space-2) var(--raavi-space-3);
  inline-size: 100%;
}
.foot-start,
.foot-end {
  display: flex;
  flex-wrap: wrap;
  align-items: center;
  gap: var(--raavi-space-2);
}
.foot-end {
  margin-inline-start: auto;
}
</style>
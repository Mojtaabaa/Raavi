<script setup lang="ts">
import { ref } from 'vue'
import { useI18n } from 'vue-i18n'
import TabView from 'primevue/tabview'
import TabPanel from 'primevue/tabpanel'
import Button from 'primevue/button'
import InputText from 'primevue/inputtext'
import Textarea from 'primevue/textarea'
import Select from 'primevue/select'
import Checkbox from 'primevue/checkbox'
import Tag from 'primevue/tag'
import CalendarDateInput from '@/app/CalendarDateInput.vue'
import PrincipalPicker from '@/modules/wiki/components/PrincipalPicker.vue'
import TaskCategoryPicker from '@/modules/tasks/TaskCategoryPicker.vue'
import TaskRemindersPanel from '@/modules/tasks/TaskRemindersPanel.vue'
import TaskRecurrencePanel from '@/modules/tasks/TaskRecurrencePanel.vue'
import TaskRelatedPagesPanel from '@/modules/tasks/TaskRelatedPagesPanel.vue'
import TaskLinkedJiraPanel from '@/modules/tasks/TaskLinkedJiraPanel.vue'
import TaskAllocationEditor from '@/modules/tasks/TaskAllocationEditor.vue'
import TaskTimePanel from '@/modules/tasks/TaskTimePanel.vue'
import TaskAttachmentsPanel from '@/modules/tasks/TaskAttachmentsPanel.vue'
import TaskCollaborationPanel from '@/modules/tasks/TaskCollaborationPanel.vue'
import TaskWorkflowPanel from '@/modules/tasks/TaskWorkflowPanel.vue'
import type {
  Task,
  TaskAssigneeRole,
  TaskCategoryAssignmentPreview,
  TaskChecklist,
  TaskPriority,
  TaskVisibility,
} from '@/core/api/tasks'
import type { TaskWizardForm } from '@/modules/tasks/TaskCreateWizard.vue'

const form = defineModel<TaskWizardForm & { progressPercent: string; originalEstimateMinutes: string; remainingEstimateMinutes: string; parentTaskId: string | null }>({
  required: true,
})

const props = defineProps<{
  task: Task
  spaceKey: string | null
  categoryPreview: TaskCategoryAssignmentPreview | null
  categoryPreviewLoading: boolean
  priorities: { value: TaskPriority; label: string }[]
  visibilityOptions: { value: TaskVisibility; label: string }[]
  roleOptions: { value: TaskAssigneeRole; label: string }[]
  children: Task[]
  checklists: TaskChecklist[]
  detailLoading: boolean
}>()

const newChildTitle = defineModel<string>('newChildTitle', { required: true })
const newChecklistTitle = defineModel<string>('newChecklistTitle', { required: true })
const newItemTitle = defineModel<Record<string, string>>('newItemTitle', { required: true })

const emit = defineEmits<{
  pickAssignee: [payload: { userId: string; name: string }]
  setAssigneeRole: [userId: string, role: TaskAssigneeRole]
  dropAssignee: [userId: string]
  promote: []
  addChild: []
  addChecklist: []
  addItem: [checklistId: string]
  toggleItem: [itemId: string, done: boolean]
  toggleRequired: [itemId: string, required: boolean]
  removeItem: [itemId: string]
  refreshed: [task: Task]
  fail: [unknown]
}>()

const { t } = useI18n()
const tab = ref(0)
</script>

<template>
  <TabView v-model:active-index="tab" class="edit-tabs" data-testid="task-edit-tabs">
    <TabPanel value="overview" :header="t('tasks.tabOverview')">
      <TaskWorkflowPanel :task="task" :can-edit="task.rights.canEdit" @refreshed="(t) => emit('refreshed', t)" @fail="(e) => emit('fail', e)" />
      <div class="grid">
        <label for="tab-title">{{ t('tasks.title') }}</label>
        <InputText id="tab-title" v-model="form.title" maxlength="300" required data-testid="task-title" />
        <label for="tab-notes">{{ t('tasks.notes') }}</label>
        <Textarea id="tab-notes" v-model="form.notes" rows="3" maxlength="4000" auto-resize />
        <template v-if="spaceKey">
          <label for="tab-category">{{ t('tasks.categories.board') }}</label>
          <TaskCategoryPicker v-model="form.primaryCategoryId" input-id="tab-category" />
          <p v-if="categoryPreviewLoading" class="muted">{{ t('common.loading') }}</p>
          <p v-else-if="categoryPreview" class="muted">{{ categoryPreview.categoryPath.join(' / ') }}</p>
        </template>
        <label for="tab-visibility">{{ t('tasks.visibility.label') }}</label>
        <Select id="tab-visibility" v-model="form.visibility" :options="visibilityOptions" option-label="label" option-value="value" />
        <label for="tab-priority">{{ t('tasks.priority') }}</label>
        <Select id="tab-priority" v-model="form.priority" :options="priorities" option-label="label" option-value="value" />
        <label for="tab-progress">{{ t('tasks.progressLabel') }}</label>
        <InputText id="tab-progress" v-model="form.progressPercent" inputmode="numeric" maxlength="3" />
        <label for="tab-est">{{ t('tasks.originalEstimate') }}</label>
        <InputText id="tab-est" v-model="form.originalEstimateMinutes" inputmode="numeric" />
        <label for="tab-rem-est">{{ t('tasks.remainingEstimate') }}</label>
        <InputText id="tab-rem-est" v-model="form.remainingEstimateMinutes" inputmode="numeric" />
      </div>
    </TabPanel>

    <TabPanel value="schedule" :header="t('tasks.tabSchedule')">
      <label for="tab-start">{{ t('tasks.startDate') }}</label>
      <CalendarDateInput id="tab-start" v-model="form.startDate" />
      <label for="tab-due">{{ t('tasks.dueDate') }}</label>
      <CalendarDateInput id="tab-due" v-model="form.dueDate" />
      <TaskRemindersPanel :task-id="task.id" :can-edit="task.rights.canEdit" :due-date="form.dueDate || null" />
      <TaskRecurrencePanel
        :task-id="task.id"
        :can-edit="task.rights.canEdit"
        :due-date="form.dueDate || null"
        :start-date="form.startDate || null"
      />
    </TabPanel>

    <TabPanel value="people" :header="t('tasks.tabPeople')">
      <ul v-if="form.assignees.length" class="assignees">
        <li v-for="a in form.assignees" :key="a.userId" data-testid="task-assignee-row">
          <span>{{ a.name }}</span>
          <Select
            :model-value="a.role"
            :options="roleOptions"
            option-label="label"
            option-value="value"
            @update:model-value="(v: TaskAssigneeRole) => emit('setAssigneeRole', a.userId, v)"
          />
          <Button text size="small" type="button" :label="t('tasks.unassign')" data-testid="task-unassign" @click="emit('dropAssignee', a.userId)" />
        </li>
      </ul>
      <PrincipalPicker input-id="tab-assignee" users-only @pick="(p) => emit('pickAssignee', { userId: p.subjectId!, name: p.name })" />
    </TabPanel>

    <TabPanel value="work" :header="t('tasks.tabWork')">
      <label class="chk">
        <Checkbox v-model="form.blockCompleteWhenOpenChildren" binary />
        {{ t('tasks.blockCompleteChildren') }}
      </label>
      <label class="chk">
        <Checkbox v-model="form.blockCompleteWhenMandatoryIncomplete" binary />
        {{ t('tasks.blockCompleteMandatory') }}
      </label>
      <h3>{{ t('tasks.subtasks') }}</h3>
      <p v-if="form.parentTaskId" class="muted">
        {{ t('tasks.isSubtask') }}
        <Button text size="small" type="button" :label="t('tasks.promote')" @click="emit('promote')" />
      </p>
      <ul class="assignees">
        <li v-for="c in children" :key="c.id">{{ c.title }} <Tag v-if="c.status === 'Done'" :value="t('tasks.filterDone')" /></li>
      </ul>
      <div class="row">
        <InputText v-model="newChildTitle" :placeholder="t('tasks.childTitle')" />
        <Button type="button" :label="t('tasks.addChild')" :disabled="!newChildTitle.trim()" @click="emit('addChild')" />
      </div>
      <h3>{{ t('tasks.checklists') }}</h3>
      <p v-if="detailLoading" class="muted">{{ t('common.loading') }}</p>
      <div v-for="list in checklists" :key="list.id" class="checklist">
        <strong dir="auto">{{ list.title }}</strong>
        <ul>
          <li v-for="item in list.items" :key="item.id" class="item">
            <Checkbox :model-value="item.isDone" binary @update:model-value="(v: boolean) => emit('toggleItem', item.id, v)" />
            <span dir="auto">{{ item.title }}</span>
            <Button text size="small" type="button" severity="danger" :label="t('common.delete')" @click="emit('removeItem', item.id)" />
          </li>
        </ul>
        <div class="row">
          <InputText v-model="newItemTitle[list.id]" :placeholder="t('tasks.itemTitle')" />
          <Button type="button" :label="t('tasks.addItem')" @click="emit('addItem', list.id)" />
        </div>
      </div>
      <div class="row">
        <InputText v-model="newChecklistTitle" :placeholder="t('tasks.checklistTitle')" />
        <Button type="button" :label="t('tasks.addChecklist')" @click="emit('addChecklist')" />
      </div>
    </TabPanel>

    <TabPanel
      value="attachments"
      :header="task.attachmentCount > 0 ? t('tasks.tabAttachmentsCount', { n: task.attachmentCount }) : t('tasks.tabAttachments')"
    >
      <TaskAttachmentsPanel :task-id="task.id" :can-edit="task.rights.canEdit" @refreshed="(t) => emit('refreshed', t)" />
    </TabPanel>

    <TabPanel value="more" :header="t('tasks.tabMore')">
      <TaskRelatedPagesPanel
        v-if="spaceKey"
        :task="task"
        :space-key="spaceKey"
        @refreshed="(t) => emit('refreshed', t)"
      />
      <TaskLinkedJiraPanel :task-id="task.id" :can-edit="task.rights.canEdit" :default-summary="form.title" />
      <TaskAllocationEditor
        :task="task"
        :assignees="form.assignees"
        @saved="(t) => emit('refreshed', t)"
        @fail="(e) => emit('fail', e)"
      />
      <TaskTimePanel :task-id="task.id" />
      <TaskCollaborationPanel
        :task-id="task.id"
        :task-title="task.title"
        :space-key="task.spaceKey"
        :can-edit="task.rights.canEdit"
      />
    </TabPanel>
  </TabView>
</template>

<style scoped>
.edit-tabs :deep(.p-tabview-panels) { padding: var(--raavi-space-3) 0 0; max-block-size: min(55vh, 28rem); overflow: auto; }
.grid { display: grid; gap: var(--raavi-space-2); }
.assignees { list-style: none; margin: 0; padding: 0; display: grid; gap: 0.35rem; }
.chk { display: flex; gap: var(--raavi-space-1); align-items: center; margin-block: 0.25rem; }
.row { display: flex; gap: var(--raavi-space-2); flex-wrap: wrap; align-items: center; margin-block: 0.5rem; }
.muted { color: var(--raavi-text-muted); font-size: 0.9rem; }
h3 { margin: var(--raavi-space-2) 0 0.35rem; font-size: 1rem; }
</style>
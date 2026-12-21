<script setup lang="ts">
import { computed, ref } from 'vue'
import { useI18n } from 'vue-i18n'
import Button from 'primevue/button'
import InputText from 'primevue/inputtext'
import Textarea from 'primevue/textarea'
import Select from 'primevue/select'
import Checkbox from 'primevue/checkbox'
import CalendarDateInput from '@/app/CalendarDateInput.vue'
import PrincipalPicker from '@/modules/wiki/components/PrincipalPicker.vue'
import TaskCategoryPicker from '@/modules/tasks/TaskCategoryPicker.vue'
import type { TaskAssigneeRole, TaskCategoryAssignmentPreview, TaskPriority, TaskVisibility } from '@/core/api/tasks'

export type TaskWizardForm = {
  title: string
  notes: string
  dueDate: string
  startDate: string
  priority: TaskPriority
  primaryCategoryId: string | null
  visibility: TaskVisibility
  assignees: { userId: string; name: string; role: TaskAssigneeRole; isPrimary: boolean }[]
  blockCompleteWhenOpenChildren: boolean
  blockCompleteWhenMandatoryIncomplete: boolean
}

const form = defineModel<TaskWizardForm>({ required: true })

const props = defineProps<{
  spaceKey: string | null
  categoryPreview: TaskCategoryAssignmentPreview | null
  categoryPreviewLoading: boolean
  priorities: { value: TaskPriority; label: string }[]
  visibilityOptions: { value: TaskVisibility; label: string }[]
  roleOptions: { value: TaskAssigneeRole; label: string }[]
  saving: boolean
}>()

const emit = defineEmits<{
  submit: []
  pickAssignee: [payload: { userId: string; name: string }]
  setAssigneeRole: [userId: string, role: TaskAssigneeRole]
  dropAssignee: [userId: string]
}>()

const { t } = useI18n()
const step = ref(0)
const steps = computed(() => [
  t('tasks.wizardStepBasics'),
  t('tasks.wizardStepSchedule'),
  t('tasks.wizardStepPeople'),
  t('tasks.wizardStepReview'),
])

const canNext = computed(() => {
  if (step.value === 0) return form.value.title.trim().length > 0
  return true
})

function next() {
  if (step.value < steps.value.length - 1 && canNext.value) step.value += 1
}

function back() {
  if (step.value > 0) step.value -= 1
}
</script>

<template>
  <div class="wizard" data-testid="task-create-wizard">
    <ol class="steps" :aria-label="t('tasks.wizardStepsAria')">
      <li v-for="(label, i) in steps" :key="label" :class="{ on: i === step, done: i < step }">
        <span class="num">{{ i + 1 }}</span>
        <span class="lbl">{{ label }}</span>
      </li>
    </ol>

    <div v-show="step === 0" class="pane">
      <label for="wiz-title">{{ t('tasks.title') }}</label>
      <InputText id="wiz-title" v-model="form.title" maxlength="300" required data-testid="task-title" />
      <template v-if="spaceKey">
        <label for="wiz-category">{{ t('tasks.categories.label') }}</label>
        <TaskCategoryPicker v-model="form.primaryCategoryId" input-id="wiz-category" />
        <p v-if="categoryPreviewLoading" class="muted" role="status">{{ t('common.loading') }}</p>
        <p v-else-if="categoryPreview" class="muted">{{ categoryPreview.categoryPath.join(' / ') }}</p>
      </template>
      <label for="wiz-visibility">{{ t('tasks.visibility.label') }}</label>
      <Select id="wiz-visibility" v-model="form.visibility" :options="visibilityOptions" option-label="label" option-value="value" />
      <label for="wiz-priority">{{ t('tasks.priority') }}</label>
      <Select id="wiz-priority" v-model="form.priority" :options="priorities" option-label="label" option-value="value" />
    </div>

    <div v-show="step === 1" class="pane">
      <label for="wiz-start">{{ t('tasks.startDate') }}</label>
      <CalendarDateInput id="wiz-start" v-model="form.startDate" />
      <label for="wiz-due">{{ t('tasks.dueDate') }}</label>
      <CalendarDateInput id="wiz-due" v-model="form.dueDate" />
      <p class="muted">{{ t('tasks.wizardScheduleHint') }}</p>
    </div>

    <div v-show="step === 2" class="pane">
      <label>{{ t('tasks.assignees') }}</label>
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
          <Button text size="small" type="button" :label="t('tasks.unassign')" @click="emit('dropAssignee', a.userId)" />
        </li>
      </ul>
      <PrincipalPicker input-id="wiz-assignee" users-only @pick="(p) => emit('pickAssignee', { userId: p.subjectId!, name: p.name })" />
      <label class="chk">
        <Checkbox v-model="form.blockCompleteWhenOpenChildren" binary />
        {{ t('tasks.blockCompleteChildren') }}
      </label>
    </div>

    <div v-show="step === 3" class="pane review">
      <p><strong>{{ form.title }}</strong></p>
      <p v-if="form.dueDate" class="muted">{{ t('tasks.due', { date: form.dueDate }) }}</p>
      <p v-if="form.assignees.length" class="muted">
        {{ form.assignees.map((a) => a.name).join(', ') }}
      </p>
      <p v-if="form.notes" dir="auto">{{ form.notes }}</p>
      <label for="wiz-notes">{{ t('tasks.notes') }}</label>
      <Textarea id="wiz-notes" v-model="form.notes" rows="3" maxlength="4000" auto-resize />
    </div>

    <div class="nav">
      <Button v-if="step > 0" type="button" text :label="t('tasks.wizardBack')" @click="back" />
      <Button v-if="step < steps.length - 1" type="button" :label="t('tasks.wizardNext')" :disabled="!canNext" data-testid="wizard-next" @click="next" />
      <Button
        v-else
        type="button"
        :label="t('tasks.wizardCreate')"
        :loading="saving"
        :disabled="!form.title.trim() || saving"
        data-testid="save-task"
        @click="emit('submit')"
      />
    </div>
  </div>
</template>

<style scoped>
.wizard { display: grid; gap: var(--raavi-space-3); }
.steps { list-style: none; margin: 0; padding: 0; display: flex; flex-wrap: wrap; gap: var(--raavi-space-2); }
.steps li { display: flex; align-items: center; gap: 0.35rem; font-size: 0.85rem; color: var(--raavi-text-muted); }
.steps li.on { color: var(--raavi-text); font-weight: 600; }
.steps .num {
  inline-size: 1.5rem; block-size: 1.5rem; border-radius: 50%;
  display: inline-flex; align-items: center; justify-content: center;
  border: 1px solid var(--raavi-border); font-size: 0.75rem;
}
.steps li.on .num { background: var(--raavi-primary); color: var(--raavi-primary-contrast); border-color: transparent; }
.pane { display: grid; gap: var(--raavi-space-2); }
.assignees { list-style: none; margin: 0; padding: 0; display: grid; gap: 0.35rem; }
.chk { display: inline-flex; gap: var(--raavi-space-1); align-items: center; }
.muted { margin: 0; color: var(--raavi-text-muted); font-size: 0.9rem; }
.nav { display: flex; gap: var(--raavi-space-2); justify-content: flex-end; flex-wrap: wrap; }
</style>
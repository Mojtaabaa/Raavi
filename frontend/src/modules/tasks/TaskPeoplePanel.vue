<script setup lang="ts">
import { computed, ref, watch } from 'vue'
import { useI18n } from 'vue-i18n'
import { useToast } from 'primevue/usetoast'
import Button from 'primevue/button'
import Tag from 'primevue/tag'
import Select from 'primevue/select'
import UserAvatar from '@/app/UserAvatar.vue'
import PrincipalPicker from '@/modules/wiki/components/PrincipalPicker.vue'
import { tasksApi, type Task, type TaskAssigneeRole } from '@/core/api/tasks'
import { taskUpdateBody } from '@/modules/tasks/taskUpdateBody'
import { errorMessage } from '@/core/api/errors'

const props = defineProps<{ task: Task }>()
const emit = defineEmits<{ refreshed: [Task] }>()

const { t, te } = useI18n()
const toast = useToast()
const busy = ref(false)
const local = ref<{ userId: string; name: string; role: TaskAssigneeRole; isPrimary: boolean }[]>([])

function syncFromTask() {
  const src = props.task.assignees?.length
    ? props.task.assignees
    : props.task.assigneeId
      ? [{ userId: props.task.assigneeId, name: props.task.assigneeName ?? props.task.assigneeId, role: 'Responsible' as const, isPrimary: true }]
      : []
  local.value = src.map((a) => ({
    userId: a.userId,
    name: a.name ?? a.userId,
    role: a.role as TaskAssigneeRole,
    isPrimary: a.isPrimary,
  }))
}

syncFromTask()
watch(() => [props.task.id, props.task.revision] as const, syncFromTask)

const canEdit = computed(() => props.task.rights.canEdit)
const roleOptions = computed(() =>
  (['Responsible', 'Contributor', 'Observer'] as const).map((r) => ({
    value: r,
    label: te(`tasks.role${r}`) ? t(`tasks.role${r}`) : r,
  })),
)

const fail = (e: unknown) => toast.add({ severity: 'error', summary: errorMessage(e, t, te), life: 6000 })

async function persist() {
  const responsibles = local.value.filter((a) => a.role === 'Responsible')
  if (responsibles.length > 1) {
    toast.add({ severity: 'warn', summary: t('tasks.oneResponsible'), life: 5000 })
    return
  }
  busy.value = true
  try {
    const assignees = local.value.map((a) => ({
      userId: a.userId,
      name: a.name,
      role: a.role,
      isPrimary: a.role === 'Responsible',
    }))
    const updated = await tasksApi.update(props.task, taskUpdateBody(props.task, assignees))
    emit('refreshed', updated)
    syncFromTask()
    toast.add({ severity: 'success', summary: t('tasks.assigneesSaved'), life: 3000 })
  } catch (e) {
    fail(e)
  } finally {
    busy.value = false
  }
}

function onPick(p: { subjectId: string | null; name: string }) {
  if (!p.subjectId || local.value.some((a) => a.userId === p.subjectId)) return
  const needsResponsible = !local.value.some((a) => a.role === 'Responsible')
  local.value.push({
    userId: p.subjectId,
    name: p.name,
    role: needsResponsible ? 'Responsible' : 'Contributor',
    isPrimary: needsResponsible,
  })
}

function remove(userId: string) {
  local.value = local.value.filter((a) => a.userId !== userId)
}

function setRole(userId: string, role: TaskAssigneeRole) {
  local.value = local.value.map((a) =>
    a.userId === userId ? { ...a, role, isPrimary: role === 'Responsible' } : a,
  )
}
</script>

<template>
  <section class="people" data-testid="task-people-panel">
    <p v-if="!local.length && !canEdit" class="muted">{{ t('tasks.detailUnassigned') }}</p>
    <ul v-if="local.length" class="list">
      <li v-for="a in local" :key="a.userId" data-testid="task-detail-assignee">
        <UserAvatar :user-id="a.userId" :name="a.name" :size="28" />
        <span>{{ a.name }}</span>
        <Select
          v-if="canEdit"
          :model-value="a.role"
          :options="roleOptions"
          option-label="label"
          option-value="value"
          @update:model-value="(v: TaskAssigneeRole) => setRole(a.userId, v)"
        />
        <Tag v-else severity="secondary" :value="te(`tasks.role${a.role}`) ? t(`tasks.role${a.role}`) : a.role" />
        <Button
          v-if="canEdit"
          type="button"
          text
          size="small"
          :label="t('tasks.unassign')"
          data-testid="task-unassign"
          @click="remove(a.userId)"
        />
      </li>
    </ul>
    <div v-if="canEdit" class="assign">
      <PrincipalPicker input-id="task-detail-assignee" users-only data-testid="task-detail-assign-picker" @pick="onPick" />
      <Button type="button" size="small" icon="pi pi-check" :label="t('tasks.saveAssignees')" :loading="busy" data-testid="task-save-assignees" @click="persist" />
    </div>
  </section>
</template>

<style scoped>
.people {
  display: grid;
  gap: var(--raavi-space-3);
}
.list {
  list-style: none;
  margin: 0;
  padding: 0;
  display: grid;
  gap: var(--raavi-space-2);
}
.list li {
  display: flex;
  flex-wrap: wrap;
  align-items: center;
  gap: var(--raavi-space-2);
}
.assign {
  display: grid;
  gap: var(--raavi-space-2);
}
.muted {
  color: var(--raavi-text-muted);
  margin: 0;
}
</style>
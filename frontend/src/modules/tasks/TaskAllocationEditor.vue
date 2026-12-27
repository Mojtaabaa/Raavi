<script setup lang="ts">
import { computed, ref, watch } from 'vue'
import { useI18n } from 'vue-i18n'
import InputText from 'primevue/inputtext'
import Button from 'primevue/button'
import { tasksApi, type Task, type TaskAssigneeRole, type TaskEstimateAllocation } from '@/core/api/tasks'
import { formatDuration } from '@/modules/tasks/duration'

const props = defineProps<{
  task: Task
  assignees: { userId: string; name: string; role: TaskAssigneeRole | string }[]
}>()

const emit = defineEmits<{ saved: [Task]; fail: [unknown] }>()

const { t } = useI18n()
const rows = ref<Record<string, string>>({})
const loading = ref(false)
const saving = ref(false)

const original = computed(() => props.task.originalEstimateMinutes ?? null)

const allocatable = computed(() =>
  props.assignees.filter((a) => a.role !== 'Observer').map((a) => ({ ...a, minutes: rows.value[a.userId] ?? '' })),
)

const sumMinutes = computed(() =>
  allocatable.value.reduce((n, a) => {
    const v = Number.parseInt(a.minutes, 10)
    return n + (Number.isFinite(v) && v > 0 ? v : 0)
  }, 0),
)

const sumOk = computed(() => original.value == null || sumMinutes.value <= original.value)

async function load() {
  loading.value = true
  try {
    const list = await tasksApi.allocations(props.task.id)
    const next: Record<string, string> = {}
    for (const a of list) {
      if (a.allocatedMinutes > 0) next[a.userId] = String(a.allocatedMinutes)
    }
    rows.value = next
  } catch (e) {
    emit('fail', e)
  } finally {
    loading.value = false
  }
}

watch(() => props.task.id, load, { immediate: true })

async function save() {
  if (!sumOk.value) return
  saving.value = true
  try {
    const body = allocatable.value.map((a) => ({
      userId: a.userId,
      allocatedMinutes: Number.parseInt(rows.value[a.userId] ?? '0', 10) || 0,
    }))
    await tasksApi.replaceAllocations(props.task, body)
    const fresh = await tasksApi.one(props.task.id)
    emit('saved', fresh)
  } catch (e) {
    emit('fail', e)
  } finally {
    saving.value = false
  }
}
</script>

<template>
  <section class="alloc" data-testid="task-allocations">
    <h3>{{ t('tasks.allocationTitle') }}</h3>
    <p class="muted">{{ t('tasks.allocationHint') }}</p>
    <p v-if="original != null" class="muted" data-testid="allocation-sum">
      {{ t('tasks.allocationSum', { sum: formatDuration(sumMinutes, t), total: formatDuration(original, t) }) }}
    </p>
    <p v-else class="muted">{{ t('tasks.allocationNeedsEstimate') }}</p>
    <ul v-if="allocatable.length" class="list">
      <li v-for="a in allocatable" :key="a.userId">
        <span class="who">{{ a.name }}</span>
        <InputText
          v-model="rows[a.userId]"
          inputmode="numeric"
          :placeholder="t('tasks.minutesHint')"
          :disabled="original == null"
          :data-testid="`allocation-${a.userId}`"
        />
      </li>
    </ul>
    <p v-else class="muted">{{ t('tasks.allocationNoAssignees') }}</p>
    <Button
      type="button"
      size="small"
      :label="t('tasks.allocationSave')"
      :disabled="!sumOk || saving || original == null"
      :loading="saving"
      data-testid="save-allocations"
      @click="save"
    />
  </section>
</template>

<style scoped>
.alloc {
  display: grid;
  gap: var(--raavi-space-2);
  border-block-start: 1px solid var(--raavi-border);
  padding-block-start: var(--raavi-space-2);
}
h3 {
  margin: 0;
  font-size: 1rem;
}
.muted {
  color: var(--raavi-text-muted);
  margin: 0;
  font-size: 0.9rem;
}
.list {
  list-style: none;
  margin: 0;
  padding: 0;
  display: grid;
  gap: var(--raavi-space-1);
}
.list li {
  display: grid;
  grid-template-columns: 1fr minmax(5rem, 8rem);
  gap: var(--raavi-space-2);
  align-items: center;
}
.who {
  overflow-wrap: anywhere;
}
</style>
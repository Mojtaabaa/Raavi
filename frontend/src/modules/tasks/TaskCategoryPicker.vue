<script setup lang="ts">
import { computed, onMounted, ref, watch } from 'vue'
import { useI18n } from 'vue-i18n'
import Select from 'primevue/select'
import { errorMessage } from '@/core/api/errors'
import { flattenTaskCategoryOptions, taskCategoriesApi, type TaskCategoryTreeNode } from '@/core/api/tasks'

const props = defineProps<{
  modelValue: string | null
  inputId?: string
}>()
const emit = defineEmits<{ 'update:modelValue': [value: string | null] }>()

const { t, te } = useI18n()
const loading = ref(false)
const tree = ref<TaskCategoryTreeNode[]>([])
const loadError = ref('')

const options = computed(() => [
  { value: null as string | null, label: t('tasks.categories.none'), disabled: false },
  ...flattenTaskCategoryOptions(tree.value),
])

async function load() {
  loading.value = true
  loadError.value = ''
  try {
    tree.value = await taskCategoriesApi.tree(false)
  } catch (e) {
    loadError.value = errorMessage(e, t, te)
    tree.value = []
  } finally {
    loading.value = false
  }
}

onMounted(() => void load())
watch(
  () => props.modelValue,
  () => {
    if (props.modelValue && !options.value.some((o) => o.value === props.modelValue)) void load()
  },
)
</script>

<template>
  <Select
    :input-id="inputId"
    :model-value="modelValue"
    :options="options"
    option-label="label"
    option-value="value"
    option-disabled="disabled"
    :loading="loading"
    :placeholder="t('tasks.categories.placeholder')"
    show-clear
    data-testid="task-category-select"
    @update:model-value="(v: string | null) => emit('update:modelValue', v || null)"
  />
  <p v-if="loadError" class="muted" role="alert">{{ loadError }}</p>
</template>
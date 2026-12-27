<script setup lang="ts">
import { computed, onMounted, ref, watch } from 'vue'
import { useI18n } from 'vue-i18n'
import { useToast } from 'primevue/usetoast'
import Button from 'primevue/button'
import Select from 'primevue/select'
import AutoComplete from 'primevue/autocomplete'
import Tag from 'primevue/tag'
import { RouterLink } from 'vue-router'
import { wikiApi, type ContentListItem } from '@/core/api/wiki'
import { tasksApi, type Task, type TaskContentLink } from '@/core/api/tasks'
import { errorMessage } from '@/core/api/errors'

const props = defineProps<{ task: Task; spaceKey: string }>()
const emit = defineEmits<{ refreshed: [task: Task] }>()

const { t, te } = useI18n()
const toast = useToast()

const links = ref<TaskContentLink[]>([])
const loading = ref(true)
const saving = ref(false)
const targetSuggestions = ref<ContentListItem[]>([])
const selectedTarget = ref<ContentListItem | null>(null)

const types = ['RelatedTo', 'References', 'DependsOn', 'Documents', 'Implements', 'Supersedes']
const relationshipType = ref('RelatedTo')
const typeOptions = computed(() =>
  types.map((value) => ({
    value,
    label: te(`wiki.relationships.types.${value}`) ? t(`wiki.relationships.types.${value}`) : value,
  })),
)

const canEdit = computed(() => props.task.rights.canEdit)

function labelType(v: string) {
  const key = `wiki.relationships.types.${v}`
  return te(key) ? t(key) : v
}

async function load() {
  loading.value = true
  try {
    links.value = await tasksApi.contentLinks(props.task.id)
  } catch (e) {
    toast.add({ severity: 'error', summary: errorMessage(e, t, te), life: 5000 })
    links.value = []
  } finally {
    loading.value = false
  }
}

watch(() => props.task.id, load)
onMounted(load)

async function suggest(e: { query: string }) {
  const q = e.query.trim()
  if (q.length < 2) {
    targetSuggestions.value = []
    return
  }
  try {
    const found = await wikiApi.quickFind(q)
    const exclude = new Set(links.value.map((l) => l.contentId))
    targetSuggestions.value = found.content.filter((c) => c.spaceKey === props.spaceKey && !exclude.has(c.id))
  } catch {
    targetSuggestions.value = []
  }
}

async function add() {
  if (!selectedTarget.value) return
  saving.value = true
  try {
    await tasksApi.addContentLink(props.task.id, { contentId: selectedTarget.value.id, relationshipType: relationshipType.value })
    selectedTarget.value = null
    await load()
    toast.add({ severity: 'success', summary: t('tasks.relatedPages.added'), life: 2500 })
  } catch (e) {
    toast.add({ severity: 'error', summary: errorMessage(e, t, te), life: 6000 })
  } finally {
    saving.value = false
  }
}

async function makePrimary(link: TaskContentLink) {
  if (link.isPrimary) return
  try {
    const task = await tasksApi.makeContentLinkPrimary(props.task, link.id)
    emit('refreshed', task)
    await load()
  } catch (e) {
    toast.add({ severity: 'error', summary: errorMessage(e, t, te), life: 6000 })
  }
}

async function removeLink(link: TaskContentLink) {
  if (!link.canEdit) return
  try {
    await tasksApi.removeContentLink(link.id)
    if (link.isPrimary) {
      const task = await tasksApi.one(props.task.id)
      emit('refreshed', task)
    }
    await load()
  } catch (e) {
    toast.add({ severity: 'error', summary: errorMessage(e, t, te), life: 6000 })
  }
}
</script>

<template>
  <section class="related-pages" :aria-label="t('tasks.relatedPages.title')" data-testid="task-related-pages">
    <h3>{{ t('tasks.relatedPages.title') }}</h3>
    <p class="muted hint">{{ t('tasks.relatedPages.hint') }}</p>
    <p v-if="loading" class="muted">{{ t('common.loading') }}</p>
    <ul v-else-if="links.length" class="list">
      <li v-for="link in links" :key="link.id" class="row">
        <RouterLink :to="{ name: 'page', params: { key: link.spaceKey, id: link.contentId, slug: link.slug || undefined } }">{{ link.title }}</RouterLink>
        <Tag v-if="link.isPrimary" severity="info" :value="t('tasks.relatedPages.primary')" />
        <span class="muted type">{{ labelType(link.relationshipType) }}</span>
        <div v-if="canEdit && link.canEdit" class="actions">
          <Button v-if="!link.isPrimary" size="small" text :label="t('tasks.relatedPages.makePrimary')" @click="makePrimary(link)" />
          <Button size="small" text severity="danger" icon="pi pi-times" :aria-label="t('common.delete')" @click="removeLink(link)" />
        </div>
      </li>
    </ul>
    <p v-else class="muted">{{ t('tasks.relatedPages.empty') }}</p>

    <form v-if="canEdit" class="add" @submit.prevent="add">
      <AutoComplete
        v-model="selectedTarget"
        :suggestions="targetSuggestions"
        option-label="title"
        :placeholder="t('tasks.relatedPages.searchPage')"
        force-selection
        dropdown
        class="grow"
        @complete="suggest"
      />
      <Select v-model="relationshipType" :options="typeOptions" option-label="label" option-value="value" :aria-label="t('tasks.relatedPages.relationshipType')" />
      <Button type="submit" size="small" icon="pi pi-plus" :loading="saving" :disabled="!selectedTarget" :label="t('tasks.relatedPages.link')" />
    </form>
  </section>
</template>

<style scoped>
.related-pages { display: grid; gap: var(--raavi-space-2); margin-block-start: var(--raavi-space-3); border-block-start: 1px solid var(--raavi-border); padding-block-start: var(--raavi-space-3); }
h3 { margin: 0; font-size: 1rem; }
.hint { font-size: 0.9rem; margin: 0; }
.list { list-style: none; margin: 0; padding: 0; display: grid; gap: var(--raavi-space-2); }
.row { display: flex; flex-wrap: wrap; gap: var(--raavi-space-2); align-items: center; }
.type { font-size: 0.85rem; }
.muted { color: var(--raavi-text-muted); }
.add { display: flex; flex-wrap: wrap; gap: var(--raavi-space-2); align-items: center; }
.grow { flex: 1 1 12rem; min-inline-size: 10rem; }
.actions { display: flex; gap: var(--raavi-space-1); }
</style>
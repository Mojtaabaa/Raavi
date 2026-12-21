<script setup lang="ts">
import { ref, watch, computed } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import { useI18n } from 'vue-i18n'
import InputText from 'primevue/inputtext'
import Button from 'primevue/button'
import ProgressSpinner from 'primevue/progressspinner'
import Select from 'primevue/select'
import { contentRoute, wikiApi, type PageFieldColumn, type SpaceSummary, type WikiSearchHit, type WikiTaskSearchHit } from '@/core/api/wiki'
import TaskCategoryPicker from '@/modules/tasks/TaskCategoryPicker.vue'
import { errorMessage } from '@/core/api/errors'

const { t, te } = useI18n()
const route = useRoute()
const router = useRouter()

function spaceKeysFromQuery(): string[] {
  if (Array.isArray(route.query.spaces)) return route.query.spaces as string[]
  if (typeof route.query.spaces === 'string') return [route.query.spaces]
  return []
}

function parseCfFromQuery(): { fieldId: string; value: string } | null {
  const raw = route.query.cf
  const parts = (Array.isArray(raw) ? raw : typeof raw === 'string' ? [raw] : []) as string[]
  const first = parts[0]
  if (!first) return null
  const colon = first.indexOf(':')
  if (colon <= 0) return null
  return { fieldId: first.slice(0, colon), value: first.slice(colon + 1) }
}

const q = ref(typeof route.query.q === 'string' ? route.query.q : '')
const spaceOptions = ref<SpaceSummary[]>([])
const facetSpaceKey = ref(spaceKeysFromQuery()[0] ?? '')
const selectedSpaces = computed(() => (facetSpaceKey.value ? [facetSpaceKey.value] : []))

const facetContentType = ref<string>('')
const facetLabels = ref<string>('')
const facetUpdatedAfter = ref<string>('')
const facetUpdatedBefore = ref<string>('')
const facetCustomFieldId = ref<string>('')
const facetCustomFieldValue = ref<string>('')
const spaceFieldSchema = ref<PageFieldColumn[]>([])
const showFacets = ref(false)
const facetTaskCategoryId = ref<string | null>(
  typeof route.query.taskCategory === 'string' ? route.query.taskCategory : null,
)

const spaceSelectOptions = computed(() => [
  { label: t('search.facets.spaceAll'), value: '' },
  ...spaceOptions.value.map((s) => ({ label: `${s.name} (${s.key})`, value: s.key })),
])

const contentTypeOptions = computed(() => [
  { label: t('search.facets.allTypes'), value: '' },
  { label: t('search.facets.page'), value: 'page' },
  { label: t('search.facets.blogpost'), value: 'blogpost' },
])

const customFieldOptions = computed(() => [
  { label: t('search.facets.customFieldNone'), value: '' },
  ...spaceFieldSchema.value.map((f) => ({ label: f.name, value: f.id })),
])

const customFieldValueOptions = computed(() => {
  const col = spaceFieldSchema.value.find((f) => f.id === facetCustomFieldId.value)
  if (!col) return []
  if (col.type === 'Select') {
    return col.options.map((o) => ({ label: o.label, value: o.id }))
  }
  if (col.type === 'Checkbox') {
    return [
      { label: t('common.yes'), value: 'true' },
      { label: t('common.no'), value: 'false' },
    ]
  }
  return []
})

const hits = ref<WikiSearchHit[]>([])
const taskHits = ref<WikiTaskSearchHit[]>([])
const total = ref(0)
const page = ref(1)
const pageSize = 20
const loading = ref(false)
const error = ref<string | null>(null)

function buildFacets() {
  const labels = facetLabels.value.split(',').map(s => s.trim()).filter(Boolean)
  const customFields =
    facetCustomFieldId.value && facetCustomFieldValue.value
      ? [{ fieldId: facetCustomFieldId.value, value: facetCustomFieldValue.value }]
      : undefined
  if (!facetContentType.value && !labels.length && !facetUpdatedAfter.value && !facetUpdatedBefore.value && !customFields && !facetTaskCategoryId.value) {
    return undefined
  }
  return {
    contentType: facetContentType.value || undefined,
    labels: labels.length ? labels : undefined,
    updatedAfter: facetUpdatedAfter.value || undefined,
    updatedBefore: facetUpdatedBefore.value || undefined,
    customFields,
    taskCategory: facetTaskCategoryId.value || undefined,
  }
}

function hasSearchCriteria() {
  return (q.value ?? '').trim().length > 0 || buildFacets() !== undefined || !!facetTaskCategoryId.value
}

const smartSearchCrossLinkQuery = computed(() => {
  const query: Record<string, string> = {}
  if ((q.value ?? '').trim()) query.q = q.value.trim()
  if (facetSpaceKey.value) query.space = facetSpaceKey.value
  if (facetTaskCategoryId.value) {
    query.taskCategory = facetTaskCategoryId.value
    query.scope = 'tasks'
  }
  return query
})

async function loadSpaceOptions() {
  try {
    spaceOptions.value = await wikiApi.spaces()
  } catch {
    spaceOptions.value = []
  }
}

async function loadSpaceFieldSchema() {
  spaceFieldSchema.value = []
  if (!facetSpaceKey.value) {
    facetCustomFieldId.value = ''
    facetCustomFieldValue.value = ''
    return
  }
  try {
    const r = await wikiApi.spacePageFields(facetSpaceKey.value)
    spaceFieldSchema.value = r.value.fields ?? []
  } catch {
    spaceFieldSchema.value = []
  }
}

function syncFacetsFromRoute() {
  facetContentType.value = typeof route.query.contentType === 'string' ? route.query.contentType : ''
  facetLabels.value = typeof route.query.labels === 'string' ? route.query.labels : ''
  facetUpdatedAfter.value = typeof route.query.updatedAfter === 'string' ? route.query.updatedAfter : ''
  facetUpdatedBefore.value = typeof route.query.updatedBefore === 'string' ? route.query.updatedBefore : ''
  const cf = parseCfFromQuery()
  facetCustomFieldId.value = cf?.fieldId ?? ''
  facetCustomFieldValue.value = cf?.value ?? ''
  facetSpaceKey.value = spaceKeysFromQuery()[0] ?? ''
  facetTaskCategoryId.value = typeof route.query.taskCategory === 'string' ? route.query.taskCategory : null
}

function buildRouteQuery() {
  const query: Record<string, string | string[] | undefined> = {}
  if ((q.value ?? '').trim()) query.q = q.value.trim()
  if (facetSpaceKey.value) query.spaces = facetSpaceKey.value
  if (facetContentType.value) query.contentType = facetContentType.value
  if (facetLabels.value.trim()) query.labels = facetLabels.value.trim()
  if (facetUpdatedAfter.value) query.updatedAfter = facetUpdatedAfter.value
  if (facetUpdatedBefore.value) query.updatedBefore = facetUpdatedBefore.value
  if (facetCustomFieldId.value && facetCustomFieldValue.value) {
    query.cf = `${facetCustomFieldId.value}:${facetCustomFieldValue.value}`
  }
  if (facetTaskCategoryId.value) query.taskCategory = facetTaskCategoryId.value
  return query
}

async function doSearch() {
  if (!hasSearchCriteria()) {
    hits.value = []
    taskHits.value = []
    total.value = 0
    return
  }
  loading.value = true
  error.value = null
  try {
    const result = await wikiApi.search(q.value ?? '', selectedSpaces.value.length ? selectedSpaces.value : undefined, page.value, pageSize, buildFacets())
    hits.value = result.items ?? []
    taskHits.value = result.tasks ?? []
    total.value = result.total
  } catch (e) {
    error.value = errorMessage(e, t, te)
  } finally {
    loading.value = false
  }
}

function submit() {
  page.value = 1
  router.replace({ name: 'wiki-search', query: buildRouteQuery() })
  doSearch()
}

function goTo(hit: WikiSearchHit) {
  router.push(contentRoute({ id: hit.contentId, spaceKey: hit.spaceKey }))
}

function goToTask(hit: WikiTaskSearchHit) {
  router.push({ name: 'space-tasks', params: { spaceKey: hit.spaceKey }, query: { task: hit.taskId } })
}

const totalPages = computed(() => Math.max(1, Math.ceil(total.value / pageSize)))

function prevPage() {
  if (page.value > 1) {
    page.value--
    doSearch()
  }
}
function nextPage() {
  if (page.value < totalPages.value) {
    page.value++
    doSearch()
  }
}

watch(
  () => route.fullPath,
  () => {
    q.value = typeof route.query.q === 'string' ? route.query.q : ''
    syncFacetsFromRoute()
    page.value = 1
    void loadSpaceFieldSchema().then(() => {
      if (hasSearchCriteria()) void doSearch()
    })
  },
)

watch(facetSpaceKey, () => {
  facetCustomFieldId.value = ''
  facetCustomFieldValue.value = ''
  void loadSpaceFieldSchema()
})
watch(facetCustomFieldId, () => { facetCustomFieldValue.value = '' })

syncFacetsFromRoute()
void loadSpaceOptions()
void loadSpaceFieldSchema().then(() => {
  if (hasSearchCriteria()) void doSearch()
})
</script>

<template>
  <section class="search-view">
    <h1>{{ t('search.title') }}</h1>
    <p class="muted smart-cross">
      <RouterLink :to="{ name: 'search', query: smartSearchCrossLinkQuery }" data-testid="wiki-to-smart">
        {{ t('search.smartLink') }}
      </RouterLink>
      · {{ t('search.smartHint') }}
    </p>

    <form class="search-form" @submit.prevent="submit">
      <InputText v-model="q" :placeholder="t('search.placeholder')" class="grow" autofocus :aria-label="t('search.placeholder')" />
      <Button type="submit" :label="t('search.btn')" icon="pi pi-search" />
      <Button type="button" icon="pi pi-filter" text :class="{ on: showFacets }" :title="t('search.facets.toggle')" @click="showFacets = !showFacets" />
    </form>

    <div v-if="showFacets" class="facet-panel">
      <label for="facet-space">{{ t('search.facets.space') }}</label>
      <Select id="facet-space" v-model="facetSpaceKey" :options="spaceSelectOptions" option-label="label" option-value="value" class="facet-field" filter />
      <label for="facet-type">{{ t('search.facets.type') }}</label>
      <Select id="facet-type" v-model="facetContentType" :options="contentTypeOptions" option-label="label" option-value="value" class="facet-field" />
      <label for="facet-labels">{{ t('search.facets.labels') }}</label>
      <InputText id="facet-labels" v-model="facetLabels" :placeholder="t('search.facets.labelsPlaceholder')" class="facet-field" dir="ltr" />
      <label for="facet-after">{{ t('search.facets.updatedAfter') }}</label>
      <InputText id="facet-after" v-model="facetUpdatedAfter" type="date" class="facet-field" dir="ltr" />
      <label for="facet-before">{{ t('search.facets.updatedBefore') }}</label>
      <InputText id="facet-before" v-model="facetUpdatedBefore" type="date" class="facet-field" dir="ltr" />
      <label for="facet-task-category">{{ t('search.facets.taskCategory') }}</label>
      <TaskCategoryPicker v-model="facetTaskCategoryId" input-id="facet-task-category" class="facet-field" />
      <template v-if="facetSpaceKey && spaceFieldSchema.length">
        <label for="facet-cf">{{ t('search.facets.customField') }}</label>
        <Select id="facet-cf" v-model="facetCustomFieldId" :options="customFieldOptions" option-label="label" option-value="value" class="facet-field" />
        <label v-if="facetCustomFieldId" for="facet-cfv">{{ t('search.facets.customFieldValue') }}</label>
        <Select
          v-if="facetCustomFieldId && customFieldValueOptions.length"
          id="facet-cfv"
          v-model="facetCustomFieldValue"
          :options="customFieldValueOptions"
          option-label="label"
          option-value="value"
          class="facet-field"
        />
        <InputText
          v-else-if="facetCustomFieldId"
          id="facet-cfv"
          v-model="facetCustomFieldValue"
          :placeholder="t('search.facets.customFieldValuePlaceholder')"
          class="facet-field"
          dir="auto"
        />
      </template>
      <p v-else-if="!facetSpaceKey" class="facet-hint muted">{{ t('search.facets.customFieldSpaceHint') }}</p>
      <p v-else-if="facetSpaceKey && !spaceFieldSchema.length" class="facet-hint muted">{{ t('search.facets.customFieldNoneDefined') }}</p>
    </div>

    <div v-if="loading" class="center">
      <ProgressSpinner style="inline-size: 2.5rem; block-size: 2.5rem" />
    </div>

    <p v-else-if="error" class="error" role="alert">{{ error }}</p>

    <p v-else-if="hits.length === 0 && taskHits.length === 0 && hasSearchCriteria()" class="muted">{{ t('search.noResults') }}</p>

    <template v-else>
      <section v-if="taskHits.length" class="task-block">
        <h2 class="task-heading">{{ t('search.taskResults') }}</h2>
        <ul class="hits">
          <li v-for="hit in taskHits" :key="hit.taskId" class="hit" tabindex="0" @click="goToTask(hit)" @keydown.enter="goToTask(hit)">
            <span class="title" dir="auto">{{ hit.displayNumber }} — {{ hit.title }}</span>
            <span class="muted" dir="ltr">{{ hit.spaceKey }}</span>
          </li>
        </ul>
      </section>

      <p v-if="total > 0" class="count muted">{{ t('search.resultsCount', { n: total }) }}</p>

      <ul v-if="hits.length" class="hits">
        <li v-for="hit in hits" :key="hit.contentId" class="hit" tabindex="0" @click="goTo(hit)" @keydown.enter="goTo(hit)">
          <span class="title">{{ hit.title }}</span>
          <span class="muted" dir="ltr">{{ hit.spaceKey }}</span>
        </li>
      </ul>

      <nav v-if="totalPages > 1" class="pager" :aria-label="t('search.title')">
        <Button icon="pi pi-chevron-left" text :disabled="page === 1" :aria-label="t('databases.prev')" @click="prevPage" />
        <span>{{ page }} / {{ totalPages }}</span>
        <Button icon="pi pi-chevron-right" text :disabled="page >= totalPages" :aria-label="t('databases.next')" @click="nextPage" />
      </nav>
    </template>
  </section>
</template>

<style scoped>
.search-view { max-inline-size: 48rem; margin-inline: auto; padding: var(--raavi-space-4); display: grid; gap: var(--raavi-space-3); }
.smart-cross { margin: 0; font-size: 0.9rem; }
h1 { margin: 0; font-size: 1.35rem; }
.search-form { display: flex; gap: var(--raavi-space-2); flex-wrap: wrap; align-items: center; }
.grow { flex: 1; min-inline-size: 12rem; }
.facet-panel { display: grid; grid-template-columns: max-content 1fr; gap: 0.5rem 1rem; align-items: center; padding: var(--raavi-space-3); background: var(--raavi-surface); border: 1px solid var(--raavi-border); border-radius: var(--raavi-radius-md); }
.facet-field { inline-size: 100%; }
.facet-hint { grid-column: 1 / -1; margin: 0; font-size: 0.85rem; }
.center { display: flex; justify-content: center; padding: var(--raavi-space-4); }
.hits { list-style: none; margin: 0; padding: 0; display: grid; gap: var(--raavi-space-2); }
.hit { border: 1px solid var(--raavi-border); border-radius: var(--raavi-radius-sm); padding: var(--raavi-space-3); cursor: pointer; display: grid; gap: 0.25rem; }
.hit:hover, .hit:focus-visible { background: var(--p-primary-50, rgba(0, 0, 0, 0.04)); outline: none; }
.title { font-weight: 600; }
.muted { color: var(--raavi-text-muted); font-size: 0.9rem; }
.count { margin: 0; font-size: 0.9rem; }
.pager { display: flex; gap: var(--raavi-space-2); align-items: center; justify-content: center; }
.error { color: var(--p-red-500, #dc2626); }
</style>
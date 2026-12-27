<script setup lang="ts">
import { computed, onMounted, ref, watch } from 'vue'
import { useI18n } from 'vue-i18n'
import { useRoute, useRouter } from 'vue-router'
import { useToast } from 'primevue/usetoast'
import Button from 'primevue/button'
import Select from 'primevue/select'
import Tag from 'primevue/tag'
import DataTable from 'primevue/datatable'
import Column from 'primevue/column'
import Dialog from 'primevue/dialog'
import { wikiApi, type ContentListItem, type SpaceSummary } from '@/core/api/wiki'
import { errorMessage } from '@/core/api/errors'
import { formatDate } from '@/core/i18n/locales'
import { useLocaleStore } from '@/stores/locale'
import { useCrumbsStore } from '@/stores/crumbs'
import { staticTrail } from '@/core/navigation/trail'

const props = defineProps<{ recordKind: 'Decision' | 'Incident' | 'System' }>()

const { t, te } = useI18n()
const route = useRoute()
const router = useRouter()
const toast = useToast()
const locale = useLocaleStore()
const crumbs = useCrumbsStore()

const rows = ref<ContentListItem[]>([])
const loading = ref(true)
const spaceKey = ref<string | null>(null)
const lifecycleStatus = ref<string>('')
const spaces = ref<SpaceSummary[]>([])
const createOpen = ref(false)
const createSpaceKey = ref<string | null>(null)

const systemTemplateKey = computed(() => {
  if (props.recordKind === 'Decision') return 'decision-record'
  if (props.recordKind === 'System') return 'system-catalog'
  return 'incident-record'
})

const titleKey = computed(() => {
  if (props.recordKind === 'Decision') return 'wiki.records.decisionsTitle'
  if (props.recordKind === 'System') return 'wiki.records.systemsTitle'
  return 'wiki.records.incidentsTitle'
})
const createLabelKey = computed(() => {
  if (props.recordKind === 'Decision') return 'wiki.records.createDecision'
  if (props.recordKind === 'System') return 'wiki.records.createSystem'
  return 'wiki.records.createIncident'
})

const lifeOptions = computed(() => [
  { value: '', label: t('wiki.records.anyLifecycle') },
  ...(['Draft', 'Current', 'InReview', 'Approved', 'Archived', 'Expired'] as const).map((value) => ({
    value,
    label: te(`wiki.governance.life.${value}`) ? t(`wiki.governance.life.${value}`) : value,
  })),
])

const spaceOptions = computed(() => [
  { value: null as string | null, label: t('wiki.records.anySpace') },
  ...spaces.value.map((s) => ({ value: s.key, label: s.name })),
])

function labelLife(v: string) {
  const key = `wiki.governance.life.${v}`
  return te(key) ? t(key) : v
}

async function load() {
  loading.value = true
  try {
    rows.value = await wikiApi.knowledgeRecords({
      kind: props.recordKind,
      spaceKey: spaceKey.value || undefined,
      lifecycleStatus: lifecycleStatus.value || undefined,
    })
  } catch (e) {
    toast.add({ severity: 'error', summary: errorMessage(e, t, te), life: 6000 })
    rows.value = []
  } finally {
    loading.value = false
  }
}

watch([spaceKey, lifecycleStatus], load)
watch(() => props.recordKind, load)

onMounted(async () => {
  crumbs.set(staticTrail(route.name as string, t))
  try {
    spaces.value = await wikiApi.spaces()
  } catch {
    spaces.value = []
  }
  await load()
})

function goPage(row: ContentListItem) {
  void router.push({ name: 'page', params: { key: row.spaceKey, id: row.id, slug: row.slug || undefined } })
}

function startCreate() {
  createSpaceKey.value = spaceKey.value ?? spaces.value[0]?.key ?? null
  createOpen.value = true
}

function confirmCreate() {
  if (!createSpaceKey.value) return
  createOpen.value = false
  void router.push({
    name: 'page-create',
    params: { key: createSpaceKey.value },
    query: { systemTemplate: systemTemplateKey.value },
  })
}
</script>

<template>
  <section class="records-hub" :data-testid="`records-hub-${recordKind}`">
    <nav class="kind-tabs" :aria-label="t('wiki.records.kindNav')">
      <RouterLink :class="{ active: recordKind === 'Decision' }" :to="{ name: 'decisions-hub' }">{{ t('wiki.records.decisionsTitle') }}</RouterLink>
      <RouterLink :class="{ active: recordKind === 'Incident' }" :to="{ name: 'incidents-hub' }">{{ t('wiki.records.incidentsTitle') }}</RouterLink>
      <RouterLink :class="{ active: recordKind === 'System' }" :to="{ name: 'systems-hub' }">{{ t('wiki.records.systemsTitle') }}</RouterLink>
    </nav>
    <header class="head">
      <div>
        <h1>{{ t(titleKey) }}</h1>
        <p class="muted">{{ t('wiki.records.subtitle') }}</p>
      </div>
      <Button :label="t(createLabelKey)" icon="pi pi-plus" data-testid="records-create" @click="startCreate" />
    </header>

    <div class="filters">
      <label for="rec-space">{{ t('wiki.records.space') }}</label>
      <Select input-id="rec-space" v-model="spaceKey" :options="spaceOptions" option-label="label" option-value="value" data-testid="records-space" />
      <label for="rec-life">{{ t('wiki.records.lifecycle') }}</label>
      <Select input-id="rec-life" v-model="lifecycleStatus" :options="lifeOptions" option-label="label" option-value="value" data-testid="records-life" />
    </div>

    <DataTable :value="rows" :loading="loading" striped-rows data-testid="records-table" @row-click="(e) => goPage(e.data as ContentListItem)">
      <template #empty>
        <p class="muted">{{ t('wiki.records.empty') }}</p>
      </template>
      <Column field="title" :header="t('wiki.records.colTitle')">
        <template #body="{ data }">
          <span dir="auto">{{ data.title }}</span>
        </template>
      </Column>
      <Column field="spaceName" :header="t('wiki.records.colSpace')" />
      <Column field="lifecycleStatus" :header="t('wiki.records.colLifecycle')">
        <template #body="{ data }">
          <Tag severity="secondary" :value="labelLife(data.lifecycleStatus ?? '')" />
        </template>
      </Column>
      <Column field="updatedAt" :header="t('wiki.records.colUpdated')">
        <template #body="{ data }">
          {{ formatDate(data.updatedAt, locale.locale, { dateStyle: 'medium' }) }}
        </template>
      </Column>
    </DataTable>

    <Dialog v-model:visible="createOpen" modal :header="t(createLabelKey)" :style="{ inlineSize: 'min(24rem, 95vw)' }">
      <div class="form">
        <label for="create-space">{{ t('wiki.records.pickSpace') }}</label>
        <Select
          input-id="create-space"
          v-model="createSpaceKey"
          :options="spaces.map((s) => ({ value: s.key, label: s.name }))"
          option-label="label"
          option-value="value"
        />
      </div>
      <template #footer>
        <Button :label="t('common.cancel')" text @click="createOpen = false" />
        <Button :label="t('common.create')" :disabled="!createSpaceKey" @click="confirmCreate" />
      </template>
    </Dialog>
  </section>
</template>

<style scoped>
.records-hub { padding: var(--raavi-space-4); max-inline-size: 56rem; margin-inline: auto; }
.kind-tabs { display: flex; gap: var(--raavi-space-3); margin-block-end: var(--raavi-space-3); }
.kind-tabs a { color: var(--p-text-muted-color); text-decoration: none; padding-block-end: var(--raavi-space-1); border-block-end: 2px solid transparent; }
.kind-tabs a.active { color: var(--p-primary-color); border-block-end-color: var(--p-primary-color); font-weight: 600; }
.head { display: flex; flex-wrap: wrap; justify-content: space-between; gap: var(--raavi-space-3); margin-block-end: var(--raavi-space-4); }
.filters { display: flex; flex-wrap: wrap; align-items: center; gap: var(--raavi-space-2); margin-block-end: var(--raavi-space-3); }
.muted { color: var(--raavi-text-muted); }
.form { display: grid; gap: var(--raavi-space-2); }
:deep(.p-datatable-tbody > tr) { cursor: pointer; }
</style>
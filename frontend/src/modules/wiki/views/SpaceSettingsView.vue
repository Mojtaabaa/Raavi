<script setup lang="ts">
import { computed, onMounted, ref, watch } from 'vue'
import { useRoute } from 'vue-router'
import { useI18n } from 'vue-i18n'
import { useToast } from 'primevue/usetoast'
import { useConfirm } from 'primevue/useconfirm'
import Tabs from 'primevue/tabs'
import TabList from 'primevue/tablist'
import Tab from 'primevue/tab'
import TabPanels from 'primevue/tabpanels'
import TabPanel from 'primevue/tabpanel'
import Button from 'primevue/button'
import InputText from 'primevue/inputtext'
import Textarea from 'primevue/textarea'
import Select from 'primevue/select'
import Checkbox from 'primevue/checkbox'
import Dialog from 'primevue/dialog'
import Message from 'primevue/message'
import { SPACE_TYPES, wikiApi, type Grant, type PermissionAction, type RaaviDoc, type SpaceType, type Template, type TemplateRevision, type TemplateVariable } from '@/core/api/wiki'
import { BUILTIN_TEMPLATE_CATEGORIES, groupTemplatesByCategory, systemTemplateI18nKey, templateCategoryI18nKey } from '../templateCategories'
import { formatDate } from '@/core/i18n/locales'
import { useLocaleStore } from '@/stores/locale'
import { errorMessage } from '@/core/api/errors'
import { downloadFrom } from '@/core/api/ops'
import GrantMatrix from '../components/GrantMatrix.vue'
import SpacePublishingPanel from '../components/SpacePublishingPanel.vue'
import SpaceTrashPanel from '../components/SpaceTrashPanel.vue'
import SpacePublicDocsPanel from '../components/SpacePublicDocsPanel.vue'
import SpaceTaskWorkflowPanel from '../components/SpaceTaskWorkflowPanel.vue'
import SpacePageFieldsPanel from '../components/SpacePageFieldsPanel.vue'
import SpacePageSidebarPanel from '../components/SpacePageSidebarPanel.vue'
import SpacePresentationPanel from '../components/SpacePresentationPanel.vue'
import RaaviEditor from '@/modules/editor/components/RaaviEditor.vue'
import { useSpaceContext } from '../spaceContext'
import { useFeatureStore } from '@/stores/features'

const { t, te } = useI18n()
const localeStore = useLocaleStore()
const toast = useToast()
const confirm = useConfirm()
const ctx = useSpaceContext()
const features = useFeatureStore()

const space = computed(() => ctx.space.value!)
const form = ref({ name: '', description: '', type: 'Team' as SpaceType })
const grants = ref<Grant[]>([])
const actions = ref<PermissionAction[]>([])
const templates = ref<Template[]>([])
const tplOpen = ref(false)
const tplForm = ref({
  id: null as string | null,
  name: '',
  description: '',
  category: 'General' as string,
  isSystem: false,
  body: null as RaaviDoc | null,
  variables: [] as TemplateVariable[],
})
const tplCategoryFilter = ref<string | null>(null)
const tplHistoryOpen = ref(false)
const tplHistoryTpl = ref<Template | null>(null)
const tplRevisions = ref<TemplateRevision[]>([])
const tplHistoryBusy = ref(false)
const busy = ref(false)

const categoryLabel = (category: string) => {
  const key = templateCategoryI18nKey(category)
  return te(key) ? t(key) : category
}
const categoryOptions = computed(() => BUILTIN_TEMPLATE_CATEGORIES.map((value) => ({ value, label: categoryLabel(value) })))
const categoryFilterOptions = computed(() => [{ value: null, label: t('wiki.templates.category.filterAll') }, ...categoryOptions.value])
const visibleTemplates = computed(() => {
  const all = templates.value
  const f = tplCategoryFilter.value
  return f ? all.filter((x) => (x.category || 'General') === f) : all
})
const groupedTemplates = computed(() => groupTemplatesByCategory(visibleTemplates.value))
const fmtTime = (iso: string) => formatDate(iso, localeStore.locale, { dateStyle: 'medium', timeStyle: 'short' })
const templateDisplayName = (tpl: Template) => {
  const sk = systemTemplateI18nKey(tpl.systemKey)
  return sk && te(sk) ? t(sk) : tpl.name
}
const canManageTemplate = (tpl: Template) => !!tpl.spaceId && !tpl.isSystem
// Panels with live lists load when their tab is opened (and reload each time).
const route = useRoute()
const tab = ref<string | number>('details')
watch(
  () => route.query.tab,
  (v) => {
    if (typeof v === 'string' && v.trim()) tab.value = v
  },
  { immediate: true },
)

const fail = (e: unknown) => toast.add({ severity: 'error', summary: errorMessage(e, t, te), life: 6000 })
const ok = () => toast.add({ severity: 'success', summary: t('common.saved'), life: 2500 })
const typeOptions = computed(() => SPACE_TYPES.map((v) => ({ value: v, label: t(`wiki.spaceTypes.${v}`) })))

onMounted(async () => {
  ctx.activePath.value = []
  form.value = { name: space.value.name, description: space.value.description ?? '', type: space.value.type }
  try {
    const p = await wikiApi.permissions(space.value.key)
    grants.value = p.grants
    actions.value = p.actions
    if (space.value.rights.canView) templates.value = await wikiApi.spaceTemplates(space.value.key)
  } catch (e) {
    fail(e)
  }
})

async function saveDetails() {
  busy.value = true
  try {
    await wikiApi.updateSpace(space.value.key, ctx.etag.value, { name: form.value.name, description: form.value.description || null, type: form.value.type, homePageId: space.value.homePageId })
    await ctx.reloadSpace()
    ok()
  } catch (e) {
    fail(e)
  } finally {
    busy.value = false
  }
}

const exporting = ref(false)
async function exportSpace() {
  exporting.value = true
  try {
    await downloadFrom(`/spaces/${space.value.key}/export`, `raavi-space-${space.value.key}.zip`)
    toast.add({ severity: 'success', summary: t('spaceTransfer.exported'), life: 4000 })
  } catch (status) {
    toast.add({ severity: 'error', summary: status === 409 ? t('export.inProgress') : t('export.failed'), life: 5000 })
  } finally {
    exporting.value = false
  }
}

async function savePermissions() {
  busy.value = true
  try {
    grants.value = (await wikiApi.savePermissions(space.value.key, grants.value)).grants
    await ctx.reloadSpace()
    ctx.reloadTree()
    ok()
  } catch (e) {
    fail(e)
  } finally {
    busy.value = false
  }
}

function toggleArchive() {
  const archive = space.value.status === 'Active'
  confirm.require({
    header: t('common.confirmTitle'),
    message: archive ? t('wiki.settings.confirmArchive') : t('wiki.settings.confirmRestore'),
    acceptLabel: t('common.yes'),
    rejectLabel: t('common.no'),
    accept: async () => {
      try {
        await wikiApi.archiveSpace(space.value.key, ctx.etag.value, archive)
        await ctx.reloadSpace()
      } catch (e) {
        fail(e)
      }
    },
  })
}

function editTemplate(tpl: Template | null) {
  tplForm.value = tpl
    ? {
        id: tpl.id,
        name: tpl.name,
        description: tpl.description ?? '',
        category: tpl.category || 'General',
        isSystem: !!tpl.isSystem,
        body: tpl.body,
        variables: tpl.variables ? [...tpl.variables] : [],
      }
    : { id: null, name: '', description: '', category: 'General', isSystem: false, body: null, variables: [] }
  tplOpen.value = true
}

async function openTemplateHistory(tpl: Template) {
  tplHistoryTpl.value = tpl
  tplHistoryOpen.value = true
  tplHistoryBusy.value = true
  tplRevisions.value = []
  try {
    tplRevisions.value = await wikiApi.templateRevisions(tpl.id)
  } catch (e) {
    fail(e)
    tplHistoryOpen.value = false
  } finally {
    tplHistoryBusy.value = false
  }
}

async function restoreTemplateRevision(revision: number) {
  const tpl = tplHistoryTpl.value
  if (!tpl) return
  tplHistoryBusy.value = true
  try {
    const current = await wikiApi.template(tpl.id)
    await wikiApi.restoreTemplateRevision(tpl.id, revision, current.etag)
    toast.add({ severity: 'success', summary: t('wiki.templates.versionHistory.restored', { n: revision }), life: 4000 })
    templates.value = await wikiApi.spaceTemplates(space.value.key)
    tplRevisions.value = await wikiApi.templateRevisions(tpl.id)
  } catch (e) {
    fail(e)
  } finally {
    tplHistoryBusy.value = false
  }
}

function addVariable() {
  tplForm.value.variables.push({ key: '', label: '', kind: 'text', required: false, defaultValue: null })
}

function removeVariable(i: number) {
  tplForm.value.variables.splice(i, 1)
}

async function saveTemplate() {
  const f = tplForm.value
  const variables = f.variables.filter((v) => v.key.trim()).map((v) => ({ ...v, key: v.key.trim(), label: v.label.trim() || v.key.trim() }))
  const body = {
    name: f.name,
    description: f.description || null,
    category: f.category,
    body: f.body ?? { schema: 'raavi.doc' as const, schemaVersion: 3, doc: { type: 'doc' as const, content: [{ type: 'paragraph' }] } },
    variables: variables.length ? variables : null,
  }
  try {
    if (f.id) {
      const current = await wikiApi.template(f.id)
      await wikiApi.updateTemplate(f.id, current.etag, body)
    } else {
      await wikiApi.createSpaceTemplate(space.value.key, body)
    }
    tplOpen.value = false
    templates.value = await wikiApi.spaceTemplates(space.value.key)
  } catch (e) {
    fail(e)
  }
}

async function deleteTemplate(tpl: Template) {
  try {
    await wikiApi.deleteTemplate(tpl.id)
    templates.value = templates.value.filter((x) => x.id !== tpl.id)
  } catch (e) {
    fail(e)
  }
}
</script>

<template>
  <section class="settings">
    <header class="head">
      <h1>{{ t('wiki.settings.title', { name: space.name }) }}</h1>
      <Button v-if="space.rights.canAdminister" outlined size="small" icon="pi pi-download" :label="t('spaceTransfer.export')" :loading="exporting" data-testid="export-space" @click="exportSpace" />
    </header>
    <Message v-if="!space.rights.canView" severity="warn" :closable="false">{{ t('wiki.space.adminOnly') }}</Message>
    <Tabs v-model:value="tab">
      <TabList>
        <Tab value="details">{{ t('wiki.settings.details') }}</Tab>
        <Tab value="permissions">{{ t('wiki.settings.permissions') }}</Tab>
        <Tab v-if="space.rights.canManageTemplates" value="templates">{{ t('wiki.settings.templates') }}</Tab>
        <Tab v-if="space.rights.canAdminister" value="pageSidebar">{{ t('wiki.settings.pageSidebar') }}</Tab>
        <Tab v-if="space.rights.canAdminister" value="presentation">{{ t('wiki.settings.presentation') }}</Tab>
        <Tab v-if="space.rights.canView" value="publishing">{{ t('wiki.settings.publishing') }}</Tab>
        <Tab v-if="space.rights.canView" value="trash">{{ t('wiki.settings.trash') }}</Tab>
        <Tab v-if="space.rights.canAdminister" value="publicDocs">{{ t('publicDocs.admin.tab') }}</Tab>
        <Tab v-if="space.rights.canAdminister && features.on('Tasks')" value="taskWorkflow">{{ t('tasks.workflow.tab') }}</Tab>
        <Tab v-if="space.rights.canAdminister" value="pageFields">{{ t('wiki.settings.pageFields') }}</Tab>
      </TabList>
      <TabPanels>
        <TabPanel value="details">
          <form class="form" @submit.prevent="saveDetails">
            <label for="ss-name">{{ t('wiki.spaces.name') }}</label>
            <InputText id="ss-name" v-model="form.name" required maxlength="200" :disabled="space.status !== 'Active'" />
            <label for="ss-type">{{ t('wiki.spaces.type') }}</label>
            <Select v-model="form.type" input-id="ss-type" :options="typeOptions" option-label="label" option-value="value" :disabled="space.status !== 'Active'" />
            <label for="ss-desc">{{ t('wiki.spaces.description') }}</label>
            <Textarea id="ss-desc" v-model="form.description" rows="3" maxlength="2000" auto-resize :disabled="space.status !== 'Active'" />
            <div class="row">
              <Button type="submit" :label="t('common.save')" :loading="busy" :disabled="space.status !== 'Active'" />
              <Button
                type="button"
                :severity="space.status === 'Active' ? 'warn' : 'secondary'"
                outlined
                :icon="space.status === 'Active' ? 'pi pi-inbox' : 'pi pi-replay'"
                :label="space.status === 'Active' ? t('wiki.settings.archive') : t('wiki.settings.restore')"
                @click="toggleArchive"
              />
            </div>
          </form>
        </TabPanel>
        <TabPanel value="permissions">
          <p class="muted">{{ t('wiki.settings.permissionsHelp') }}</p>
          <GrantMatrix v-if="actions.length" v-model="grants" :actions="actions" id-prefix="sp" />
          <Button class="save" :label="t('common.save')" :loading="busy" data-testid="save-permissions" @click="savePermissions" />
        </TabPanel>
        <TabPanel v-if="space.rights.canManageTemplates" value="templates">
          <div class="tpl-toolbar">
            <Button icon="pi pi-plus" :label="t('wiki.templates.create')" size="small" @click="editTemplate(null)" />
            <Select
              v-if="templates.length"
              v-model="tplCategoryFilter"
              :options="categoryFilterOptions"
              option-label="label"
              option-value="value"
              :placeholder="t('wiki.templates.category.filterAll')"
              size="small"
            />
          </div>
          <p v-if="templates.length === 0" class="muted">{{ t('wiki.templates.none') }}</p>
          <template v-for="group in groupedTemplates" :key="group.category">
            <h3 class="tpl-group-title">{{ categoryLabel(group.category) }}</h3>
            <ul class="templates">
              <li v-for="tpl in group.items" :key="tpl.id">
                <span class="grow">{{ templateDisplayName(tpl) }}</span>
                <span v-if="tpl.isSystem" class="tpl-badge">{{ t('wiki.templates.builtin') }}</span>
                <Button v-if="canManageTemplate(tpl)" text size="small" icon="pi pi-history" :label="t('wiki.templates.versionHistory.title')" @click="openTemplateHistory(tpl)" />
                <Button v-if="canManageTemplate(tpl)" text size="small" :label="t('common.edit')" @click="editTemplate(tpl)" />
                <Button v-if="canManageTemplate(tpl)" text size="small" severity="danger" :label="t('common.delete')" @click="deleteTemplate(tpl)" />
              </li>
            </ul>
          </template>
        </TabPanel>
        <TabPanel v-if="space.rights.canAdminister" value="pageSidebar"><SpacePageSidebarPanel v-if="tab === 'pageSidebar'" /></TabPanel>
        <TabPanel v-if="space.rights.canAdminister" value="presentation"><SpacePresentationPanel v-if="tab === 'presentation'" /></TabPanel>
        <TabPanel v-if="space.rights.canView" value="publishing"><SpacePublishingPanel v-if="tab === 'publishing'" /></TabPanel>
        <TabPanel v-if="space.rights.canView" value="trash"><SpaceTrashPanel v-if="tab === 'trash'" /></TabPanel>
        <TabPanel v-if="space.rights.canAdminister" value="publicDocs"><SpacePublicDocsPanel v-if="tab === 'publicDocs'" /></TabPanel>
        <TabPanel v-if="space.rights.canAdminister && features.on('Tasks')" value="taskWorkflow"><SpaceTaskWorkflowPanel v-if="tab === 'taskWorkflow'" /></TabPanel>
        <TabPanel v-if="space.rights.canAdminister" value="pageFields"><SpacePageFieldsPanel v-if="tab === 'pageFields'" /></TabPanel>
      </TabPanels>
    </Tabs>

    <Dialog v-model:visible="tplOpen" modal :header="tplForm.id ? t('wiki.templates.edit') : t('wiki.templates.create')" :style="{ inlineSize: 'min(56rem, 95vw)' }">
      <form class="form wide" @submit.prevent="saveTemplate">
        <label for="tpl-name">{{ t('wiki.templates.name') }}</label>
        <InputText id="tpl-name" v-model="tplForm.name" required maxlength="200" />
        <label for="tpl-cat">{{ t('wiki.templates.category.label') }}</label>
        <Select id="tpl-cat" v-model="tplForm.category" :options="categoryOptions" option-label="label" option-value="value" :disabled="tplForm.isSystem" />
        <label for="tpl-desc">{{ t('wiki.spaces.description') }}</label>
        <InputText id="tpl-desc" v-model="tplForm.description" maxlength="1000" />
        <span>{{ t('wiki.edit.body') }}</span>
        <RaaviEditor v-if="tplOpen" v-model="tplForm.body" editable />
        <details class="tpl-vars-section">
          <summary>{{ t('wiki.templates.variables') }} ({{ tplForm.variables.length }})</summary>
          <table v-if="tplForm.variables.length" class="tpl-vars-table">
            <thead><tr><th>{{ t('wiki.templates.variableKey') }}</th><th>{{ t('wiki.templates.variableLabel') }}</th><th>{{ t('wiki.templates.variableKind') }}</th><th>{{ t('wiki.templates.variableRequired') }}</th><th>{{ t('wiki.templates.variableDefault') }}</th><th></th></tr></thead>
            <tbody>
              <tr v-for="(v, i) in tplForm.variables" :key="i">
                <td><InputText v-model="v.key" :placeholder="t('wiki.templates.variableKey')" size="small" required /></td>
                <td><InputText v-model="v.label" :placeholder="t('wiki.templates.variableLabel')" size="small" /></td>
                <td>
                  <Select v-model="v.kind" :options="[{v:'text',l:'Text'},{v:'number',l:'Number'},{v:'date',l:'Date'},{v:'url',l:'URL'}]" option-label="l" option-value="v" size="small" />
                </td>
                <td><Checkbox v-model="v.required" :binary="true" /></td>
                <td><InputText v-model="v.defaultValue" :placeholder="t('wiki.templates.variableDefault')" size="small" /></td>
                <td><Button text size="small" icon="pi pi-trash" severity="danger" type="button" @click="removeVariable(i)" /></td>
              </tr>
            </tbody>
          </table>
          <Button type="button" text size="small" icon="pi pi-plus" :label="t('wiki.templates.addVariable')" @click="addVariable" />
        </details>
        <Button type="submit" :label="t('common.save')" />
      </form>
    </Dialog>

    <Dialog v-model:visible="tplHistoryOpen" modal :header="t('wiki.templates.versionHistory.title')" :style="{ inlineSize: 'min(40rem, 95vw)' }">
      <p v-if="tplHistoryBusy" class="muted">{{ t('common.loading') }}</p>
      <p v-else-if="tplRevisions.length === 0" class="muted">{{ t('wiki.templates.versionHistory.empty') }}</p>
      <ul v-else class="tpl-revisions">
        <li v-for="rev in tplRevisions" :key="rev.revision">
          <div class="tpl-rev-meta">
            <strong>{{ t('wiki.templates.versionHistory.revision', { n: rev.revision }) }}</strong>
            — {{ rev.name }} · {{ categoryLabel(rev.category) }}
            <span class="muted">{{ fmtTime(rev.savedAt) }} · {{ rev.savedByName || rev.savedBy }}</span>
          </div>
          <Button
            v-if="tplHistoryTpl && canManageTemplate(tplHistoryTpl)"
            text
            size="small"
            :label="t('wiki.templates.versionHistory.restore')"
            :loading="tplHistoryBusy"
            @click="restoreTemplateRevision(rev.revision)"
          />
        </li>
      </ul>
    </Dialog>
  </section>
</template>

<style scoped>
.settings { display: grid; gap: var(--raavi-space-3); max-inline-size: 64rem; }
h1 { margin: 0; font-size: 1.4rem; }
.head { display: flex; align-items: center; justify-content: space-between; gap: var(--raavi-space-3); flex-wrap: wrap; }
.form { display: grid; gap: var(--raavi-space-2); max-inline-size: 36rem; }
.form.wide { max-inline-size: none; }
.row { display: flex; gap: var(--raavi-space-2); flex-wrap: wrap; }
.muted { color: var(--raavi-text-muted); }
.save { margin-block-start: var(--raavi-space-3); }
.templates { list-style: none; padding: 0; margin: var(--raavi-space-3) 0 0; display: grid; gap: var(--raavi-space-1); }
.templates li { display: flex; align-items: center; gap: var(--raavi-space-2); flex-wrap: wrap; }
.grow { flex: 1; min-inline-size: 8rem; }
.tpl-toolbar { display: flex; align-items: center; gap: var(--raavi-space-2); flex-wrap: wrap; margin-block-end: var(--raavi-space-2); }
.tpl-group-title { margin: var(--raavi-space-3) 0 var(--raavi-space-1); font-size: 0.95rem; color: var(--raavi-text-muted); }
.tpl-badge { font-size: 0.75rem; color: var(--raavi-text-muted); border: 1px solid var(--raavi-border); border-radius: var(--raavi-radius-sm); padding-inline: var(--raavi-space-1); }
.tpl-revisions { list-style: none; padding: 0; margin: 0; display: grid; gap: var(--raavi-space-2); }
.tpl-revisions li { display: flex; align-items: flex-start; justify-content: space-between; gap: var(--raavi-space-2); }
.tpl-rev-meta { display: grid; gap: 2px; font-size: 0.9rem; }
.tpl-vars-section { margin-block-start: var(--raavi-space-2); }
.tpl-vars-table { border-collapse: collapse; inline-size: 100%; font-size: 0.85rem; }
.tpl-vars-table th, .tpl-vars-table td { padding: 4px 6px; border-bottom: 1px solid var(--raavi-border); vertical-align: middle; }
</style>

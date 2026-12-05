<script setup lang="ts">
import { onMounted, ref } from 'vue'
import { useI18n } from 'vue-i18n'
import { useToast } from 'primevue/usetoast'
import { useConfirm } from 'primevue/useconfirm'
import Button from 'primevue/button'
import Dialog from 'primevue/dialog'
import InputText from 'primevue/inputtext'
import InputNumber from 'primevue/inputnumber'
import Textarea from 'primevue/textarea'
import Checkbox from 'primevue/checkbox'
import { handoffApi, type HandoffProvider, type UpsertHandoffProvider } from '@/modules/handoff/api/handoff'
import { errorMessage } from '@/core/api/errors'

const { t, te } = useI18n()
const toast = useToast()
const confirm = useConfirm()
const rows = ref<HandoffProvider[]>([])
const loading = ref(true)
const reordering = ref(false)
const draggingId = ref<string | null>(null)
const dropHint = ref<{ index: number; where: 'before' | 'after' } | null>(null)
const dialog = ref(false)
const editId = ref<string | null>(null)
const form = ref<UpsertHandoffProvider>({
  name: '',
  displayName: '',
  description: '',
  baseUrl: '',
  icon: '',
  isEnabled: true,
  isDefault: false,
  openMode: 'NewTab',
})
const busy = ref(false)

const fail = (e: unknown) => toast.add({ severity: 'error', summary: errorMessage(e, t, te), life: 6000 })

async function load() {
  loading.value = true
  try {
    rows.value = await handoffApi.adminList()
  } catch (e) {
    fail(e)
  } finally {
    loading.value = false
  }
}

function openNew() {
  editId.value = null
  form.value = { name: '', displayName: '', description: '', baseUrl: '', icon: 'pi pi-external-link', isEnabled: true, isDefault: false, openMode: 'NewTab', sortOrder: undefined }
  dialog.value = true
}

function openEdit(r: HandoffProvider) {
  if (r.isInstallationDefault) {
    toast.add({ severity: 'info', summary: t('handoff.admin.installOverrideHint'), life: 5000 })
    return
  }
  editId.value = r.id
  form.value = {
    name: r.name,
    displayName: r.displayName,
    description: r.description,
    baseUrl: r.baseUrl,
    icon: r.icon,
    isEnabled: r.isEnabled,
    sortOrder: r.sortOrder,
    isDefault: r.isDefault,
    openMode: 'NewTab',
  }
  dialog.value = true
}

async function save() {
  busy.value = true
  try {
    if (editId.value) await handoffApi.adminUpdate(editId.value, form.value)
    else await handoffApi.adminCreate(form.value)
    dialog.value = false
    await load()
    toast.add({ severity: 'success', summary: t('handoff.admin.saved'), life: 3000 })
  } catch (e) {
    fail(e)
  } finally {
    busy.value = false
  }
}

function isTenantRow(r: HandoffProvider) {
  return !r.isInstallationDefault
}

const tenantRowCount = () => rows.value.filter(isTenantRow).length

async function persistSortOrder() {
  if (reordering.value || busy.value) return
  const orderedIds = rows.value.filter(isTenantRow).map((r) => r.id)
  if (orderedIds.length < 2) return
  reordering.value = true
  try {
    const result = await handoffApi.adminReorder({ orderedIds })
    if (result.updated > 0) {
      await load()
      toast.add({ severity: 'success', summary: t('handoff.admin.orderSaved'), life: 3000 })
    }
  } catch (e) {
    fail(e)
    await load()
  } finally {
    reordering.value = false
  }
}

function onHandleDragStart(e: DragEvent, r: HandoffProvider) {
  if (reordering.value || loading.value || tenantRowCount() < 2 || !isTenantRow(r)) return
  draggingId.value = r.id
  e.dataTransfer?.setData('text/plain', r.id)
  if (e.dataTransfer) e.dataTransfer.effectAllowed = 'move'
}

function clearDrag() {
  draggingId.value = null
  dropHint.value = null
}

function onRowDragOver(e: DragEvent, index: number) {
  if (!draggingId.value) return
  e.preventDefault()
  const row = e.currentTarget as HTMLElement
  const rect = row.getBoundingClientRect()
  const where = e.clientY < rect.top + rect.height / 2 ? 'before' : 'after'
  dropHint.value = { index, where }
}

function rowDropClass(index: number) {
  const h = dropHint.value
  if (!h || h.index !== index) return ''
  return h.where === 'before' ? 'drop-before' : 'drop-after'
}

async function onRowDrop(e: DragEvent) {
  e.preventDefault()
  const id = draggingId.value
  const hint = dropHint.value
  clearDrag()
  if (!id || !hint) return
  let targetIndex = hint.index + (hint.where === 'after' ? 1 : 0)
  const fromIndex = rows.value.findIndex((r) => r.id === id)
  if (fromIndex < 0) return
  if (fromIndex < targetIndex) targetIndex -= 1
  if (fromIndex === targetIndex) return
  const next = [...rows.value]
  const [item] = next.splice(fromIndex, 1)
  next.splice(targetIndex, 0, item!)
  rows.value = next
  await persistSortOrder()
}

function askRemove(r: HandoffProvider) {
  if (r.isInstallationDefault) return
  confirm.require({
    header: t('common.confirmTitle'),
    message: t('handoff.admin.confirmDelete', { name: r.displayName }),
    acceptLabel: t('common.yes'),
    rejectLabel: t('common.no'),
    accept: () => void removeRow(r),
  })
}

async function removeRow(r: HandoffProvider) {
  busy.value = true
  try {
    await handoffApi.adminDelete(r.id)
    await load()
    toast.add({ severity: 'success', summary: t('handoff.admin.deleted'), life: 3000 })
  } catch (e) {
    fail(e)
  } finally {
    busy.value = false
  }
}

onMounted(() => void load())
</script>

<template>
  <section class="page" data-testid="handoff-providers-admin">
    <header class="page-head">
      <h1>{{ t('handoff.admin.title') }}</h1>
      <Button icon="pi pi-plus" :label="t('handoff.admin.add')" @click="openNew" />
    </header>
    <p class="muted">{{ t('handoff.admin.intro') }}</p>
    <p v-if="tenantRowCount() > 1" class="muted small">{{ t('handoff.admin.reorderHint') }}</p>
    <p v-if="loading" class="muted">{{ t('common.loading') }}</p>
    <div v-else class="table-wrap" role="region" :aria-busy="reordering" :aria-label="t('handoff.admin.title')">
      <table class="data-table" data-testid="handoff-provider-table">
        <thead>
          <tr>
            <th class="col-handle" scope="col"><span class="visually-hidden">{{ t('handoff.admin.sortOrder') }}</span></th>
            <th scope="col">{{ t('handoff.admin.displayName') }}</th>
            <th scope="col">{{ t('handoff.admin.name') }}</th>
            <th scope="col">{{ t('handoff.admin.baseUrl') }}</th>
            <th scope="col" class="col-numeric">{{ t('handoff.admin.sortOrder') }}</th>
            <th scope="col">{{ t('handoff.admin.enabled') }}</th>
            <th scope="col" class="col-actions">{{ t('common.actions') }}</th>
          </tr>
        </thead>
        <tbody>
          <tr
            v-for="(r, index) in rows"
            :key="r.id"
            :class="rowDropClass(index)"
            data-testid="handoff-provider-row"
            @dragover="onRowDragOver($event, index)"
            @drop="onRowDrop"
          >
            <td class="col-handle">
              <button
                v-if="isTenantRow(r)"
                type="button"
                class="drag-handle"
                :draggable="tenantRowCount() > 1 && !reordering"
                :aria-label="t('handoff.admin.dragHandle', { name: r.displayName })"
                :disabled="tenantRowCount() < 2 || reordering"
                data-testid="handoff-drag-handle"
                @dragstart="onHandleDragStart($event, r)"
                @dragend="clearDrag"
              >
                <i class="pi pi-bars" aria-hidden="true" />
              </button>
            </td>
            <td dir="auto">
              {{ r.displayName }}
              <span v-if="r.isInstallationDefault" class="pill">{{ t('handoff.admin.installationDefault') }}</span>
            </td>
            <td dir="ltr">{{ r.name }}</td>
            <td dir="ltr">{{ r.baseUrl }}</td>
            <td class="col-numeric">{{ r.sortOrder }}</td>
            <td>{{ r.isEnabled ? t('common.yes') : t('common.no') }}</td>
            <td class="col-actions">
              <Button
                icon="pi pi-pencil"
                text
                rounded
                :aria-label="t('common.edit')"
                :disabled="reordering"
                @click="openEdit(r)"
              />
              <Button
                v-if="isTenantRow(r)"
                icon="pi pi-trash"
                text
                rounded
                severity="danger"
                :aria-label="t('common.delete')"
                :disabled="reordering"
                data-testid="handoff-delete"
                @click="askRemove(r)"
              />
            </td>
          </tr>
        </tbody>
      </table>
      <p v-if="!rows.length" class="muted">{{ t('handoff.admin.empty') }}</p>
    </div>
    <Dialog v-model:visible="dialog" modal :header="editId ? t('handoff.admin.edit') : t('handoff.admin.add')" :style="{ inlineSize: 'min(28rem, 95vw)' }">
      <form class="form" @submit.prevent="save">
        <label>{{ t('handoff.admin.name') }}<InputText v-model="form.name" dir="ltr" required /></label>
        <label>{{ t('handoff.admin.displayName') }}<InputText v-model="form.displayName" required /></label>
        <label>{{ t('handoff.admin.baseUrl') }}<InputText v-model="form.baseUrl" dir="ltr" required /></label>
        <label>{{ t('handoff.admin.icon') }}<InputText v-model="form.icon" dir="ltr" /></label>
        <label>{{ t('handoff.admin.description') }}<Textarea v-model="form.description" rows="2" auto-resize /></label>
        <label>{{ t('handoff.admin.sortOrder') }}<InputNumber v-model="form.sortOrder" :min="0" :max="9999" :use-grouping="false" show-buttons input-id="ho-sort" /></label>
        <p class="checks">
          <Checkbox v-model="form.isEnabled" input-id="ho-en" binary /><label for="ho-en">{{ t('handoff.admin.enabled') }}</label>
          <Checkbox v-model="form.isDefault" input-id="ho-def" binary /><label for="ho-def">{{ t('handoff.admin.default') }}</label>
        </p>
        <Button type="submit" :label="t('common.save')" :loading="busy" />
      </form>
    </Dialog>
  </section>
</template>

<style scoped>
.page { display: grid; gap: var(--raavi-space-3); max-inline-size: 52rem; }
.page-head { display: flex; justify-content: space-between; align-items: center; flex-wrap: wrap; gap: var(--raavi-space-2); }
h1 { margin: 0; font-size: 1.5rem; }
.muted { color: var(--raavi-text-muted); margin: 0; }
.form { display: grid; gap: var(--raavi-space-2); }
.checks { display: flex; gap: var(--raavi-space-3); align-items: center; flex-wrap: wrap; margin: 0; }
.small { font-size: 0.9rem; }
.table-wrap { overflow-x: auto; border: 1px solid var(--raavi-border); border-radius: var(--raavi-radius-sm); }
.data-table { width: 100%; border-collapse: collapse; font-size: 0.9rem; }
.data-table th, .data-table td { padding: var(--raavi-space-2); text-align: start; border-block-end: 1px solid var(--raavi-border); vertical-align: middle; }
.data-table th { background: var(--raavi-surface-muted, color-mix(in srgb, var(--raavi-border) 30%, transparent)); font-weight: 600; }
.data-table tbody tr:last-child td { border-block-end: none; }
.data-table tbody tr.drop-before { box-shadow: inset 0 2px 0 0 var(--p-primary-color); }
.data-table tbody tr.drop-after { box-shadow: inset 0 -2px 0 0 var(--p-primary-color); }
.col-handle { inline-size: 2.5rem; }
.col-numeric { inline-size: 4rem; text-align: end; }
.col-actions { inline-size: 6rem; white-space: nowrap; }
.drag-handle {
  display: inline-flex;
  align-items: center;
  justify-content: center;
  padding: var(--raavi-space-1);
  border: none;
  border-radius: var(--raavi-radius-sm);
  background: transparent;
  color: var(--raavi-text-muted);
  cursor: grab;
}
.drag-handle:disabled { cursor: not-allowed; opacity: 0.4; }
.drag-handle:not(:disabled):hover { background: color-mix(in srgb, var(--p-primary-color) 12%, transparent); color: var(--p-primary-color); }
.drag-handle:active { cursor: grabbing; }
.pill {
  margin-inline-start: var(--raavi-space-2);
  font-size: 0.75rem;
  padding: 0.1rem 0.4rem;
  border-radius: var(--raavi-radius-sm);
  background: color-mix(in srgb, var(--p-primary-color) 12%, transparent);
  color: var(--raavi-text-muted);
  white-space: nowrap;
}
.visually-hidden {
  position: absolute;
  inline-size: 1px;
  block-size: 1px;
  padding: 0;
  margin: -1px;
  overflow: hidden;
  clip: rect(0, 0, 0, 0);
  border: 0;
}
</style>
<script setup lang="ts">
import { computed, onMounted, ref } from 'vue'
import { useI18n } from 'vue-i18n'
import { useConfirm } from 'primevue/useconfirm'
import { useToast } from 'primevue/usetoast'
import Button from 'primevue/button'
import Dialog from 'primevue/dialog'
import InputText from 'primevue/inputtext'
import Select from 'primevue/select'
import DataTable from 'primevue/datatable'
import Column from 'primevue/column'
import { messagingApi, type MessagingConnector, type MessagingKind } from '@/core/api/integrations'
import { errorMessage } from '@/core/api/errors'

const { t, te } = useI18n()
const toast = useToast()
const confirm = useConfirm()

const kinds = ref<MessagingKind[]>(['Teams', 'GoogleChat'])
const list = ref<MessagingConnector[]>([])
const editing = ref(false)
const editingItem = ref<MessagingConnector | null>(null)
const saving = ref(false)
const form = ref({ name: '', kind: 'Teams' as MessagingKind, webhookUrl: '', enabled: true })

const fail = (e: unknown) => toast.add({ severity: 'error', summary: errorMessage(e, t, te), life: 6000 })
const kindLabel = (k: MessagingKind) => (te(`messaging.kinds.${k}`) ? t(`messaging.kinds.${k}`) : k)
const kindOptions = computed(() => kinds.value.map((k) => ({ value: k, label: kindLabel(k) })))
const valid = computed(() => form.value.name.trim() !== '' && form.value.webhookUrl.trim() !== '')

async function load() {
  try {
    const [items, catalog] = await Promise.all([messagingApi.list(), messagingApi.catalog()])
    list.value = items
    kinds.value = (catalog.kinds as MessagingKind[]).filter((k) => k === 'Teams' || k === 'GoogleChat')
  } catch (e) {
    fail(e)
  }
}
onMounted(load)

function openEditor(c: MessagingConnector | null) {
  editingItem.value = c
  form.value = c
    ? { name: c.name, kind: c.kind, webhookUrl: '', enabled: c.enabled }
    : { name: '', kind: 'Teams', webhookUrl: '', enabled: true }
  editing.value = true
}

async function save() {
  if (!valid.value) return
  saving.value = true
  const f = form.value
  const body = { name: f.name.trim(), kind: f.kind, webhookUrl: f.webhookUrl.trim(), enabled: f.enabled }
  try {
    if (editingItem.value) await messagingApi.update(editingItem.value, { ...body, webhookUrl: body.webhookUrl || undefined })
    else await messagingApi.create(body)
    editing.value = false
    await load()
  } catch (e) {
    fail(e)
  } finally {
    saving.value = false
  }
}

function remove(c: MessagingConnector) {
  confirm.require({
    header: t('common.confirmTitle'),
    message: t('messaging.confirmDelete', { name: c.name }),
    acceptLabel: t('common.yes'),
    rejectLabel: t('common.no'),
    accept: async () => {
      try {
        await messagingApi.remove(c.id)
        await load()
      } catch (e) {
        fail(e)
      }
    },
  })
}
</script>

<template>
  <section class="page">
    <header class="page-head">
      <h1>{{ t('messaging.title') }}</h1>
      <Button icon="pi pi-plus" :label="t('messaging.create')" @click="openEditor(null)" />
    </header>
    <p class="muted">{{ t('messaging.intro') }}</p>

    <DataTable :value="list" data-key="id" size="small" striped-rows>
      <template #empty>{{ t('common.empty') }}</template>
      <Column field="name" :header="t('messaging.name')" />
      <Column :header="t('messaging.kind')">
        <template #body="{ data }">{{ kindLabel(data.kind) }}</template>
      </Column>
      <Column :header="t('messaging.enabled')">
        <template #body="{ data }">{{ data.enabled ? t('common.yes') : t('common.no') }}</template>
      </Column>
      <Column :header="t('common.actions')">
        <template #body="{ data }">
          <Button text size="small" :label="t('common.edit')" @click="openEditor(data)" />
          <Button text size="small" severity="danger" :label="t('common.delete')" @click="remove(data)" />
        </template>
      </Column>
    </DataTable>

    <Dialog v-model:visible="editing" modal :header="editingItem ? t('common.edit') : t('messaging.create')" :style="{ inlineSize: 'min(32rem, 95vw)' }">
      <div class="form-stack">
        <label>{{ t('messaging.name') }}</label>
        <InputText v-model="form.name" />
        <label>{{ t('messaging.kind') }}</label>
        <Select v-model="form.kind" :options="kindOptions" option-label="label" option-value="value" />
        <label>{{ t('messaging.webhookUrl') }}</label>
        <InputText v-model="form.webhookUrl" type="url" :placeholder="editingItem ? t('messaging.webhookPlaceholderEdit') : ''" />
        <label class="checkbox-row">
          <input v-model="form.enabled" type="checkbox" />
          {{ t('messaging.enabled') }}
        </label>
      </div>
      <template #footer>
        <Button :label="t('common.cancel')" text @click="editing = false" />
        <Button :label="t('common.save')" :loading="saving" :disabled="!valid" @click="save" />
      </template>
    </Dialog>
  </section>
</template>

<style scoped>
.page {
  max-inline-size: 56rem;
  margin-inline: auto;
  display: grid;
  gap: var(--raavi-space-4);
}
.page-head {
  display: flex;
  flex-wrap: wrap;
  align-items: center;
  justify-content: space-between;
  gap: var(--raavi-space-3);
}
.page-head h1 {
  margin: 0;
  font-size: 1.35rem;
}
.muted {
  color: var(--raavi-text-muted);
  margin: 0;
}
.form-stack {
  display: grid;
  gap: var(--raavi-space-2);
  min-inline-size: min(28rem, 90vw);
}
.form-stack label {
  font-weight: 600;
  font-size: 0.9rem;
}
.checkbox-row {
  display: flex;
  align-items: center;
  gap: var(--raavi-space-2);
  font-weight: normal;
}
</style>
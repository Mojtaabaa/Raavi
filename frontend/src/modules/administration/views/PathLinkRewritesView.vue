<script setup lang="ts">
import { onMounted, ref } from 'vue'
import { useI18n } from 'vue-i18n'
import { useToast } from 'primevue/usetoast'
import Button from 'primevue/button'
import DataTable from 'primevue/datatable'
import Column from 'primevue/column'
import Dialog from 'primevue/dialog'
import InputText from 'primevue/inputtext'
import { api } from '@/core/api/http'
import { errorMessage } from '@/core/api/errors'
import { invalidatePathRewrites } from '@/modules/editor/pathRewrites'

type Rule = { id: string; prefix: string; baseUrl: string; sortOrder: number }

const { t, te } = useI18n()
const toast = useToast()
const rows = ref<Rule[]>([])
const loading = ref(true)
const dialog = ref(false)
const editId = ref<string | null>(null)
const prefix = ref('')
const baseUrl = ref('')
const busy = ref(false)

const fail = (e: unknown) => toast.add({ severity: 'error', summary: errorMessage(e, t, te), life: 6000 })

async function load() {
  loading.value = true
  try {
    rows.value = await api<Rule[]>('GET', '/tenant/path-link-rewrites')
  } catch (e) {
    fail(e)
  } finally {
    loading.value = false
  }
}

function openNew() {
  editId.value = null
  prefix.value = ''
  baseUrl.value = ''
  dialog.value = true
}

function openEdit(r: Rule) {
  editId.value = r.id
  prefix.value = r.prefix
  baseUrl.value = r.baseUrl
  dialog.value = true
}

async function save() {
  busy.value = true
  try {
    const body = { prefix: prefix.value.trim(), baseUrl: baseUrl.value.trim() }
    if (editId.value) {
      await api('PUT', `/tenant/path-link-rewrites/${encodeURIComponent(editId.value)}`, body)
    } else {
      await api('POST', '/tenant/path-link-rewrites', body)
    }
    invalidatePathRewrites()
    dialog.value = false
    await load()
    toast.add({ severity: 'success', summary: t('pathRewrites.saved'), life: 3000 })
  } catch (e) {
    fail(e)
  } finally {
    busy.value = false
  }
}

async function removeRow(r: Rule) {
  busy.value = true
  try {
    await api('DELETE', `/tenant/path-link-rewrites/${encodeURIComponent(r.id)}`)
    invalidatePathRewrites()
    await load()
  } catch (e) {
    fail(e)
  } finally {
    busy.value = false
  }
}

onMounted(() => void load())
</script>

<template>
  <section class="page" data-testid="path-link-rewrites">
    <header class="page-head">
      <h1>{{ t('pathRewrites.title') }}</h1>
      <Button icon="pi pi-plus" :label="t('pathRewrites.add')" @click="openNew" />
    </header>
    <p class="muted">{{ t('pathRewrites.intro') }}</p>
    <DataTable :value="rows" :loading="loading" data-key="id" size="small">
      <Column field="prefix" :header="t('pathRewrites.prefix')" />
      <Column field="baseUrl" :header="t('pathRewrites.baseUrl')">
        <template #body="{ data }"><span dir="ltr">{{ data.baseUrl }}</span></template>
      </Column>
      <Column :header="t('common.actions')" style="width: 8rem">
        <template #body="{ data }">
          <Button icon="pi pi-pencil" text rounded :aria-label="t('common.edit')" @click="openEdit(data)" />
          <Button icon="pi pi-trash" text rounded severity="danger" :aria-label="t('common.delete')" @click="removeRow(data)" />
        </template>
      </Column>
    </DataTable>

    <Dialog v-model:visible="dialog" modal :header="editId ? t('pathRewrites.edit') : t('pathRewrites.add')" :style="{ inlineSize: 'min(28rem, 95vw)' }">
      <form class="form" @submit.prevent="save">
        <label for="rw-prefix">{{ t('pathRewrites.prefix') }}</label>
        <InputText id="rw-prefix" v-model="prefix" dir="ltr" placeholder="vianna" required />
        <small class="muted">{{ t('pathRewrites.prefixHelp') }}</small>
        <label for="rw-base">{{ t('pathRewrites.baseUrl') }}</label>
        <InputText id="rw-base" v-model="baseUrl" dir="ltr" placeholder="https://svn.example.com" required />
        <Button type="submit" :label="t('common.save')" :loading="busy" :disabled="!prefix.trim() || !baseUrl.trim()" />
      </form>
    </Dialog>
  </section>
</template>

<style scoped>
.page { display: grid; gap: var(--raavi-space-3); max-inline-size: 48rem; }
.page-head { display: flex; justify-content: space-between; align-items: center; flex-wrap: wrap; gap: var(--raavi-space-2); }
h1 { margin: 0; font-size: 1.5rem; }
.muted { color: var(--raavi-text-muted); margin: 0; }
.form { display: grid; gap: var(--raavi-space-2); }
</style>
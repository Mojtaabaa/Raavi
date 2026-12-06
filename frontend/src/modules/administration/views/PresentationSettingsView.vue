<script setup lang="ts">
import { onMounted, ref } from 'vue'
import { useI18n } from 'vue-i18n'
import { useToast } from 'primevue/usetoast'
import Button from 'primevue/button'
import InputText from 'primevue/inputtext'
import Textarea from 'primevue/textarea'
import Select from 'primevue/select'
import Message from 'primevue/message'
import { api } from '@/core/api/http'
import { errorMessage } from '@/core/api/errors'
import { useHostStore } from '@/stores/host'
import type { TenantPublicPresentation } from '@/core/api/hostContext'
import { normalizePresentation } from '@/core/runtime/tenantPresentation'

const { t, te } = useI18n()
const toast = useToast()
const host = useHostStore()

type Form = TenantPublicPresentation

const form = ref<Form>({
  pageBodyExtraClass: null,
  pageBodyDirection: 'auto',
  pageBodyExtraCss: null,
  googleAnalyticsMeasurementId: null,
})
const saving = ref(false)
const loading = ref(true)
const loadFailed = ref(false)

const directions = [
  { value: 'auto', labelKey: 'presentation.direction.auto' },
  { value: 'rtl', labelKey: 'presentation.direction.rtl' },
  { value: 'ltr', labelKey: 'presentation.direction.ltr' },
] as const

onMounted(() => void reload())

async function reload() {
  loading.value = true
  loadFailed.value = false
  try {
    const p = await api<Form>('GET', '/tenant/presentation')
    form.value = normalizePresentation(p)
  } catch (e) {
    loadFailed.value = true
    toast.add({ severity: 'error', summary: errorMessage(e, t, te), life: 5000 })
  } finally {
    loading.value = false
  }
}

async function save() {
  saving.value = true
  try {
    const body = {
      pageBodyExtraClass: form.value.pageBodyExtraClass?.trim() || null,
      pageBodyDirection: form.value.pageBodyDirection,
      pageBodyExtraCss: form.value.pageBodyExtraCss?.trim() || null,
      googleAnalyticsMeasurementId: form.value.googleAnalyticsMeasurementId?.trim() || null,
    }
    const p = await api<Form>('PUT', '/tenant/presentation', body)
    form.value = normalizePresentation(p)
    const ctx = host.context
    if (ctx?.kind === 'tenant') {
      ctx.tenant.presentation = normalizePresentation(p)
    }
    toast.add({ severity: 'success', summary: t('presentation.saved'), life: 3000 })
  } catch (e) {
    toast.add({ severity: 'error', summary: errorMessage(e, t, te), life: 5000 })
  } finally {
    saving.value = false
  }
}
</script>

<template>
  <section class="page" data-testid="presentation-settings">
    <h1>{{ t('presentation.title') }}</h1>
    <p class="muted">{{ t('presentation.intro') }}</p>
    <Message v-if="loadFailed" severity="error" :closable="false">
      {{ t('presentation.loadFailed') }}
      <Button type="button" class="retry" size="small" text :label="t('common.retry')" @click="reload" />
    </Message>
    <form class="form panel" :class="{ loading }" @submit.prevent="save">
      <label for="p-dir">{{ t('presentation.direction.label') }}</label>
      <Select
        v-model="form.pageBodyDirection"
        input-id="p-dir"
        :options="directions.map((d) => ({ value: d.value, label: t(d.labelKey) }))"
        option-label="label"
        option-value="value"
        data-testid="presentation-direction"
      />
      <label for="p-class">{{ t('presentation.extraClass') }}</label>
      <InputText id="p-class" v-model="form.pageBodyExtraClass" dir="ltr" maxlength="128" :placeholder="t('presentation.extraClassPlaceholder')" data-testid="presentation-class" />
      <label for="p-css">{{ t('presentation.extraCss') }}</label>
      <Textarea id="p-css" v-model="form.pageBodyExtraCss" dir="ltr" rows="8" auto-resize :placeholder="t('presentation.extraCssPlaceholder')" data-testid="presentation-css" />
      <p class="hint muted">{{ t('presentation.extraCssHint') }}</p>
      <label for="p-ga">{{ t('presentation.analytics') }}</label>
      <InputText id="p-ga" v-model="form.googleAnalyticsMeasurementId" dir="ltr" maxlength="32" placeholder="G-XXXXXXXXXX" data-testid="presentation-ga" />
      <p class="hint muted">{{ t('presentation.analyticsHint') }}</p>
      <p v-if="loading" class="muted" role="status">{{ t('common.loading') }}</p>
      <Button type="submit" :label="t('common.save')" :loading="saving || loading" :disabled="loading" data-testid="presentation-save" />
    </form>
  </section>
</template>

<style scoped>
.page { max-inline-size: 42rem; margin-inline: auto; display: grid; gap: var(--raavi-space-3); }
h1 { margin: 0; font-size: 1.4rem; }
.form { display: grid; gap: var(--raavi-space-2); }
label { font-weight: 600; font-size: 0.9rem; }
.muted { color: var(--raavi-text-muted); margin: 0; }
.hint { font-size: 0.85rem; }
.panel { padding: var(--raavi-space-4); border: 1px solid var(--raavi-border); border-radius: var(--raavi-radius-md); background: var(--raavi-surface); }
.panel.loading { opacity: 0.65; pointer-events: none; }
.retry { margin-inline-start: var(--raavi-space-2); }
</style>
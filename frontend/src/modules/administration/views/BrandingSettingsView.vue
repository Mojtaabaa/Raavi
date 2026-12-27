<script setup lang="ts">
import { onMounted, ref, computed } from 'vue'
import { useI18n } from 'vue-i18n'
import { useToast } from 'primevue/usetoast'
import Button from 'primevue/button'
import InputText from 'primevue/inputtext'
import Textarea from 'primevue/textarea'
import { api, apiUpload } from '@/core/api/http'
import { apiUrl } from '@/core/runtime/base'
import { errorMessage } from '@/core/api/errors'
import { useHostStore } from '@/stores/host'
import { applyBranding, isHexColor } from '@/core/theme/branding'
import type { TenantBranding } from '@/core/api/hostContext'

/** Administration → Branding: workspace primary color, welcome message, and logo (ADR-053). */
const { t, te } = useI18n()
const toast = useToast()
const host = useHostStore()

type Form = { primaryColor: string; secondaryColor: string; welcomeMessageFa: string; welcomeMessageEn: string }

const form = ref<Form>({ primaryColor: '', secondaryColor: '', welcomeMessageFa: '', welcomeMessageEn: '' })
const logoVersion = ref(0)
const saving = ref(false)
const uploadingLogo = ref(false)
const removingLogo = ref(false)
const logoInput = ref<HTMLInputElement | null>(null)

const logoUrl = computed(() => logoVersion.value > 0 ? apiUrl(`/host/logo?v=${logoVersion.value}`) : null)

onMounted(async () => {
  try {
    const b = await api<TenantBranding>('GET', '/tenant/branding')
    form.value = {
      primaryColor: b.primaryColor ?? '',
      secondaryColor: b.secondaryColor ?? '',
      welcomeMessageFa: b.welcomeMessageFa ?? '',
      welcomeMessageEn: b.welcomeMessageEn ?? '',
    }
    logoVersion.value = b.logoVersion ?? 0
  } catch (e) {
    toast.add({ severity: 'error', summary: errorMessage(e, t, te), life: 5000 })
  }
})

async function save() {
  saving.value = true
  try {
    const body = {
      primaryColor: form.value.primaryColor.trim() || null,
      secondaryColor: form.value.secondaryColor.trim() || null,
      welcomeMessageFa: form.value.welcomeMessageFa.trim() || null,
      welcomeMessageEn: form.value.welcomeMessageEn.trim() || null,
    }
    const b = await api<TenantBranding>('PUT', '/tenant/branding', body)
    form.value = {
      primaryColor: b.primaryColor ?? '',
      secondaryColor: b.secondaryColor ?? '',
      welcomeMessageFa: b.welcomeMessageFa ?? '',
      welcomeMessageEn: b.welcomeMessageEn ?? '',
    }
    const ctx = host.context
    if (ctx?.kind === 'tenant') {
      ctx.tenant.branding = b
      applyBranding(b)
    }
    toast.add({ severity: 'success', summary: t('branding.saved'), life: 3000 })
  } catch (e) {
    toast.add({ severity: 'error', summary: errorMessage(e, t, te), life: 5000 })
  } finally {
    saving.value = false
  }
}

function pickLogo() {
  logoInput.value?.click()
}

async function onLogoChosen(event: Event) {
  const file = (event.target as HTMLInputElement).files?.[0]
  if (!file) return
  ;(event.target as HTMLInputElement).value = ''
  uploadingLogo.value = true
  try {
    const fd = new FormData()
    fd.append('file', file)
    const res = await apiUpload<{ version: number }>('/tenant/branding/logo', fd, 'PUT')
    logoVersion.value = res.version
    const ctx = host.context
    if (ctx?.kind === 'tenant') ctx.tenant.branding.logoVersion = res.version
    toast.add({ severity: 'success', summary: t('branding.logoUploaded'), life: 3000 })
  } catch (e) {
    toast.add({ severity: 'error', summary: errorMessage(e, t, te), life: 5000 })
  } finally {
    uploadingLogo.value = false
  }
}

async function removeLogo() {
  removingLogo.value = true
  try {
    await api('DELETE', '/tenant/branding/logo')
    logoVersion.value = 0
    const ctx = host.context
    if (ctx?.kind === 'tenant') ctx.tenant.branding.logoVersion = 0
    toast.add({ severity: 'success', summary: t('branding.logoRemoved'), life: 3000 })
  } catch (e) {
    toast.add({ severity: 'error', summary: errorMessage(e, t, te), life: 5000 })
  } finally {
    removingLogo.value = false
  }
}
</script>

<template>
  <section class="page" data-testid="branding-settings">
    <h1>{{ t('branding.title') }}</h1>
    <p class="muted">{{ t('branding.intro') }}</p>

    <!-- Colors & welcome message -->
    <form class="form" @submit.prevent="save">
      <label for="b-primary">{{ t('branding.primaryColor') }}</label>
      <div class="color-row">
        <input id="b-primary-picker" type="color" class="color-swatch" :value="isHexColor(form.primaryColor) ? form.primaryColor : '#3b82f6'" @input="form.primaryColor = ($event.target as HTMLInputElement).value" aria-hidden="true" tabindex="-1" />
        <InputText
          id="b-primary"
          v-model="form.primaryColor"
          dir="ltr"
          maxlength="7"
          placeholder="#3b82f6"
          data-testid="branding-primary"
        />
      </div>
      <p class="hint muted">{{ t('branding.primaryColorHint') }}</p>

      <label for="b-secondary">{{ t('branding.secondaryColor') }}</label>
      <div class="color-row">
        <input id="b-secondary-picker" type="color" class="color-swatch" :value="isHexColor(form.secondaryColor) ? form.secondaryColor : '#6366f1'" @input="form.secondaryColor = ($event.target as HTMLInputElement).value" aria-hidden="true" tabindex="-1" />
        <InputText
          id="b-secondary"
          v-model="form.secondaryColor"
          dir="ltr"
          maxlength="7"
          placeholder="#6366f1"
          data-testid="branding-secondary"
        />
      </div>
      <p class="hint muted">{{ t('branding.secondaryColorHint') }}</p>

      <label for="b-welcome-fa">{{ t('branding.welcomeFa') }}</label>
      <Textarea
        id="b-welcome-fa"
        v-model="form.welcomeMessageFa"
        rows="3"
        auto-resize
        :placeholder="t('branding.welcomePlaceholder')"
        data-testid="branding-welcome-fa"
      />

      <label for="b-welcome-en">{{ t('branding.welcomeEn') }}</label>
      <Textarea
        id="b-welcome-en"
        v-model="form.welcomeMessageEn"
        dir="ltr"
        rows="3"
        auto-resize
        :placeholder="t('branding.welcomePlaceholder')"
        data-testid="branding-welcome-en"
      />

      <Button type="submit" :label="t('common.save')" :loading="saving" data-testid="branding-save" />
    </form>

    <!-- Logo section -->
    <section class="logo-section">
      <h2>{{ t('branding.logo') }}</h2>
      <p class="muted hint">{{ t('branding.logoHint') }}</p>
      <div class="logo-row">
        <div v-if="logoUrl" class="logo-preview" :aria-label="t('branding.logoPreview')">
          <img :src="logoUrl" alt="" />
        </div>
        <div v-else class="logo-placeholder" aria-hidden="true">
          <i class="pi pi-image" />
        </div>
        <div class="logo-actions">
          <Button
            :label="t('branding.logoUpload')"
            icon="pi pi-upload"
            severity="secondary"
            :loading="uploadingLogo"
            @click="pickLogo"
            data-testid="branding-logo-upload"
          />
          <Button
            v-if="logoUrl"
            :label="t('branding.logoRemove')"
            icon="pi pi-trash"
            severity="danger"
            outlined
            :loading="removingLogo"
            @click="removeLogo"
            data-testid="branding-logo-remove"
          />
        </div>
      </div>
      <input ref="logoInput" type="file" accept="image/png,image/jpeg,image/webp" class="sr-only" @change="onLogoChosen" />
    </section>
  </section>
</template>

<style scoped>
.page { max-inline-size: 42rem; margin-inline: auto; display: grid; gap: var(--raavi-space-4); }
h1 { margin: 0; font-size: 1.4rem; }
h2 { margin: 0; font-size: 1.1rem; }
.form { display: grid; gap: var(--raavi-space-2); }
label { font-weight: 600; font-size: 0.9rem; }
.muted { color: var(--raavi-text-muted); margin: 0; }
.hint { font-size: 0.85rem; }

.color-row { display: flex; align-items: center; gap: var(--raavi-space-2); }
.color-swatch {
  flex-shrink: 0;
  inline-size: 2.25rem;
  block-size: 2.25rem;
  border: 1px solid var(--raavi-border);
  border-radius: var(--raavi-radius-sm);
  padding: 0.15rem;
  cursor: pointer;
  background: none;
}
.color-row .p-inputtext { flex: 1; }

.logo-section { display: grid; gap: var(--raavi-space-2); }
.logo-row { display: flex; align-items: center; gap: var(--raavi-space-3); flex-wrap: wrap; }
.logo-preview img {
  inline-size: 5rem;
  block-size: 5rem;
  object-fit: contain;
  border: 1px solid var(--raavi-border);
  border-radius: var(--raavi-radius-sm);
  background: var(--raavi-surface-ground);
}
.logo-placeholder {
  inline-size: 5rem;
  block-size: 5rem;
  display: flex;
  align-items: center;
  justify-content: center;
  border: 2px dashed var(--raavi-border);
  border-radius: var(--raavi-radius-sm);
  color: var(--raavi-text-muted);
  font-size: 1.75rem;
}
.logo-actions { display: flex; gap: var(--raavi-space-2); flex-wrap: wrap; }
.sr-only { position: absolute; width: 1px; height: 1px; padding: 0; margin: -1px; overflow: hidden; clip: rect(0,0,0,0); white-space: nowrap; border: 0; }
</style>

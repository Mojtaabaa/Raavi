<script setup lang="ts">
import { onMounted, ref } from 'vue'
import { useI18n } from 'vue-i18n'
import { useToast } from 'primevue/usetoast'
import Select from 'primevue/select'
import Textarea from 'primevue/textarea'
import Checkbox from 'primevue/checkbox'
import Button from 'primevue/button'
import { handoffApi, type HandoffProvider } from '../api/handoff'
import { errorMessage } from '@/core/api/errors'

const { t, te } = useI18n()
const toast = useToast()
const providers = ref<HandoffProvider[]>([])
const preferredId = ref<string | null>(null)
const defaultPrompt = ref('')
const confirmBefore = ref(false)
const loading = ref(true)
const saving = ref(false)

async function load() {
  loading.value = true
  try {
    const [list, pref] = await Promise.all([handoffApi.providers(), handoffApi.preferences()])
    providers.value = list
    preferredId.value = pref.preferredProviderId ?? pref.lastProviderId ?? list.find((p) => p.isDefault)?.id ?? list[0]?.id ?? null
    defaultPrompt.value = pref.defaultPrompt ?? ''
    confirmBefore.value = pref.confirmBeforeTransfer
  } catch (e) {
    toast.add({ severity: 'error', summary: errorMessage(e, t, te), life: 6000 })
  } finally {
    loading.value = false
  }
}

async function save() {
  saving.value = true
  try {
    await handoffApi.updatePreferences({
      preferredProviderId: preferredId.value,
      defaultPrompt: defaultPrompt.value || null,
      confirmBeforeTransfer: confirmBefore.value,
    })
    toast.add({ severity: 'success', summary: t('handoff.profile.saved'), life: 3000 })
  } catch (e) {
    toast.add({ severity: 'error', summary: errorMessage(e, t, te), life: 6000 })
  } finally {
    saving.value = false
  }
}

onMounted(() => void load())
</script>

<template>
  <section class="handoff-prefs" data-testid="handoff-profile-settings">
    <p v-if="loading" class="muted">{{ t('common.loading') }}</p>
    <template v-else-if="providers.length">
      <label>{{ t('handoff.profile.preferred') }}
        <Select v-model="preferredId" :options="providers" option-label="displayName" option-value="id" class="w-full" />
      </label>
      <label>{{ t('handoff.customInstruction') }}
        <Textarea v-model="defaultPrompt" rows="3" class="w-full" auto-resize />
      </label>
      <div class="pref">
        <Checkbox v-model="confirmBefore" input-id="ho-confirm" binary />
        <label for="ho-confirm">{{ t('handoff.profile.confirm') }}</label>
      </div>
      <Button size="small" :label="t('common.save')" :loading="saving" @click="save" />
    </template>
    <p v-else class="muted">{{ t('handoff.errors.noProvider') }}</p>
  </section>
</template>

<style scoped>
.handoff-prefs { display: grid; gap: var(--raavi-space-2); max-inline-size: 28rem; }
.muted { color: var(--raavi-text-muted); margin: 0; }
.pref { display: flex; gap: var(--raavi-space-2); align-items: center; }
label { display: grid; gap: 0.35rem; }
.w-full { inline-size: 100%; }
</style>
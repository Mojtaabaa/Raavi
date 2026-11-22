<script setup lang="ts">
import { computed, ref, watchEffect } from 'vue'
import { useI18n } from 'vue-i18n'
import { useToast } from 'primevue/usetoast'
import Select from 'primevue/select'
import InputText from 'primevue/inputtext'
import Button from 'primevue/button'
import { wikiApi } from '@/core/api/wiki'
import { errorMessage } from '@/core/api/errors'
import { useSpaceContext } from '../spaceContext'

const { t, te } = useI18n()
const toast = useToast()
const ctx = useSpaceContext()

const busy = ref(false)
const direction = ref<'auto' | 'ltr' | 'rtl'>('auto')
const extraClass = ref('')

watchEffect(() => {
  const s = ctx.space.value
  if (!s) return
  direction.value = (s.pageBodyDirection as 'auto' | 'ltr' | 'rtl') ?? 'auto'
  extraClass.value = s.pageBodyExtraClass ?? ''
})

const dirOptions = computed(() => [
  { value: 'auto', label: t('presentation.direction.auto') },
  { value: 'rtl', label: t('presentation.direction.rtl') },
  { value: 'ltr', label: t('presentation.direction.ltr') },
])

async function save() {
  const space = ctx.space.value
  if (!space?.rights.canAdminister) return
  busy.value = true
  try {
    await wikiApi.setSpacePresentation(space.key, ctx.etag.value, {
      pageBodyDirection: direction.value,
      pageBodyExtraClass: extraClass.value.trim() || null,
    })
    await ctx.reloadSpace()
    toast.add({ severity: 'success', summary: t('presentation.saved'), life: 2500 })
  } catch (e) {
    toast.add({ severity: 'error', summary: errorMessage(e, t, te), life: 6000 })
  } finally {
    busy.value = false
  }
}
</script>

<template>
  <div v-if="ctx.space.value" class="pres-panel">
    <p class="muted">{{ t('wiki.spacePresentation.help') }}</p>
    <label for="sp-dir">{{ t('presentation.direction.label') }}</label>
    <Select
      id="sp-dir"
      v-model="direction"
      :options="dirOptions"
      option-label="label"
      option-value="value"
      :disabled="ctx.space.value.status !== 'Active'"
    />
    <label for="sp-class">{{ t('presentation.extraClass') }}</label>
    <InputText
      id="sp-class"
      v-model="extraClass"
      dir="ltr"
      maxlength="128"
      :placeholder="t('presentation.extraClassPlaceholder')"
      :disabled="ctx.space.value.status !== 'Active'"
    />
    <small class="muted">{{ t('wiki.spacePresentation.classHint') }}</small>
    <Button
      class="save"
      :label="t('common.save')"
      :loading="busy"
      :disabled="ctx.space.value.status !== 'Active'"
      @click="save"
    />
  </div>
</template>

<style scoped>
.pres-panel { display: flex; flex-direction: column; gap: 0.75rem; max-width: 32rem; }
.muted { color: var(--p-text-muted-color); font-size: 0.9rem; }
.save { align-self: flex-start; margin-block-start: 0.5rem; }
</style>

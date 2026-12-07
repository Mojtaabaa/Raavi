<script setup lang="ts">
import { computed, onMounted, ref } from 'vue'
import { useI18n } from 'vue-i18n'
import { useRouter } from 'vue-router'
import { useToast } from 'primevue/usetoast'
import Button from 'primevue/button'
import InputText from 'primevue/inputtext'
import Message from 'primevue/message'
import { wikiApi, type SpacePageFieldSchema } from '@/core/api/wiki'
import type { CellValue } from '@/core/api/databases'
import { errorMessage } from '@/core/api/errors'
import PageCustomFieldInputs from '../components/PageCustomFieldInputs.vue'
import { useSpaceContext } from '../spaceContext'

const { t, te } = useI18n()
const toast = useToast()
const router = useRouter()
const ctx = useSpaceContext()

const schema = ref<SpacePageFieldSchema | null>(null)
const busy = ref(false)
const title = ref('')
const values = ref<Record<string, CellValue>>({})

const formFields = computed(() => (schema.value?.fields ?? []).filter((f) => f.onRequestForm))
const canSubmit = computed(() => schema.value?.requestForm.canSubmit && formFields.value.length > 0)

const fail = (e: unknown) => toast.add({ severity: 'error', summary: errorMessage(e, t, te), life: 8000 })

async function load() {
  busy.value = true
  try {
    const r = await wikiApi.spacePageFields(ctx.space.value!.key)
    schema.value = r.value
  } catch (e) {
    fail(e)
  } finally {
    busy.value = false
  }
}

onMounted(() => void load())

async function submit() {
  if (!canSubmit.value || !title.value.trim()) return
  busy.value = true
  try {
    const res = await wikiApi.submitPageRequest(ctx.space.value!.key, {
      title: title.value.trim(),
      values: values.value,
    })
    toast.add({ severity: 'success', summary: t('wiki.pageRequest.submitted'), life: 3500 })
    if (res.followUp?.length) {
      toast.add({ severity: 'info', summary: t('wiki.pageRequest.followUp'), detail: res.followUp.join(', '), life: 6000 })
    }
    await router.push({ name: 'page-edit', params: { key: ctx.space.value!.key, id: res.page.id } })
  } catch (e) {
    fail(e)
  } finally {
    busy.value = false
  }
}
</script>

<template>
  <section class="page" data-testid="page-request-form">
    <header class="head">
      <h1>{{ t('wiki.pageRequest.title') }}</h1>
      <p class="muted">{{ t('wiki.pageRequest.intro') }}</p>
    </header>
    <Message v-if="schema && !canSubmit" severity="warn" :closable="false">
      {{ t('wiki.pageRequest.unavailable') }}
    </Message>
    <form v-else-if="schema" class="form" @submit.prevent="submit">
      <label for="req-title">{{ t('wiki.pageRequest.pageTitle') }}</label>
      <InputText id="req-title" v-model="title" maxlength="500" dir="auto" data-testid="page-request-title" />
      <PageCustomFieldInputs v-model:values="values" :fields="formFields" />
      <Button type="submit" :label="t('wiki.pageRequest.submit')" :loading="busy" :disabled="!title.trim()" data-testid="page-request-submit" />
    </form>
  </section>
</template>

<style scoped>
.head h1 {
  margin-block-end: 0.25rem;
}
.muted {
  color: var(--raavi-text-muted);
  margin: 0;
}
.form {
  display: grid;
  gap: var(--raavi-space-3);
  max-inline-size: 40rem;
  margin-block-start: var(--raavi-space-3);
}
</style>
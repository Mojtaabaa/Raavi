<script setup lang="ts">
import { ref, watchEffect } from 'vue'
import { useI18n } from 'vue-i18n'
import { useToast } from 'primevue/usetoast'
import ToggleSwitch from 'primevue/toggleswitch'
import Button from 'primevue/button'
import { wikiApi } from '@/core/api/wiki'
import { errorMessage } from '@/core/api/errors'
import { useSpaceContext } from '../spaceContext'

const { t, te } = useI18n()
const toast = useToast()
const ctx = useSpaceContext()

const busy = ref(false)
const governance = ref(true)
const relationships = ref(true)
const relatedTasks = ref(true)
const approvals = ref(true)

watchEffect(() => {
  const s = ctx.space.value
  if (!s) return
  governance.value = s.showPageGovernance ?? true
  relationships.value = s.showPageRelationships ?? true
  relatedTasks.value = s.showPageRelatedTasks ?? true
  approvals.value = s.showPageApprovals ?? true
})

async function save() {
  const space = ctx.space.value
  if (!space?.rights.canAdminister) return
  busy.value = true
  try {
    await wikiApi.setPageSidebar(space.key, ctx.etag.value, {
      showGovernance: governance.value,
      showRelationships: relationships.value,
      showRelatedTasks: relatedTasks.value,
      showApprovals: approvals.value,
    })
    await ctx.reloadSpace()
    toast.add({ severity: 'success', summary: t('common.saved'), life: 2500 })
  } catch (e) {
    toast.add({ severity: 'error', summary: errorMessage(e, t, te), life: 6000 })
  } finally {
    busy.value = false
  }
}
</script>

<template>
  <div v-if="ctx.space.value" class="page-sidebar">
    <p class="muted">{{ t('wiki.pageSidebar.help') }}</p>
    <div class="row">
      <ToggleSwitch input-id="ps-governance" v-model="governance" :disabled="ctx.space.value.status !== 'Active'" />
      <label for="ps-governance">{{ t('wiki.pageSidebar.governance') }}</label>
    </div>
    <div class="row">
      <ToggleSwitch input-id="ps-relationships" v-model="relationships" :disabled="ctx.space.value.status !== 'Active'" />
      <label for="ps-relationships">{{ t('wiki.pageSidebar.relationships') }}</label>
    </div>
    <div class="row">
      <ToggleSwitch input-id="ps-tasks" v-model="relatedTasks" :disabled="ctx.space.value.status !== 'Active'" />
      <label for="ps-tasks">{{ t('wiki.pageSidebar.relatedTasks') }}</label>
    </div>
    <div class="row">
      <ToggleSwitch input-id="ps-approvals" v-model="approvals" :disabled="ctx.space.value.status !== 'Active'" />
      <label for="ps-approvals">{{ t('wiki.pageSidebar.approvals') }}</label>
    </div>
    <Button class="save" :label="t('common.save')" :loading="busy" :disabled="ctx.space.value.status !== 'Active'" @click="save" />
  </div>
</template>

<style scoped>
.page-sidebar { display: flex; flex-direction: column; gap: 0.75rem; max-width: 32rem; }
.row { display: flex; align-items: center; gap: 0.75rem; }
.muted { color: var(--p-text-muted-color); font-size: 0.9rem; }
.save { align-self: flex-start; margin-block-start: 0.5rem; }
</style>
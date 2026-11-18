<script setup lang="ts">
import { computed, onUnmounted, ref } from 'vue'
import { NodeViewWrapper, nodeViewProps } from '@tiptap/vue-3'
import { useI18n } from 'vue-i18n'

const props = defineProps(nodeViewProps)
const { t } = useI18n()

const editing = ref(false)
const labelInput = ref(props.node.attrs.label || '')
const dateInput = ref(props.node.attrs.targetDate || '')

function save() {
  props.updateAttributes({ label: labelInput.value, targetDate: dateInput.value })
  editing.value = false
}

const now = ref(Date.now())
let timer: ReturnType<typeof setInterval> | null = null
timer = setInterval(() => { now.value = Date.now() }, 1000)
onUnmounted(() => { if (timer) clearInterval(timer) })

const diff = computed(() => {
  const target = props.node.attrs.targetDate ? new Date(props.node.attrs.targetDate).getTime() : null
  if (!target || isNaN(target)) return null
  return target - now.value
})

const display = computed(() => {
  const ms = diff.value
  if (ms === null) return t('editor.countdown.noDate')
  if (ms <= 0) return t('editor.countdown.passed')
  const totalSec = Math.floor(ms / 1000)
  const days = Math.floor(totalSec / 86400)
  const hours = Math.floor((totalSec % 86400) / 3600)
  const mins = Math.floor((totalSec % 3600) / 60)
  const secs = totalSec % 60
  if (days > 0) return t('editor.countdown.dhm', { d: days, h: hours, m: mins })
  return t('editor.countdown.hms', { h: hours, m: mins, s: secs })
})

const urgency = computed(() => {
  const ms = diff.value
  if (ms === null || ms <= 0) return 'past'
  const days = ms / 86400000
  if (days <= 1) return 'urgent'
  if (days <= 7) return 'soon'
  return 'ok'
})
</script>

<template>
  <NodeViewWrapper class="raavi-countdown-wrapper" contenteditable="false">
    <div v-if="!editing" :class="['raavi-countdown', `raavi-countdown-${urgency}`]" @dblclick="editor.isEditable && (editing = true)">
      <i class="pi pi-clock" aria-hidden="true" />
      <span v-if="node.attrs.label" class="countdown-label">{{ node.attrs.label }}</span>
      <span class="countdown-value">{{ display }}</span>
      <span v-if="node.attrs.targetDate" class="countdown-date muted">{{ node.attrs.targetDate }}</span>
    </div>
    <div v-else class="countdown-editor">
      <input v-model="labelInput" type="text" :placeholder="t('editor.countdown.labelPlaceholder')" maxlength="120" />
      <input v-model="dateInput" type="date" :aria-label="t('editor.countdown.targetDate')" />
      <button type="button" @click="save">{{ t('common.save') }}</button>
      <button type="button" @click="editing = false">{{ t('common.cancel') }}</button>
    </div>
  </NodeViewWrapper>
</template>

<style scoped>
.raavi-countdown-wrapper { margin-block: var(--raavi-space-2); }
.raavi-countdown { display: inline-flex; align-items: center; gap: var(--raavi-space-2); padding: var(--raavi-space-2) var(--raavi-space-3); border-radius: var(--raavi-radius-md); border: 1px solid var(--raavi-border); background: var(--raavi-surface-raised); color: var(--raavi-text); font-size: 0.95rem; cursor: default; }
.raavi-countdown-ok { border-color: color-mix(in srgb, #22c55e 50%, var(--raavi-border)); background: color-mix(in srgb, #22c55e 10%, var(--raavi-surface)); }
.raavi-countdown-soon { border-color: color-mix(in srgb, #f59e0b 50%, var(--raavi-border)); background: color-mix(in srgb, #f59e0b 10%, var(--raavi-surface)); }
.raavi-countdown-urgent { border-color: color-mix(in srgb, #ef4444 50%, var(--raavi-border)); background: color-mix(in srgb, #ef4444 10%, var(--raavi-surface)); }
.raavi-countdown-past { border-color: var(--raavi-border); opacity: 0.7; }
.countdown-label { font-weight: 600; }
.countdown-value { font-variant-numeric: tabular-nums; font-weight: 700; }
.countdown-date { font-size: 0.8rem; }
.countdown-editor { display: flex; gap: var(--raavi-space-2); align-items: center; flex-wrap: wrap; padding: var(--raavi-space-2); border: 1px solid var(--raavi-border); border-radius: var(--raavi-radius-sm); background: var(--raavi-surface-raised); }
.countdown-editor input[type="text"] { flex: 1; min-width: 8rem; padding: 4px 6px; border: 1px solid var(--raavi-border); border-radius: var(--raavi-radius-sm); background: var(--raavi-surface); color: var(--raavi-text); }
.countdown-editor button { padding: 4px 10px; border-radius: var(--raavi-radius-sm); border: 1px solid var(--raavi-border); cursor: pointer; background: var(--raavi-surface); color: var(--raavi-text); }
</style>

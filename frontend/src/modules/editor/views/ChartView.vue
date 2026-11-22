<script setup lang="ts">
import { computed, nextTick, onMounted, ref, watch } from 'vue'
import { NodeViewWrapper, nodeViewProps } from '@tiptap/vue-3'
import { useI18n } from 'vue-i18n'
import { renderMermaid } from '../renderers'

/**
 * Chart node: stores type/title/labels/values as strings, converts to Mermaid syntax and renders via renderMermaid.
 * Supports bar, line (xychart-beta) and pie charts.
 */
const props = defineProps(nodeViewProps)
const { t } = useI18n()

type ChartType = 'bar' | 'line' | 'pie'

const chartType = computed(() => (props.node.attrs.chartType as ChartType) || 'bar')
const title = computed(() => String(props.node.attrs.title ?? ''))
const labelsRaw = computed(() => String(props.node.attrs.labels ?? ''))
const valuesRaw = computed(() => String(props.node.attrs.values ?? ''))

const output = ref<HTMLElement | null>(null)
const error = ref(false)
const editing = ref(props.editor.isEditable && labelsRaw.value === '' && valuesRaw.value === '')

// Draft state for the editor UI
const draftType = ref<ChartType>(chartType.value)
const draftTitle = ref(title.value)
const draftLabels = ref(labelsRaw.value)
const draftValues = ref(valuesRaw.value)

function parsePairs(): { labels: string[]; values: number[] } {
  const labels = labelsRaw.value.split(',').map((s) => s.trim()).filter(Boolean)
  const values = valuesRaw.value.split(',').map((s) => Number(s.trim())).filter((n) => !Number.isNaN(n))
  return { labels, values }
}

function toMermaid(): string {
  const { labels, values } = parsePairs()
  if (labels.length === 0 || values.length === 0) return ''
  const len = Math.min(labels.length, values.length)
  const ls = labels.slice(0, len)
  const vs = values.slice(0, len)
  const esc = (s: string) => s.replace(/"/g, "'")
  if (chartType.value === 'pie') {
    const rows = ls.map((l, i) => `  "${esc(l)}" : ${vs[i]}`).join('\n')
    return `pie${title.value ? ` title "${esc(title.value)}"` : ''}\n${rows}`
  }
  const kind = chartType.value === 'line' ? 'line' : 'bar'
  const xAxis = `  x-axis [${ls.map((l) => `"${esc(l)}"`).join(', ')}]`
  const data = `  ${kind} [${vs.join(', ')}]`
  const hdr = title.value ? `  title "${esc(title.value)}"\n` : ''
  return `xychart-beta\n${hdr}${xAxis}\n${data}`
}

async function render() {
  await nextTick()
  if (!output.value) return
  error.value = false
  const src = toMermaid()
  if (!src) return
  try {
    await renderMermaid(output.value, src)
  } catch {
    error.value = true
  }
}

onMounted(render)
watch([chartType, labelsRaw, valuesRaw, title], render)

function openEditor() {
  if (!props.editor.isEditable) return
  draftType.value = chartType.value
  draftTitle.value = title.value
  draftLabels.value = labelsRaw.value
  draftValues.value = valuesRaw.value
  editing.value = true
}

function apply() {
  props.updateAttributes({
    chartType: draftType.value,
    title: draftTitle.value.trim(),
    labels: draftLabels.value.trim(),
    values: draftValues.value.trim(),
  })
  editing.value = false
}

const CHART_TYPES: ChartType[] = ['bar', 'line', 'pie']
</script>

<script lang="ts">
export default { name: 'ChartView' }
</script>

<template>
  <NodeViewWrapper class="raavi-chart" contenteditable="false" data-testid="chart">
    <header v-if="title || editor.isEditable" class="chart-head">
      <strong dir="auto">{{ title || t('editor.chart.untitled') }}</strong>
      <button v-if="editor.isEditable" type="button" class="edit-btn" data-testid="chart-edit" @click="openEditor">
        {{ t('editor.chart.edit') }}
      </button>
    </header>

    <div v-if="labelsRaw && valuesRaw">
      <div ref="output" class="chart-output" />
      <p v-if="error" class="chart-error" role="alert">{{ t('editor.source.invalid') }}</p>
    </div>
    <p v-else class="chart-empty">{{ t('editor.chart.empty') }}</p>

    <div v-if="editing && editor.isEditable" class="chart-editor" data-testid="chart-editor">
      <label>
        {{ t('editor.chart.type') }}
        <select v-model="draftType" data-testid="chart-type">
          <option v-for="ct in CHART_TYPES" :key="ct" :value="ct">{{ t(`editor.chart.types.${ct}`) }}</option>
        </select>
      </label>
      <label>
        {{ t('editor.chart.titleLabel') }}
        <input v-model="draftTitle" maxlength="500" :placeholder="t('editor.chart.titleLabel')" />
      </label>
      <label>
        {{ t('editor.chart.labels') }}
        <input v-model="draftLabels" dir="ltr" :placeholder="t('editor.chart.labelsHint')" data-testid="chart-labels" />
      </label>
      <label>
        {{ t('editor.chart.values') }}
        <input v-model="draftValues" dir="ltr" :placeholder="t('editor.chart.valuesHint')" data-testid="chart-values" />
      </label>
      <div class="chart-actions">
        <button type="button" :disabled="!draftLabels.trim() || !draftValues.trim()" data-testid="chart-apply" @click="apply">
          {{ t('common.save') }}
        </button>
        <button type="button" @click="editing = false">{{ t('common.close') }}</button>
      </div>
    </div>
  </NodeViewWrapper>
</template>

<style scoped>
.raavi-chart {
  border: 1px solid var(--raavi-border);
  border-radius: var(--raavi-radius-sm);
  padding: var(--raavi-space-3);
  margin-block: var(--raavi-space-3);
  background: var(--raavi-surface);
}
.chart-head { display: flex; align-items: center; justify-content: space-between; margin-block-end: var(--raavi-space-2); }
.edit-btn { font-size: 0.8rem; }
.chart-output :deep(iframe) { border: 0; inline-size: 100%; min-block-size: 260px; }
.chart-empty { color: var(--raavi-text-muted); font-style: italic; margin: 0; cursor: pointer; }
.chart-error { color: #b91c1c; font-size: 0.85rem; }
.chart-editor { border-block-start: 1px solid var(--raavi-border); margin-block-start: var(--raavi-space-3); padding-block-start: var(--raavi-space-3); display: flex; flex-direction: column; gap: var(--raavi-space-2); }
.chart-editor label { display: flex; flex-direction: column; gap: 4px; font-size: 0.85rem; }
.chart-editor input, .chart-editor select { font: inherit; padding: 4px 8px; border: 1px solid var(--raavi-border); border-radius: 4px; background: var(--raavi-bg); color: inherit; }
.chart-actions { display: flex; gap: var(--raavi-space-2); }
</style>

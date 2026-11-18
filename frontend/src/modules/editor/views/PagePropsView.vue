<script setup lang="ts">
import { ref } from 'vue'
import { NodeViewWrapper, nodeViewProps } from '@tiptap/vue-3'
import { useI18n } from 'vue-i18n'

const props = defineProps(nodeViewProps)
const { t } = useI18n()

interface Prop { key: string; value: string }

function getProps(): Prop[] {
  try { return JSON.parse(props.node.attrs.props || '[]') as Prop[] } catch { return [] }
}

function saveProps(list: Prop[]) {
  props.updateAttributes({ props: JSON.stringify(list) })
}

const editing = ref(false)
const draft = ref<Prop[]>([])

function startEdit() {
  draft.value = getProps().map((p) => ({ ...p }))
  if (draft.value.length === 0) draft.value.push({ key: '', value: '' })
  editing.value = true
}

function addRow() { draft.value.push({ key: '', value: '' }) }
function removeRow(i: number) { draft.value.splice(i, 1) }

function save() {
  saveProps(draft.value.filter((p) => p.key.trim()))
  editing.value = false
}
</script>

<template>
  <NodeViewWrapper class="raavi-page-props">
    <div v-if="!editing" class="props-view" contenteditable="false">
      <table v-if="getProps().length > 0" class="props-table">
        <tbody>
          <tr v-for="(p, i) in getProps()" :key="i">
            <th>{{ p.key }}</th>
            <td>{{ p.value }}</td>
          </tr>
        </tbody>
      </table>
      <span v-else class="muted">{{ t('editor.pageProps.empty') }}</span>
      <button v-if="editor.isEditable" type="button" class="edit-btn" :aria-label="t('editor.pageProps.edit')" @click="startEdit">
        <i class="pi pi-pencil" aria-hidden="true" /> {{ t('editor.pageProps.edit') }}
      </button>
    </div>
    <div v-else class="props-editor" contenteditable="false">
      <div v-for="(row, i) in draft" :key="i" class="prop-row">
        <input v-model="row.key" type="text" :placeholder="t('editor.pageProps.key')" maxlength="80" />
        <input v-model="row.value" type="text" :placeholder="t('editor.pageProps.value')" maxlength="500" />
        <button type="button" class="remove-row" @click="removeRow(i)">×</button>
      </div>
      <div class="editor-actions">
        <button type="button" @click="addRow">+ {{ t('editor.pageProps.addRow') }}</button>
        <button type="button" class="primary" @click="save">{{ t('common.save') }}</button>
        <button type="button" @click="editing = false">{{ t('common.cancel') }}</button>
      </div>
    </div>
  </NodeViewWrapper>
</template>

<style scoped>
.raavi-page-props { margin-block: var(--raavi-space-3); }
.props-view { border: 1px solid var(--raavi-border); border-radius: var(--raavi-radius-sm); overflow: hidden; }
.props-table { width: 100%; border-collapse: collapse; }
.props-table th, .props-table td { padding: 0.4em 0.75em; text-align: start; border-block-end: 1px solid var(--raavi-border); }
.props-table th { background: var(--raavi-surface-raised); font-weight: 600; inline-size: 30%; color: var(--raavi-text-muted); font-size: 0.88rem; }
.props-table tr:last-child th, .props-table tr:last-child td { border-block-end: 0; }
.edit-btn { background: none; border: 0; cursor: pointer; font-size: 0.8rem; color: var(--raavi-text-muted); padding: 0.4em 0.6em; }
.edit-btn:hover { color: var(--p-primary-color); }
.props-editor { border: 1px solid var(--raavi-border); border-radius: var(--raavi-radius-sm); padding: var(--raavi-space-2); display: grid; gap: var(--raavi-space-1); background: var(--raavi-surface); }
.prop-row { display: grid; grid-template-columns: 1fr 2fr auto; gap: var(--raavi-space-1); }
.prop-row input { padding: 4px 6px; border: 1px solid var(--raavi-border); border-radius: var(--raavi-radius-sm); font-size: 0.88rem; background: var(--raavi-surface); color: var(--raavi-text); }
.remove-row { background: var(--raavi-surface); color: var(--raavi-text); border: 1px solid var(--raavi-border); border-radius: var(--raavi-radius-sm); cursor: pointer; padding: 2px 6px; }
.editor-actions { display: flex; gap: var(--raavi-space-2); padding-block-start: var(--raavi-space-1); }
.editor-actions button { padding: 4px 12px; border-radius: var(--raavi-radius-sm); border: 1px solid var(--raavi-border); cursor: pointer; font-size: 0.88rem; background: var(--raavi-surface); color: var(--raavi-text); }
.editor-actions button.primary { background: var(--p-primary-color); color: #fff; border-color: var(--p-primary-color); }
</style>

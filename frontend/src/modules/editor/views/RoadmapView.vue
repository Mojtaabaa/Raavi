<script setup lang="ts">
import { computed, ref } from 'vue'
import { NodeViewWrapper, nodeViewProps } from '@tiptap/vue-3'
import { useI18n } from 'vue-i18n'

interface RoadmapItem { id: string; label: string; date: string; status: 'done' | 'in-progress' | 'planned' }

const props = defineProps(nodeViewProps)
const { t } = useI18n()

const items = computed<RoadmapItem[]>(() => {
  try { return JSON.parse(props.node.attrs.items || '[]') } catch { return [] }
})

const editingItem = ref<RoadmapItem | null>(null)
const showAdd = ref(false)
const newItem = ref<Omit<RoadmapItem, 'id'>>({ label: '', date: '', status: 'planned' })

function save(list: RoadmapItem[]) {
  props.updateAttributes({ items: JSON.stringify(list) })
}

function addItem() {
  if (!newItem.value.label.trim()) return
  const updated = [...items.value, { ...newItem.value, id: crypto.randomUUID() }]
  save(updated)
  newItem.value = { label: '', date: '', status: 'planned' }
  showAdd.value = false
}

function removeItem(id: string) {
  save(items.value.filter(i => i.id !== id))
}

function updateItem(item: RoadmapItem) {
  save(items.value.map(i => i.id === item.id ? item : i))
  editingItem.value = null
}

const statusClass = (s: string) => ({ done: 'rm-done', 'in-progress': 'rm-progress', planned: 'rm-planned' }[s] ?? 'rm-planned')
const statusIcon = (s: string) => ({ done: 'pi-check-circle', 'in-progress': 'pi-spin pi-spinner', planned: 'pi-circle' }[s] ?? 'pi-circle')
</script>

<template>
  <NodeViewWrapper class="raavi-roadmap" contenteditable="false">
    <div class="rm-head">
      <i class="pi pi-map rm-icon" aria-hidden="true" />
      <input
        v-if="editor.isEditable"
        class="rm-title-input"
        :value="node.attrs.title"
        :placeholder="t('editor.roadmap.titlePlaceholder')"
        maxlength="200"
        dir="auto"
        @input="e => updateAttributes({ title: (e.target as HTMLInputElement).value })"
      />
      <span v-else class="rm-title" dir="auto">{{ node.attrs.title || t('editor.roadmap.defaultTitle') }}</span>
    </div>

    <ul class="rm-list">
      <li v-for="item in items" :key="item.id" class="rm-item" :class="statusClass(item.status)">
        <i :class="`pi ${statusIcon(item.status)} rm-status-icon`" :title="t(`editor.roadmap.status.${item.status}`)" aria-hidden="true" />
        <template v-if="editor.isEditable && editingItem?.id === item.id">
          <input v-model="editingItem!.label" class="rm-input" maxlength="200" dir="auto" @keydown.enter="updateItem(editingItem!)" @keydown.escape="editingItem = null" />
          <input v-model="editingItem!.date" class="rm-input rm-date" type="text" placeholder="YYYY-MM" maxlength="20" />
          <select v-model="editingItem!.status" class="rm-select">
            <option v-for="s in ['planned', 'in-progress', 'done']" :key="s" :value="s">{{ t(`editor.roadmap.status.${s}`) }}</option>
          </select>
          <button type="button" class="rm-btn rm-save" @click="updateItem(editingItem!)"><i class="pi pi-check" /></button>
          <button type="button" class="rm-btn" @click="editingItem = null"><i class="pi pi-times" /></button>
        </template>
        <template v-else>
          <span class="rm-label" dir="auto">{{ item.label }}</span>
          <time v-if="item.date" class="rm-date-badge">{{ item.date }}</time>
          <div v-if="editor.isEditable" class="rm-actions">
            <button type="button" class="rm-btn" :title="t('editor.edit')" @click="editingItem = { ...item }"><i class="pi pi-pencil" /></button>
            <button type="button" class="rm-btn rm-remove" :title="t('editor.remove')" @click="removeItem(item.id)"><i class="pi pi-trash" /></button>
          </div>
        </template>
      </li>
    </ul>

    <div v-if="editor.isEditable">
      <div v-if="showAdd" class="rm-add-row">
        <input v-model="newItem.label" class="rm-input rm-flex" :placeholder="t('editor.roadmap.labelPlaceholder')" maxlength="200" dir="auto" @keydown.enter="addItem" @keydown.escape="showAdd = false" />
        <input v-model="newItem.date" class="rm-input rm-date" type="text" placeholder="YYYY-MM" maxlength="20" />
        <select v-model="newItem.status" class="rm-select">
          <option v-for="s in ['planned', 'in-progress', 'done']" :key="s" :value="s">{{ t(`editor.roadmap.status.${s}`) }}</option>
        </select>
        <button type="button" class="rm-btn rm-save" @click="addItem"><i class="pi pi-check" /></button>
        <button type="button" class="rm-btn" @click="showAdd = false"><i class="pi pi-times" /></button>
      </div>
      <button v-else type="button" class="rm-add-btn" @click="showAdd = true">
        <i class="pi pi-plus" aria-hidden="true" /> {{ t('editor.roadmap.addItem') }}
      </button>
    </div>
  </NodeViewWrapper>
</template>

<style scoped>
.raavi-roadmap { border: 1px solid var(--raavi-border); border-radius: var(--raavi-radius); padding: var(--raavi-space-3); margin-block: var(--raavi-space-2); }
.rm-head { display: flex; align-items: center; gap: var(--raavi-space-2); margin-block-end: var(--raavi-space-3); }
.rm-icon { color: var(--raavi-primary); font-size: 1.1rem; }
.rm-title { font-weight: 700; font-size: 1rem; }
.rm-title-input { flex: 1; border: 0; border-bottom: 1px dashed var(--raavi-border); font-weight: 700; font-size: 1rem; background: transparent; font: inherit; padding: 0; }
.rm-list { list-style: none; padding: 0; margin: 0 0 var(--raavi-space-2); display: flex; flex-direction: column; gap: var(--raavi-space-1); }
.rm-item { display: flex; align-items: center; gap: var(--raavi-space-2); padding: var(--raavi-space-1) var(--raavi-space-2); border-radius: var(--raavi-radius-sm); border-inline-start: 3px solid var(--raavi-border); }
.rm-planned { border-inline-start-color: var(--raavi-text-secondary); }
.rm-progress { border-inline-start-color: var(--p-blue-500, #3b82f6); background: color-mix(in srgb, var(--p-blue-500, #3b82f6) 5%, transparent); }
.rm-done { border-inline-start-color: var(--p-green-500, #22c55e); background: color-mix(in srgb, var(--p-green-500, #22c55e) 5%, transparent); }
.rm-status-icon { font-size: 0.85rem; flex-shrink: 0; }
.rm-planned .rm-status-icon { color: var(--raavi-text-secondary); }
.rm-progress .rm-status-icon { color: var(--p-blue-500, #3b82f6); }
.rm-done .rm-status-icon { color: var(--p-green-500, #22c55e); }
.rm-label { flex: 1; }
.rm-date-badge { font-size: 0.75rem; color: var(--raavi-text-secondary); background: var(--raavi-surface-raised); padding: 1px 6px; border-radius: 999px; white-space: nowrap; }
.rm-actions { display: flex; gap: 2px; opacity: 0; transition: opacity 0.1s; }
.rm-item:hover .rm-actions { opacity: 1; }
.rm-btn { background: none; border: 1px solid transparent; border-radius: var(--raavi-radius-sm); padding: 2px 5px; cursor: pointer; color: var(--raavi-text-secondary); font-size: 0.8rem; }
.rm-btn:hover { border-color: var(--raavi-border); }
.rm-save { color: var(--p-green-600, #16a34a); }
.rm-remove { color: var(--p-red-500, #ef4444); }
.rm-input { border: 1px solid var(--raavi-border); border-radius: var(--raavi-radius-sm); padding: 2px 6px; font: inherit; font-size: 0.9rem; background: var(--raavi-surface); color: inherit; }
.rm-flex { flex: 1; min-width: 0; }
.rm-date { width: 90px; }
.rm-select { font-size: 0.85rem; border: 1px solid var(--raavi-border); border-radius: var(--raavi-radius-sm); padding: 2px 4px; background: var(--raavi-surface); color: inherit; }
.rm-add-row { display: flex; align-items: center; gap: var(--raavi-space-1); }
.rm-add-btn { background: none; border: 1px dashed var(--raavi-border); border-radius: var(--raavi-radius-sm); padding: var(--raavi-space-1) var(--raavi-space-2); cursor: pointer; color: var(--raavi-text-secondary); font-size: 0.85rem; display: flex; align-items: center; gap: var(--raavi-space-1); }
.rm-add-btn:hover { color: var(--raavi-primary); border-color: var(--raavi-primary); }
</style>

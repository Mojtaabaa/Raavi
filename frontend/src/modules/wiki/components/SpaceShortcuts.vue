<script setup lang="ts">
import { onMounted, ref } from 'vue'
import { useI18n } from 'vue-i18n'
import { wikiApi, type Shortcut } from '@/core/api/wiki'

const props = defineProps<{ spaceKey: string; canAdminister: boolean }>()
const { t } = useI18n()

const shortcuts = ref<Shortcut[]>([])
const editing = ref(false)
const saving = ref(false)
const draft = ref<{ label: string; href: string; icon: string }[]>([])

onMounted(async () => {
  shortcuts.value = await wikiApi.shortcuts(props.spaceKey)
})

function startEdit() {
  draft.value = shortcuts.value.map((s) => ({ label: s.label, href: s.href, icon: s.icon ?? '' }))
  editing.value = true
}

function addRow() {
  draft.value.push({ label: '', href: '', icon: '' })
}

function removeRow(i: number) {
  draft.value.splice(i, 1)
}

async function save() {
  saving.value = true
  try {
    shortcuts.value = await wikiApi.saveShortcuts(
      props.spaceKey,
      draft.value.filter((r) => r.label && r.href).map((r) => ({ label: r.label, href: r.href, icon: r.icon || null })),
    )
    editing.value = false
  } finally {
    saving.value = false
  }
}
</script>

<template>
  <section v-if="shortcuts.length > 0 || canAdminister" class="shortcuts">
    <header class="sh-head">
      <span class="sh-title">{{ t('wiki.shortcuts.title') }}</span>
      <button v-if="canAdminister && !editing" type="button" class="sh-edit" :aria-label="t('wiki.shortcuts.edit')" @click="startEdit">
        <i class="pi pi-pencil" aria-hidden="true" />
      </button>
    </header>
    <!-- Edit mode -->
    <div v-if="editing" class="sh-editor">
      <div v-for="(row, i) in draft" :key="i" class="sh-row">
        <input v-model="row.label" :placeholder="t('wiki.shortcuts.label')" maxlength="200" class="sh-input" />
        <input v-model="row.href" :placeholder="t('wiki.shortcuts.href')" maxlength="2000" dir="ltr" class="sh-input sh-href" />
        <input v-model="row.icon" :placeholder="t('wiki.shortcuts.icon')" maxlength="100" dir="ltr" class="sh-input sh-icon" />
        <button type="button" class="sh-remove" :aria-label="t('common.remove')" @click="removeRow(i)">
          <i class="pi pi-times" aria-hidden="true" />
        </button>
      </div>
      <div class="sh-actions">
        <button type="button" class="sh-add" @click="addRow">
          <i class="pi pi-plus" aria-hidden="true" /> {{ t('wiki.shortcuts.add') }}
        </button>
        <button type="button" class="sh-save" :disabled="saving" @click="save">{{ t('common.save') }}</button>
        <button type="button" class="sh-cancel" @click="editing = false">{{ t('common.cancel') }}</button>
      </div>
    </div>
    <!-- Display mode -->
    <ul v-else class="sh-list">
      <li v-for="s in shortcuts" :key="s.id">
        <a :href="s.href" class="sh-link" :target="s.href.startsWith('http') ? '_blank' : undefined" :rel="s.href.startsWith('http') ? 'noopener noreferrer' : undefined">
          <i v-if="s.icon" :class="s.icon" aria-hidden="true" />
          <span>{{ s.label }}</span>
        </a>
      </li>
    </ul>
  </section>
</template>

<style scoped>
.shortcuts { margin-block-start: var(--raavi-space-3); }
.sh-head { display: flex; align-items: center; gap: var(--raavi-space-2); margin-block-end: var(--raavi-space-1); }
.sh-title { font-size: 0.85rem; color: var(--raavi-text-muted); text-transform: uppercase; }
.sh-edit { background: none; border: none; cursor: pointer; padding: 0.1rem 0.25rem; color: var(--raavi-text-muted); }
.sh-edit:hover { color: var(--p-primary-color); }
.sh-list { list-style: none; padding: 0; margin: 0; display: grid; gap: 2px; }
.sh-link { display: flex; align-items: center; gap: var(--raavi-space-2); padding: var(--raavi-space-1) var(--raavi-space-2); border-radius: var(--raavi-radius-sm); color: var(--raavi-text); text-decoration: none; font-size: 0.9rem; }
.sh-link:hover { background: var(--raavi-hover); color: var(--p-primary-color); }
.sh-editor { display: grid; gap: var(--raavi-space-2); }
.sh-row { display: flex; gap: var(--raavi-space-1); flex-wrap: wrap; }
.sh-input { flex: 1; min-inline-size: 6rem; padding: 0.25rem 0.4rem; border: 1px solid var(--raavi-border); border-radius: var(--raavi-radius-sm); background: var(--raavi-surface); color: var(--raavi-text); font-size: 0.9rem; }
.sh-href { flex: 2; }
.sh-icon { max-inline-size: 7rem; }
.sh-remove { background: none; border: none; cursor: pointer; color: var(--raavi-text-muted); padding: 0 0.2rem; }
.sh-actions { display: flex; gap: var(--raavi-space-2); flex-wrap: wrap; }
.sh-add, .sh-save, .sh-cancel { padding: 0.25rem 0.75rem; border-radius: var(--raavi-radius-sm); border: 1px solid var(--raavi-border); background: var(--raavi-surface); cursor: pointer; font-size: 0.9rem; }
.sh-save { background: var(--p-primary-color); color: #fff; border-color: var(--p-primary-color); }
</style>

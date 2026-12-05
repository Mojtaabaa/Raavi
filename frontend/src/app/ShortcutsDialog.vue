<script setup lang="ts">
import { useI18n } from 'vue-i18n'
import Dialog from 'primevue/dialog'

/** Keyboard shortcuts of the whole application (opened with ?). One place, so the list cannot drift from what is documented. */
const visible = defineModel<boolean>('visible', { required: true })
const { t } = useI18n()

const groups: { title: string; rows: [string[], string][] }[] = [
  {
    title: 'shortcuts.general',
    rows: [
      [['?'], 'shortcuts.help'],
      [['Ctrl', 'K'], 'shortcuts.quickFind'],
      [['Ctrl', 'Shift', 'K'], 'shortcuts.quickCapture'],
      [['/'], 'shortcuts.smartSearch'],
      [['Esc'], 'shortcuts.close'],
    ],
  },
  {
    title: 'shortcuts.navigation',
    rows: [
      [['G', 'H'], 'shortcuts.goHome'],
      [['G', 'I'], 'shortcuts.goInbox'],
      [['G', 'F'], 'shortcuts.goFavorites'],
      [['G', 'C'], 'shortcuts.goCollections'],
      [['G', 'Q'], 'shortcuts.goKnowledgeQueue'],
      [['G', 'S'], 'shortcuts.goSmartSearch'],
      [['G', 'T'], 'shortcuts.goTasks'],
      [['G', 'D'], 'shortcuts.goDecisions'],
    ],
  },
  {
    title: 'shortcuts.editor',
    rows: [
      [['Ctrl', 'B'], 'shortcuts.bold'],
      [['Ctrl', 'I'], 'shortcuts.italic'],
      [['Ctrl', 'U'], 'shortcuts.underline'],
      [['Ctrl', 'Shift', 'X'], 'shortcuts.strike'],
      [['Ctrl', 'E'], 'shortcuts.code'],
      [['Ctrl', 'K'], 'shortcuts.link'],
      [['Ctrl', 'Z'], 'shortcuts.undo'],
      [['Ctrl', 'Y'], 'shortcuts.redo'],
      [['Ctrl', 'Shift', '7'], 'shortcuts.orderedList'],
      [['Ctrl', 'Shift', '8'], 'shortcuts.bulletList'],
      [['Ctrl', 'Shift', '9'], 'shortcuts.blockquote'],
      [['Ctrl', 'Alt', '1'], 'shortcuts.heading1'],
      [['Ctrl', 'Alt', '2'], 'shortcuts.heading2'],
      [['Ctrl', 'Alt', '3'], 'shortcuts.heading3'],
      [['Ctrl', 'Shift', 'Space'], 'shortcuts.zwnj'],
      [['/'], 'shortcuts.slash'],
      [['Ctrl', '/'], 'shortcuts.editorHelp'],
    ],
  },
  { title: 'shortcuts.board', rows: [[['V', 'H', 'R', 'E'], 'shortcuts.tools'], [['Ctrl', 'C / V'], 'shortcuts.copyPaste'], [['Tab'], 'shortcuts.nextElement'], [['+', '−', '0'], 'shortcuts.zoom']] },
]
</script>

<template>
  <Dialog v-model:visible="visible" modal :header="t('shortcuts.title')" :style="{ inlineSize: 'min(34rem, 95vw)' }" data-testid="shortcuts-dialog">
    <div class="groups">
      <section v-for="g in groups" :key="g.title">
        <h3>{{ t(g.title) }}</h3>
        <dl>
          <template v-for="(row, i) in g.rows" :key="i">
            <dt><kbd v-for="k in row[0]" :key="k">{{ k }}</kbd></dt>
            <dd>{{ t(row[1]) }}</dd>
          </template>
        </dl>
      </section>
    </div>
  </Dialog>
</template>

<style scoped>
.groups { display: grid; gap: var(--raavi-space-4); }
h3 { margin: 0 0 var(--raavi-space-2); font-size: 0.85rem; color: var(--raavi-text-muted); }
dl { display: grid; grid-template-columns: max-content 1fr; gap: 6px var(--raavi-space-4); margin: 0; align-items: center; }
dd { margin: 0; }
dt { display: inline-flex; gap: 4px; direction: ltr; flex-wrap: wrap; }
kbd { font: inherit; font-size: 0.8rem; padding: 1px 7px; border: 1px solid var(--raavi-border); border-bottom-width: 2px; border-radius: 5px; background: var(--raavi-bg); }
</style>
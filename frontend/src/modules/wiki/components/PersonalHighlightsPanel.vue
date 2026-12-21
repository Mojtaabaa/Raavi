<script setup lang="ts">
import { computed } from 'vue'
import { useI18n } from 'vue-i18n'
import Button from 'primevue/button'
import Tag from 'primevue/tag'
import type { PersonalHighlight } from '@/modules/editor/extensions/personalHighlights'

const props = defineProps<{
  items: PersonalHighlight[]
  locatedIds: string[]
  activeId: string | null
}>()

const emit = defineEmits<{
  select: [id: string]
  remove: [id: string]
  clear: []
  pruneOrphans: []
}>()

const { t } = useI18n()

const locatedSet = computed(() => new Set(props.locatedIds))
const orphanCount = computed(() => props.items.filter((h) => !locatedSet.value.has(h.id)).length)

const sorted = computed(() => {
  const list = [...props.items]
  list.sort((a, b) => {
    const ta = a.createdAt ? Date.parse(a.createdAt) : 0
    const tb = b.createdAt ? Date.parse(b.createdAt) : 0
    return tb - ta
  })
  return list
})

function excerpt(exact: string) {
  const t = exact.trim()
  if (t.length <= 96) return t
  return `${t.slice(0, 96)}…`
}
</script>

<template>
  <section
    v-if="items.length"
    class="hl-panel"
    role="region"
    :aria-label="t('wiki.highlights.panelTitle')"
    data-testid="personal-highlights-panel"
  >
    <div class="hl-panel__head">
      <h2 class="hl-panel__title">
        <i class="pi pi-bookmark" aria-hidden="true" />
        {{ t('wiki.highlights.panelTitle') }}
        <Tag severity="secondary" :value="String(items.length)" />
      </h2>
      <div class="hl-panel__actions">
        <Button
          v-if="orphanCount > 0"
          size="small"
          text
          severity="warn"
          :label="t('wiki.highlights.pruneOrphans', { n: orphanCount })"
          data-testid="hl-prune-orphans"
          @click="emit('pruneOrphans')"
        />
        <Button
          size="small"
          text
          severity="danger"
          :label="t('wiki.highlights.clearAll')"
          data-testid="hl-clear-all"
          @click="emit('clear')"
        />
      </div>
    </div>
    <ul class="hl-panel__list">
      <li v-for="h in sorted" :key="h.id">
        <button
          type="button"
          class="hl-item"
          :class="{ active: h.id === activeId, orphan: !locatedSet.has(h.id) }"
          :data-testid="`hl-item-${h.id}`"
          @click="emit('select', h.id)"
        >
          <span class="hl-swatch" :data-color="h.color" :aria-hidden="true" />
          <span class="hl-text" dir="auto">{{ excerpt(h.exact) }}</span>
          <Tag v-if="!locatedSet.has(h.id)" severity="warn" class="hl-orphan" :value="t('wiki.highlights.orphan')" />
        </button>
        <Button
          text
          rounded
          size="small"
          icon="pi pi-times"
          class="hl-remove"
          :aria-label="t('wiki.highlights.removeItem')"
          @click.stop="emit('remove', h.id)"
        />
      </li>
    </ul>
    <p class="hl-hint muted">{{ t('wiki.highlights.clickToRemove') }}</p>
  </section>
</template>

<style scoped>
.hl-panel {
  border: 1px solid var(--raavi-border);
  border-radius: var(--raavi-radius-sm);
  padding: var(--raavi-space-3);
  background: var(--raavi-surface-elevated, var(--raavi-surface, #fff));
}
.hl-panel__head {
  display: flex;
  flex-wrap: wrap;
  align-items: center;
  justify-content: space-between;
  gap: var(--raavi-space-2);
  margin-block-end: var(--raavi-space-2);
}
.hl-panel__title {
  display: inline-flex;
  align-items: center;
  gap: var(--raavi-space-2);
  margin: 0;
  font-size: 0.95rem;
  font-weight: 600;
}
.hl-panel__actions { display: flex; flex-wrap: wrap; gap: var(--raavi-space-1); }
.hl-panel__list {
  list-style: none;
  margin: 0;
  padding: 0;
  display: grid;
  gap: var(--raavi-space-1);
}
.hl-panel__list li {
  display: flex;
  align-items: stretch;
  gap: var(--raavi-space-1);
}
.hl-item {
  flex: 1;
  display: flex;
  align-items: center;
  gap: var(--raavi-space-2);
  text-align: start;
  border: 1px solid var(--raavi-border);
  border-radius: var(--raavi-radius-sm);
  padding: var(--raavi-space-2);
  background: var(--raavi-surface, #fff);
  cursor: pointer;
}
.hl-item:hover { border-color: var(--p-primary-color); }
.hl-item.active { outline: 2px solid var(--p-primary-color); outline-offset: 1px; }
.hl-item.orphan { opacity: 0.85; border-style: dashed; }
.hl-swatch {
  flex-shrink: 0;
  inline-size: 0.65rem;
  block-size: 1.4rem;
  border-radius: 3px;
  border: 1px solid color-mix(in srgb, var(--raavi-border) 80%, transparent);
}
.hl-swatch[data-color='amber'] { background: #fef08a; }
.hl-swatch[data-color='mint'] { background: #bbf7d0; }
.hl-swatch[data-color='sky'] { background: #bae6fd; }
.hl-swatch[data-color='rose'] { background: #fce7f3; }
.hl-text { flex: 1; font-size: 0.88rem; overflow-wrap: anywhere; }
.hl-orphan { flex-shrink: 0; }
.hl-remove { flex-shrink: 0; align-self: center; }
.hl-hint { margin: var(--raavi-space-2) 0 0; font-size: 0.8rem; }
.muted { color: var(--raavi-text-muted); }
</style>
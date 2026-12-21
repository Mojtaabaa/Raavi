<script setup lang="ts">
import Button from 'primevue/button'
import { useI18n } from 'vue-i18n'
import type { HighlightColor } from '@/modules/editor/extensions/personalHighlights'

defineProps<{ compact?: boolean }>()
const emit = defineEmits<{ pick: [color: HighlightColor] }>()
const { t } = useI18n()

const colors: HighlightColor[] = ['amber', 'mint', 'sky', 'rose']

function swatchStyle(color: HighlightColor) {
  const map: Record<HighlightColor, string> = {
    amber: '#fef08a',
    mint: '#bbf7d0',
    sky: '#bae6fd',
    rose: '#fce7f3',
  }
  return { backgroundColor: map[color] }
}
</script>

<template>
  <span class="hl-actions" role="group" :aria-label="t('wiki.highlights.group')">
    <Button
      v-for="c in colors"
      :key="c"
      size="small"
      text
      :aria-label="t(`wiki.highlights.color.${c}`)"
      :data-testid="`highlight-${c}`"
      @click="emit('pick', c)"
    >
      <span class="hl-swatch" :style="swatchStyle(c)" aria-hidden="true" />
    </Button>
  </span>
</template>

<style scoped>
.hl-actions { display: inline-flex; gap: 0.15rem; align-items: center; }
.hl-swatch { display: block; inline-size: 1.1rem; block-size: 1.1rem; border-radius: var(--raavi-radius-sm); border: 1px solid var(--raavi-border); }
</style>
<script setup lang="ts">
import { computed, ref, watch } from 'vue'
import { useI18n } from 'vue-i18n'
import { wikiApi, type SpaceQualityTrendPoint } from '@/core/api/wiki'
import { useLocaleStore } from '@/stores/locale'

const props = defineProps<{ spaceKey: string }>()
const { t } = useI18n()
const locale = useLocaleStore()

const RANGES = [14, 30, 90] as const
const days = ref<number>(30)
const points = ref<SpaceQualityTrendPoint[]>([])
const loading = ref(false)
const failed = ref(false)

async function load() {
  loading.value = true
  failed.value = false
  try {
    points.value = await wikiApi.spaceQualityTrends(props.spaceKey, days.value)
  } catch {
    failed.value = true
    points.value = []
  } finally {
    loading.value = false
  }
}

watch(() => props.spaceKey, load, { immediate: true })
watch(days, load)

const rows = computed(() =>
  points.value.map((p) => ({
    day: p.day,
    reviewDue: p.reviewDue,
    stale: p.stale,
    nearDuplicate: p.nearDuplicate,
    total: p.reviewDue + p.stale + p.nearDuplicate,
  })),
)
const max = computed(() => Math.max(1, ...rows.value.map((r) => r.total)))
const W = 600
const H = 140
const step = computed(() => W / Math.max(1, rows.value.length))

const COLORS = {
  reviewDue: 'var(--p-orange-500, #f97316)',
  stale: 'var(--raavi-text-muted, #6b7280)',
  nearDuplicate: 'var(--p-sky-500, #0ea5e9)',
}

const bars = computed(() =>
  rows.value.map((r, i) => {
    let y = H - 16
    const stack = [
      { key: 'nearDuplicate' as const, n: r.nearDuplicate },
      { key: 'stale' as const, n: r.stale },
      { key: 'reviewDue' as const, n: r.reviewDue },
    ]
    const parts = stack
      .filter((s) => s.n > 0)
      .map((s) => {
        const h = (s.n / max.value) * (H - 28)
        y -= h
        return { key: s.key, color: COLORS[s.key], y, h }
      })
    return { x: i * step.value + step.value * 0.15, w: step.value * 0.7, parts, day: r.day, total: r.total }
  }),
)

const fmtDay = (iso: string) =>
  new Intl.DateTimeFormat(locale.locale === 'fa' ? 'fa-IR' : 'en-GB', { month: 'short', day: 'numeric' }).format(new Date(iso + 'T12:00:00Z'))

const tickEvery = computed(() => (rows.value.length > 45 ? 14 : rows.value.length > 14 ? 5 : 1))
const hasData = computed(() => rows.value.some((r) => r.total > 0))

defineExpose({ reload: load })
</script>

<template>
  <section class="trend-card" data-testid="space-quality-trend">
    <header class="head">
      <h3>{{ t('wiki.analytics.qualityTrendTitle') }}</h3>
      <span class="seg" role="group" :aria-label="t('wiki.analytics.qualityTrendRange')">
        <button v-for="r in RANGES" :key="r" type="button" :class="{ on: days === r }" :aria-pressed="days === r" @click="days = r">{{ t('wiki.analytics.trendDays', { n: r }) }}</button>
      </span>
    </header>
    <p class="muted intro">{{ t('wiki.analytics.qualityTrendIntro') }}</p>
    <p v-if="failed" class="muted" role="alert">{{ t('wiki.analytics.qualityTrendFailed') }}</p>
    <p v-else-if="loading" class="muted">{{ t('common.loading') }}</p>
    <p v-else-if="!hasData" class="muted">{{ t('wiki.analytics.qualityTrendEmpty') }}</p>
    <template v-else>
      <svg class="chart" :viewBox="`0 0 ${W} ${H}`" role="img" :aria-label="t('wiki.analytics.qualityTrendTitle')">
        <g v-for="(b, i) in bars" :key="b.day">
          <g v-for="p in b.parts" :key="p.key">
            <rect :x="b.x" :y="p.y" :width="b.w" :height="p.h" :fill="p.color" rx="1" />
          </g>
          <text v-if="i % tickEvery === 0" :x="b.x + b.w / 2" :y="H - 2" text-anchor="middle" class="tick">{{ fmtDay(b.day) }}</text>
        </g>
      </svg>
      <ul class="legend">
        <li><span class="sw" :style="{ background: COLORS.reviewDue }" />{{ t('wiki.maintenance.kinds.review_due') }}</li>
        <li><span class="sw" :style="{ background: COLORS.stale }" />{{ t('wiki.maintenance.kinds.stale_content') }}</li>
        <li><span class="sw" :style="{ background: COLORS.nearDuplicate }" />{{ t('wiki.maintenance.kinds.near_duplicate') }}</li>
      </ul>
    </template>
  </section>
</template>

<style scoped>
.trend-card { display: grid; gap: var(--raavi-space-2); margin-block-end: var(--raavi-space-2); }
.head { display: flex; flex-wrap: wrap; align-items: center; gap: var(--raavi-space-2); justify-content: space-between; }
.head h3 { margin: 0; font-size: 1rem; color: var(--raavi-text-muted); }
.intro { margin: 0; font-size: 0.9rem; }
.seg { display: inline-flex; gap: 2px; border: 1px solid var(--raavi-border); border-radius: var(--raavi-radius-sm); padding: 2px; }
.seg button { font: inherit; font-size: 0.8rem; border: none; background: transparent; padding: 0.2rem 0.55rem; border-radius: 4px; cursor: pointer; color: var(--raavi-text-muted); }
.seg button.on { background: var(--p-primary-color); color: var(--p-primary-contrast-color, #fff); }
.chart { inline-size: 100%; block-size: auto; max-block-size: 10rem; }
.tick { font-size: 9px; fill: var(--raavi-text-muted); }
.legend { display: flex; flex-wrap: wrap; gap: var(--raavi-space-3); list-style: none; margin: 0; padding: 0; font-size: 0.85rem; }
.legend li { display: inline-flex; align-items: center; gap: 0.35rem; }
.sw { inline-size: 0.75rem; block-size: 0.75rem; border-radius: 2px; }
.muted { color: var(--raavi-text-muted); }
</style>
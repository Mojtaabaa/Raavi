<script setup lang="ts">
import { computed, onMounted, ref } from 'vue'
import { useI18n } from 'vue-i18n'
import { useRoute } from 'vue-router'
import { useToast } from 'primevue/usetoast'
import Button from 'primevue/button'
import Tag from 'primevue/tag'
import { wikiApi, type KnowledgeMaintenanceSuggestion } from '@/core/api/wiki'
import { tasksApi } from '@/core/api/tasks'
import { errorMessage } from '@/core/api/errors'
import { useCrumbsStore } from '@/stores/crumbs'
import { spaceTrail } from '@/core/navigation/trail'
import { useSpaceContext } from '../spaceContext'
import SpaceQualityTrendChart from '../components/SpaceQualityTrendChart.vue'

const { t, te } = useI18n()
const route = useRoute()
const toast = useToast()
const crumbs = useCrumbsStore()
const ctx = useSpaceContext()

type PopularPage = { contentId: string; title: string | null; spaceKey: string | null; views: number }

const popular = ref<PopularPage[]>([])
const quality = ref<KnowledgeMaintenanceSuggestion[]>([])
const loadingPopular = ref(true)
const loadingQuality = ref(true)
const days = ref(30)
const qualityBusy = ref<string | null>(null)
const trendRef = ref<InstanceType<typeof SpaceQualityTrendChart> | null>(null)

const spaceKey = computed(() => String(route.params.key))

const DAYS_OPTIONS = [7, 14, 30, 90]

const qualityCounts = computed(() => ({
  review_due: quality.value.filter((q) => q.kind === 'review_due').length,
  stale_content: quality.value.filter((q) => q.kind === 'stale_content').length,
  near_duplicate: quality.value.filter((q) => q.kind === 'near_duplicate').length,
}))

function kindLabel(kind: string) {
  const key = `wiki.maintenance.kinds.${kind}`
  return te(key) ? t(key) : kind
}

function kindSeverity(kind: string): 'warn' | 'info' | 'secondary' {
  if (kind === 'review_due') return 'warn'
  if (kind === 'near_duplicate') return 'info'
  return 'secondary'
}

async function loadPopular() {
  loadingPopular.value = true
  try {
    popular.value = await wikiApi.popularPages(spaceKey.value, days.value)
  } catch (e) {
    toast.add({ severity: 'error', summary: String(e), life: 5000 })
  } finally {
    loadingPopular.value = false
  }
}

async function loadQuality() {
  loadingQuality.value = true
  try {
    quality.value = await wikiApi.spaceQuality(spaceKey.value, 40)
    await trendRef.value?.reload()
  } catch (e) {
    toast.add({ severity: 'error', summary: errorMessage(e, t, te), life: 5000 })
  } finally {
    loadingQuality.value = false
  }
}

async function load() {
  const s = ctx.space.value
  if (s) crumbs.set(spaceTrail(s, t, { label: t('wiki.analytics.nav') }))
  await Promise.all([loadPopular(), loadQuality()])
}

onMounted(load)

function maxViews() {
  return popular.value.reduce((m, p) => Math.max(m, p.views), 1)
}

async function createTask(s: KnowledgeMaintenanceSuggestion) {
  const id = `${s.kind}:${s.contentId}:${s.relatedContentId ?? ''}`
  qualityBusy.value = id
  try {
    const title =
      s.kind === 'near_duplicate'
        ? t('wiki.maintenance.taskDuplicate', { title: s.title, other: s.relatedTitle ?? '' })
        : t('wiki.maintenance.taskStale', { title: s.title })
    const notes =
      s.kind === 'near_duplicate'
        ? t('wiki.maintenance.notesDuplicate', { other: s.relatedTitle ?? '', score: s.score ?? 0 })
        : s.reason
    await tasksApi.create(s.spaceKey, {
      title,
      notes,
      assigneeId: null,
      dueDate: null,
      contentId: s.contentId,
    })
    toast.add({ severity: 'success', summary: t('wiki.maintenance.taskCreated'), life: 2500 })
  } catch (e) {
    toast.add({ severity: 'error', summary: errorMessage(e, t, te), life: 5000 })
  } finally {
    qualityBusy.value = null
  }
}
</script>

<template>
  <div class="space-analytics" data-testid="space-analytics">
    <header class="analytics-head">
      <div>
        <h2>{{ t('wiki.analytics.nav') }}</h2>
        <p class="muted intro">{{ t('wiki.analytics.qualityIntro') }}</p>
      </div>
      <Button text icon="pi pi-refresh" :aria-label="t('wiki.maintenance.refresh')" :loading="loadingPopular || loadingQuality" @click="load" />
    </header>

    <section class="quality-section" data-testid="space-quality">
      <h3 class="section-title">{{ t('wiki.analytics.qualityTitle') }}</h3>
      <SpaceQualityTrendChart v-if="ctx.space.value?.rights.canAdminister" ref="trendRef" :space-key="spaceKey" />
      <div class="kpis">
        <div class="kpi">
          <Tag severity="warn" :value="t('wiki.maintenance.kinds.review_due')" />
          <strong>{{ qualityCounts.review_due }}</strong>
        </div>
        <div class="kpi">
          <Tag severity="secondary" :value="t('wiki.maintenance.kinds.stale_content')" />
          <strong>{{ qualityCounts.stale_content }}</strong>
        </div>
        <div class="kpi">
          <Tag severity="info" :value="t('wiki.maintenance.kinds.near_duplicate')" />
          <strong>{{ qualityCounts.near_duplicate }}</strong>
        </div>
      </div>
      <p v-if="loadingQuality" class="muted" role="status" aria-busy="true">{{ t('common.loading') }}</p>
      <p v-else-if="quality.length === 0" class="muted">{{ t('wiki.analytics.qualityEmpty') }}</p>
      <table v-else class="quality-table">
        <thead>
          <tr>
            <th>{{ t('wiki.maintenance.kind') }}</th>
            <th>{{ t('wiki.maintenance.page') }}</th>
            <th>{{ t('wiki.maintenance.detail') }}</th>
            <th></th>
          </tr>
        </thead>
        <tbody>
          <tr v-for="s in quality" :key="`${s.kind}-${s.contentId}-${s.relatedContentId ?? ''}`">
            <td><Tag :severity="kindSeverity(s.kind)" :value="kindLabel(s.kind)" /></td>
            <td>
              <RouterLink :to="{ name: 'page', params: { key: s.spaceKey, id: s.contentId } }">{{ s.title }}</RouterLink>
            </td>
            <td class="muted">
              <span v-if="s.kind === 'near_duplicate' && s.relatedContentId">
                <RouterLink :to="{ name: 'page', params: { key: s.spaceKey, id: s.relatedContentId } }">{{ s.relatedTitle }}</RouterLink>
                <span v-if="s.score != null"> ({{ Math.round(s.score * 100) }}%)</span>
              </span>
              <span v-else>{{ s.reason }}</span>
            </td>
            <td>
              <Button
                size="small"
                text
                icon="pi pi-check-square"
                :label="t('wiki.maintenance.createTask')"
                :loading="qualityBusy === `${s.kind}:${s.contentId}:${s.relatedContentId ?? ''}`"
                @click="createTask(s)"
              />
            </td>
          </tr>
        </tbody>
      </table>
    </section>

    <section class="popular-section">
      <header class="popular-head">
        <h3 class="section-title">{{ t('wiki.analytics.popularPages', { days }) }}</h3>
        <div class="period-picker">
          <span class="muted">{{ t('wiki.analytics.period') }}</span>
          <Button
            v-for="d in DAYS_OPTIONS"
            :key="d"
            size="small"
            :severity="days === d ? 'primary' : 'secondary'"
            :outlined="days !== d"
            :label="`${d}d`"
            @click="days = d; loadPopular()"
          />
        </div>
      </header>

      <p v-if="loadingPopular" class="muted" role="status" aria-busy="true">{{ t('common.loading') }}</p>

      <section v-else-if="popular.length === 0" class="empty">
        <i class="pi pi-chart-bar" aria-hidden="true" />
        <p class="muted">{{ t('wiki.analytics.empty') }}</p>
      </section>

      <div v-else class="popular-table">
        <div class="table-head">
          <span>{{ t('wiki.analytics.page') }}</span>
          <span>{{ t('wiki.analytics.views') }}</span>
        </div>
        <div v-for="(item, i) in popular" :key="item.contentId" class="table-row">
          <span class="rank muted">{{ i + 1 }}</span>
          <RouterLink
            v-if="item.spaceKey"
            :to="{ name: 'page', params: { key: item.spaceKey, id: item.contentId } }"
            class="page-link"
          >{{ item.title || t('wiki.unknownPage') }}</RouterLink>
          <span v-else class="page-link muted">{{ item.title || t('wiki.unknownPage') }}</span>
          <span class="views-wrap">
            <span class="bar-bg">
              <span class="bar-fill" :style="{ width: `${Math.round((item.views / maxViews()) * 100)}%` }" />
            </span>
            <span class="views-num">{{ item.views.toLocaleString() }}</span>
          </span>
        </div>
      </div>
    </section>
  </div>
</template>

<style scoped>
.space-analytics { padding: var(--raavi-space-4) 0; display: grid; gap: var(--raavi-space-5); }
.analytics-head { display: flex; align-items: flex-start; justify-content: space-between; gap: var(--raavi-space-3); flex-wrap: wrap; }
.analytics-head h2 { margin: 0; }
.intro { margin: 0.25rem 0 0; font-size: 0.95rem; }
.section-title { margin: 0; font-size: 1rem; color: var(--raavi-text-muted); }
.quality-section { display: grid; gap: var(--raavi-space-3); }
.kpis { display: flex; flex-wrap: wrap; gap: var(--raavi-space-3); }
.kpi { display: flex; align-items: center; gap: var(--raavi-space-2); padding: var(--raavi-space-2) var(--raavi-space-3); border: 1px solid var(--raavi-border); border-radius: var(--raavi-radius-sm); }
.kpi strong { font-size: 1.25rem; font-variant-numeric: tabular-nums; }
.quality-table { width: 100%; border-collapse: collapse; }
.quality-table th, .quality-table td { text-align: start; padding: var(--raavi-space-2); border-block-end: 1px solid var(--raavi-border); vertical-align: top; }
.popular-head { display: flex; align-items: center; justify-content: space-between; gap: var(--raavi-space-3); flex-wrap: wrap; margin-block-end: var(--raavi-space-2); }
.period-picker { display: flex; align-items: center; gap: var(--raavi-space-1); }
.popular-table { display: grid; gap: 2px; }
.table-head { display: grid; grid-template-columns: 2rem minmax(0, 1fr) 14rem; gap: var(--raavi-space-3); padding: var(--raavi-space-1) var(--raavi-space-2); font-size: 0.8rem; font-weight: 600; color: var(--raavi-text-muted); text-transform: uppercase; border-block-end: 1px solid var(--raavi-border); }
.table-row { display: grid; grid-template-columns: 2rem minmax(0, 1fr) 14rem; gap: var(--raavi-space-3); align-items: center; padding: var(--raavi-space-2); border-radius: var(--raavi-radius-sm); }
.table-row:hover { background: var(--raavi-hover); }
.rank { font-size: 0.85rem; text-align: end; }
.page-link { overflow: hidden; text-overflow: ellipsis; white-space: nowrap; color: var(--raavi-text); text-decoration: none; }
.page-link:hover { color: var(--p-primary-color); text-decoration: underline; }
.views-wrap { display: flex; align-items: center; gap: var(--raavi-space-2); }
.bar-bg { flex: 1; height: 8px; background: var(--raavi-border); border-radius: 4px; overflow: hidden; }
.bar-fill { display: block; height: 100%; background: var(--p-primary-color); border-radius: 4px; transition: width 0.3s; }
.views-num { font-size: 0.85rem; min-inline-size: 4rem; text-align: end; font-variant-numeric: tabular-nums; color: var(--raavi-text-muted); }
.empty { display: flex; flex-direction: column; align-items: center; gap: var(--raavi-space-3); padding: var(--raavi-space-6); color: var(--raavi-text-muted); }
.empty .pi { font-size: 2.5rem; }
.muted { color: var(--raavi-text-muted); }
@media (max-width: 600px) {
  .table-head, .table-row { grid-template-columns: 1.5rem minmax(0, 1fr) 6rem; }
}
</style>
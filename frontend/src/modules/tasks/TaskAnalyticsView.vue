<script setup lang="ts">
import { computed, onMounted, ref, watch } from 'vue'
import { useI18n } from 'vue-i18n'
import { RouterLink } from 'vue-router'
import Button from 'primevue/button'
import Checkbox from 'primevue/checkbox'
import { tasksApi, type TaskAnalyticsCount, type TaskAnalyticsSummary } from '@/core/api/tasks'

const props = defineProps<{ spaceKey: string; showArchived: boolean; categoryId?: string | null }>()
const emit = defineEmits<{ fail: [unknown] }>()

const { t, te } = useI18n()
const summary = ref<TaskAnalyticsSummary | null>(null)
const loading = ref(true)
const includeArchived = ref(false)

const cards = computed(() => {
  const s = summary.value
  if (!s) return []
  return [
    { label: t('tasks.filterOpen'), value: s.openCount, testid: 'analytics-open' },
    { label: t('tasks.filterDone'), value: s.doneCount, testid: 'analytics-done' },
    { label: t('tasks.analytics.overdue'), value: s.overdueCount, testid: 'analytics-overdue' },
    { label: t('tasks.analytics.due7'), value: s.dueNext7Days, testid: 'analytics-due7' },
    { label: t('tasks.analytics.unassigned'), value: s.unassignedOpenCount, testid: 'analytics-unassigned' },
    { label: t('tasks.slaBreached'), value: s.slaBreachedCount, testid: 'analytics-sla' },
    { label: t('tasks.analytics.done30'), value: s.completedLast30Days, testid: 'analytics-done30' },
    { label: t('tasks.showArchived'), value: s.archivedCount, testid: 'analytics-archived' },
  ]
})

async function load() {
  loading.value = true
  try {
    summary.value = await tasksApi.analytics(props.spaceKey, {
      archived: includeArchived.value || props.showArchived,
      categoryId: props.categoryId ?? undefined,
    })
  } catch (e) {
    summary.value = null
    emit('fail', e)
  } finally {
    loading.value = false
  }
}

function barWidth(row: TaskAnalyticsCount, rows: TaskAnalyticsCount[]) {
  const max = Math.max(1, ...rows.map((r) => r.count))
  return `${Math.round((row.count / max) * 100)}%`
}

onMounted(load)
watch(() => [props.spaceKey, props.showArchived, props.categoryId, includeArchived.value] as const, load)
</script>

<template>
  <div class="analytics" data-testid="task-analytics">
    <div class="toolbar">
      <label class="archived">
        <Checkbox v-model="includeArchived" binary input-id="analytics-archived" data-testid="analytics-include-archived" />
        <span>{{ t('tasks.analytics.includeArchivedInCounts') }}</span>
      </label>
      <Button
        as="a"
        :href="tasksApi.analyticsExportUrl(spaceKey, { archived: includeArchived || showArchived, categoryId: props.categoryId ?? undefined })"
        icon="pi pi-download"
        text
        size="small"
        :label="t('tasks.analytics.exportJson')"
        data-testid="analytics-export-json"
      />
      <nav v-if="props.categoryId" class="cat-search-links" :aria-label="t('tasks.categories.searchInCategory')">
        <RouterLink
          :to="{ name: 'search', query: { scope: 'tasks', taskCategory: props.categoryId, space: spaceKey } }"
          class="cat-search-link"
          data-testid="analytics-smart-search-category"
        >
          {{ t('tasks.categories.smartSearchInCategory') }}
        </RouterLink>
        <RouterLink
          :to="{ name: 'wiki-search', query: { taskCategory: props.categoryId, spaces: spaceKey } }"
          class="cat-search-link"
          data-testid="analytics-wiki-search-category"
        >
          {{ t('tasks.categories.wikiSearchInCategory') }}
        </RouterLink>
      </nav>
    </div>
    <p v-if="loading" class="muted">{{ t('common.loading') }}</p>
    <template v-else-if="summary">
      <div class="cards">
        <div v-for="c in cards" :key="c.testid" class="card" :data-testid="c.testid">
          <span class="n">{{ c.value }}</span>
          <span class="lbl">{{ c.label }}</span>
        </div>
      </div>
      <section class="block">
        <h3>{{ t('tasks.analytics.byPriority') }}</h3>
        <ul class="bars">
          <li v-for="p in summary.byPriority" :key="p.key">
            <span class="name">{{ te(`tasks.priority${p.key}`) ? t(`tasks.priority${p.key}`) : p.key }}</span>
            <div class="bar"><span :style="{ inlineSize: barWidth(p, summary.byPriority) }" /></div>
            <span class="count">{{ p.count }}</span>
          </li>
        </ul>
      </section>
      <section v-if="summary.byCategory.length" class="block">
        <h3>{{ t('tasks.analytics.byCategory') }}</h3>
        <ul class="bars">
          <li v-for="c in summary.byCategory" :key="c.key">
            <RouterLink
              class="name cat-link"
              dir="auto"
              :to="{ name: 'search', query: { scope: 'tasks', taskCategory: c.key, space: spaceKey } }"
              data-testid="analytics-category-smart-search"
            >
              {{ c.label ?? c.key }}
            </RouterLink>
            <div class="bar"><span :style="{ inlineSize: barWidth(c, summary.byCategory) }" /></div>
            <span class="count">{{ c.count }}</span>
          </li>
        </ul>
      </section>
      <section v-if="summary.byWorkflowStatus.length" class="block">
        <h3>{{ t('tasks.analytics.byWorkflow') }}</h3>
        <ul class="bars">
          <li v-for="w in summary.byWorkflowStatus" :key="w.key">
            <span class="name" dir="auto">{{ w.label ?? w.key }}</span>
            <div class="bar"><span :style="{ inlineSize: barWidth(w, summary.byWorkflowStatus) }" /></div>
            <span class="count">{{ w.count }}</span>
          </li>
        </ul>
      </section>
      <section v-if="summary.topAssignees.length" class="block">
        <h3>{{ t('tasks.analytics.topAssignees') }}</h3>
        <ul class="bars">
          <li v-for="a in summary.topAssignees" :key="a.key">
            <span class="name">{{ a.label ?? a.key }}</span>
            <div class="bar"><span :style="{ inlineSize: barWidth(a, summary.topAssignees) }" /></div>
            <span class="count">{{ a.count }}</span>
          </li>
        </ul>
      </section>
    </template>
  </div>
</template>

<style scoped>
.analytics { display: grid; gap: var(--raavi-space-3); }
.toolbar { display: flex; flex-wrap: wrap; gap: var(--raavi-space-2); align-items: center; justify-content: space-between; }
.cat-search-links { display: flex; flex-wrap: wrap; gap: var(--raavi-space-2); align-items: center; }
.cat-search-link { font-size: 0.88rem; color: var(--raavi-link); text-decoration: none; }
.cat-search-link:hover { text-decoration: underline; }
.cat-link { color: inherit; text-decoration: none; }
.cat-link:hover { text-decoration: underline; }
.archived { display: flex; gap: var(--raavi-space-2); align-items: center; }
.cards { display: grid; gap: var(--raavi-space-2); grid-template-columns: repeat(auto-fill, minmax(8rem, 1fr)); }
.card { border: 1px solid var(--raavi-border); border-radius: var(--raavi-radius-sm); padding: var(--raavi-space-2); display: grid; gap: 0.25rem; }
.n { font-size: 1.5rem; font-weight: 600; }
.lbl { font-size: 0.85rem; color: var(--raavi-text-muted); }
.block h3 { margin: 0 0 var(--raavi-space-2); font-size: 1rem; }
.bars { list-style: none; margin: 0; padding: 0; display: grid; gap: var(--raavi-space-1); }
.bars li { display: grid; grid-template-columns: 8rem 1fr 2rem; gap: var(--raavi-space-2); align-items: center; }
.name { overflow: hidden; text-overflow: ellipsis; white-space: nowrap; font-size: 0.9rem; }
.bar { block-size: 0.5rem; background: var(--raavi-border); border-radius: var(--raavi-radius-sm); overflow: hidden; }
.bar span { display: block; block-size: 100%; background: var(--raavi-primary, #2563eb); }
.count { text-align: end; font-variant-numeric: tabular-nums; }
.muted { color: var(--raavi-text-muted); }
</style>
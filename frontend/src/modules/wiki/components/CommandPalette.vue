<script setup lang="ts">
import { computed, nextTick, ref, watch } from 'vue'
import { useI18n } from 'vue-i18n'
import { useRouter } from 'vue-router'
import Dialog from 'primevue/dialog'
import InputText from 'primevue/inputtext'
import { contentRoute, wikiApi, type ContentListItem, type DirectoryEntry, type QuickFindTask, type SpaceSummary } from '@/core/api/wiki'
import { tasksApi, type Task } from '@/core/api/tasks'
import { connectorsApi } from '@/core/api/integrations'
import { useFeatureStore } from '@/stores/features'
import { useAuthStore } from '@/stores/auth'
import { useHostStore } from '@/stores/host'
import { listRecentPages } from '../pagePinsStorage'
import ConfluenceResolveDialog from './ConfluenceResolveDialog.vue'

/** Quick find (Ctrl/⌘+K): pages, spaces, tasks, people, actions, issue lookup. */
const visible = defineModel<boolean>('visible', { required: true })
const confluenceResolveOpen = ref(false)
const { t } = useI18n()
const router = useRouter()
const features = useFeatureStore()
const auth = useAuthStore()
const host = useHostStore()

function lastSpaceKey(): string | null {
  return listRecentPages(host.tenant?.slug, auth.me?.id)[0]?.spaceKey ?? null
}

const q = ref('')
const spaces = ref<SpaceSummary[]>([])
const content = ref<ContentListItem[]>([])
const people = ref<DirectoryEntry[]>([])
const tasks = ref<Task[]>([])
const quickFindTasks = ref<QuickFindTask[]>([])
const mineTasksCache = ref<Task[] | null>(null)
const active = ref(0)
const input = ref<{ $el: HTMLInputElement } | null>(null)
let timer: ReturnType<typeof setTimeout> | undefined
let seq = 0

const ISSUE_KEY = /^[A-Z][A-Z0-9]+-\d+$/i

type Item =
  | { kind: 'space'; space: SpaceSummary }
  | { kind: 'content'; item: ContentListItem }
    | { kind: 'task'; task: Task | QuickFindTask }
  | { kind: 'user'; entry: DirectoryEntry }
  | { kind: 'action'; id: string; icon: string; label: string; detail: string | null }
  | { kind: 'jira'; reference: string }

type ActionDef = { id: string; icon: string; label: string; detail: string | null; phrases: string[]; run: () => unknown }

const staticActions = computed<ActionDef[]>(() => {
  const out: ActionDef[] = [
    {
      id: 'home',
      icon: 'pi pi-home',
      label: t('wiki.quickFind.cmd.home'),
      detail: null,
      phrases: ['home', 'خانه'],
      run: () => router.push({ name: 'home' }),
    },
    {
      id: 'inbox',
      icon: 'pi pi-inbox',
      label: t('wiki.quickFind.cmd.inbox'),
      detail: null,
      phrases: ['inbox', 'صندوق'],
      run: () => router.push({ name: 'inbox' }),
    },
    {
      id: 'quick-capture',
      icon: 'pi pi-bookmark',
      label: t('wiki.quickFind.cmd.quickCapture'),
      detail: null,
      phrases: ['capture', 'note', 'یادداشت', 'ثبت سریع'],
      run: () => window.dispatchEvent(new CustomEvent('raavi:quick-capture')),
    },
    ...(features.on('Wiki')
      ? [
          {
            id: 'knowledge-queue',
            icon: 'pi pi-globe',
            label: t('wiki.quickFind.cmd.knowledgeQueue'),
            detail: null,
            phrases: ['knowledge queue', 'web import', 'capture queue', 'صف دانش', 'صف وب'],
            run: () => router.push({ name: 'knowledge-queue' }),
          },
          {
            id: 'favorites',
            icon: 'pi pi-star',
            label: t('wiki.quickFind.cmd.favorites'),
            detail: null,
            phrases: ['favorites', 'bookmarks', 'موردعلاقه'],
            run: () => router.push({ name: 'favorites' }),
          },
          {
            id: 'collections',
            icon: 'pi pi-folder',
            label: t('wiki.quickFind.cmd.collections'),
            detail: null,
            phrases: ['collections', 'lists', 'مجموعه'],
            run: () => router.push({ name: 'collections' }),
          },
          {
            id: 'confluence-find',
            icon: 'pi pi-cloud',
            label: t('wiki.quickFind.cmd.confluenceFind'),
            detail: null,
            phrases: ['confluence', 'find migrated page', 'کانفلوئنس', 'صفحه کانفلوئنس'],
            run: () => {
              visible.value = false
              confluenceResolveOpen.value = true
            },
          },
          {
            id: 'decisions',
            icon: 'pi pi-book',
            label: t('wiki.quickFind.cmd.decisions'),
            detail: null,
            phrases: ['decisions', 'adr', 'تصمیم'],
            run: () => router.push({ name: 'decisions-hub' }),
          },
          {
            id: 'systems',
            icon: 'pi pi-server',
            label: t('wiki.quickFind.cmd.systems'),
            detail: null,
            phrases: ['systems', 'catalog', 'service', 'کاتالوگ', 'سامانه'],
            run: () => router.push({ name: 'systems-hub' }),
          },
        ]
      : []),
    {
      id: 'search',
      icon: 'pi pi-search',
      label: t('wiki.quickFind.cmd.search'),
      detail: null,
      phrases: ['search', 'جستجو'],
      run: () => router.push({ name: 'search' }),
    },
    {
      id: 'spaces',
      icon: 'pi pi-th-large',
      label: t('wiki.quickFind.cmd.spaces'),
      detail: null,
      phrases: ['spaces', 'فضا'],
      run: () => router.push({ name: 'spaces' }),
    },
  ]
  if (features.on('Wiki')) {
    out.push({
      id: 'create-page',
      icon: 'pi pi-file-plus',
      label: t('wiki.quickFind.cmd.createPage'),
      detail: lastSpaceKey() ? lastSpaceKey()! : t('wiki.quickFind.cmd.pickSpace'),
      phrases: ['create page', 'new page', 'صفحه جدید'],
      run: () => {
        const key = lastSpaceKey()
        if (key) return router.push({ name: 'page-create', params: { key } })
        return router.push({ name: 'spaces' })
      },
    })
  }
  if (features.on('Tasks')) {
    out.push(
      {
        id: 'create-task',
        icon: 'pi pi-plus-circle',
        label: t('wiki.quickFind.cmd.createTask'),
        detail: lastSpaceKey() ? lastSpaceKey()! : t('wiki.quickFind.cmd.pickSpace'),
        phrases: ['create task', 'new task', 'وظیفه جدید'],
        run: () => {
          const key = lastSpaceKey()
          if (key) return router.push({ name: 'space-tasks', params: { key }, query: { new: '1' } })
          return router.push({ name: 'tasks' })
        },
      },
      {
        id: 'tasks',
        icon: 'pi pi-check-square',
        label: t('wiki.quickFind.cmd.tasks'),
        detail: null,
        phrases: ['tasks', 'وظیفه', 'وظایف'],
        run: () => router.push({ name: 'tasks' }),
      },
      {
        id: 'my-tasks',
        icon: 'pi pi-list',
        label: t('wiki.quickFind.cmd.myTasks'),
        detail: null,
        phrases: ['my tasks', 'mine'],
        run: () => router.push({ name: 'tasks' }),
      },
    )
  }
  if (features.on('Calendar')) {
    out.push({
      id: 'calendar',
      icon: 'pi pi-calendar',
      label: t('wiki.quickFind.cmd.calendar'),
      detail: null,
      phrases: ['calendar', 'تقویم'],
      run: () => router.push({ name: 'calendar' }),
    })
  }
  out.push({
    id: 'agent-approvals',
    icon: 'pi pi-verified',
    label: t('wiki.quickFind.cmd.agentApprovals'),
    detail: null,
    phrases: ['agent', 'approval', 'تأیید'],
    run: () => router.push({ name: 'agent-approvals' }),
  })
  if (auth.me?.isTenantAdministrator) {
    out.push({
      id: 'administration',
      icon: 'pi pi-cog',
      label: t('wiki.quickFind.cmd.administration'),
      detail: null,
      phrases: ['admin', 'settings', 'مدیریت'],
      run: () => router.push({ name: 'admin-members' }),
    })
  }
  return out
})

function matchActions(query: string): Item[] {
  const trimmed = query.trim()
  if (!trimmed) {
    return staticActions.value.map((a) => ({
      kind: 'action' as const,
      id: a.id,
      icon: a.icon,
      label: a.label,
      detail: a.detail,
    }))
  }
  const needle = trimmed.toLowerCase()
  return staticActions.value
    .filter((a) => a.label.toLowerCase().includes(needle) || a.phrases.some((p) => p.toLowerCase().includes(needle) || needle.includes(p.toLowerCase())))
    .map((a) => ({ kind: 'action' as const, id: a.id, icon: a.icon, label: a.label, detail: a.detail }))
}

const jiraRef = computed(() => {
  const token = q.value.trim()
  return ISSUE_KEY.test(token) ? token.toUpperCase() : null
})

const items = computed<Item[]>(() => {
  const actions = matchActions(q.value)
  const rest: Item[] = [
    ...spaces.value.map((space) => ({ kind: 'space' as const, space })),
    ...content.value.map((item) => ({ kind: 'content' as const, item })),
    ...quickFindTasks.value.map((task) => ({ kind: 'task' as const, task })),
    ...tasks.value.map((task) => ({ kind: 'task' as const, task })),
    ...people.value.filter((d) => d.kind === 'User').map((entry) => ({ kind: 'user' as const, entry })),
  ]
  const issue: Item[] = jiraRef.value ? [{ kind: 'jira', reference: jiraRef.value }] : []
  return [...actions, ...issue, ...rest]
})

const actionById = computed(() => new Map(staticActions.value.map((a) => [a.id, a])))

watch(visible, async (open) => {
  if (!open) return
  q.value = ''
  spaces.value = []
  content.value = []
  people.value = []
  tasks.value = []
  active.value = 0
  if (features.on('Tasks') && mineTasksCache.value === null) {
    mineTasksCache.value = await tasksApi.mine('Open').catch(() => [])
  }
  await nextTick()
  input.value?.$el?.focus()
})

watch(q, (value) => {
  clearTimeout(timer)
  timer = setTimeout(async () => {
    const mine = ++seq
    const trimmed = value.trim()
    if (!trimmed) {
      spaces.value = []
      content.value = []
      people.value = []
      tasks.value = []
      quickFindTasks.value = []
      active.value = 0
      return
    }
    const needle = trimmed.toLowerCase()
    const jobs: Promise<void>[] = [
      wikiApi
        .quickFind(trimmed)
        .then((r) => {
          if (mine !== seq) return
          spaces.value = r.spaces
          content.value = r.content
          quickFindTasks.value = r.tasks ?? []
        })
        .catch(() => {
          if (mine !== seq) return
          spaces.value = []
          content.value = []
          quickFindTasks.value = []
        }),
    ]
    if (trimmed.length >= 2) {
      jobs.push(
        wikiApi
          .directory(trimmed)
          .then((r) => {
            if (mine !== seq) return
            people.value = r
          })
          .catch(() => {
            if (mine !== seq) return
            people.value = []
          }),
      )
    } else {
      people.value = []
    }
    if (features.on('Tasks')) {
      const pool = mineTasksCache.value ?? []
      if (mineTasksCache.value === null) {
        jobs.push(
          tasksApi.mine('Open').then((list) => {
            mineTasksCache.value = list
            if (mine !== seq) return
            tasks.value = list.filter((task) => task.title.toLowerCase().includes(needle)).slice(0, 8)
          }),
        )
      } else {
        tasks.value = pool.filter((task) => task.title.toLowerCase().includes(needle)).slice(0, 8)
      }
    }
    await Promise.all(jobs)
    if (mine !== seq) return
    active.value = 0
  }, 200)
})

async function textSearch() {
  const text = q.value.trim()
  visible.value = false
  await router.push({ name: 'search', query: text ? { q: text } : {} })
}

async function fulltextSearch() {
  const text = q.value.trim()
  visible.value = false
  await router.push({ name: 'wiki-search', query: text ? { q: text } : {} })
}

async function openIssue(reference: string) {
  visible.value = false
  const connectors = await connectorsApi.available().catch(() => [])
  for (const c of connectors) {
    try {
      const info = await connectorsApi.lookup(c.id, reference)
      if (info.url) {
        window.open(info.url, '_blank', 'noopener,noreferrer')
        return
      }
    } catch {
      /* try next connector */
    }
  }
  await router.push({ name: 'admin-connectors' })
}

async function open(item: Item | undefined) {
  if (!item) {
    if (q.value.trim().length >= 2) await textSearch()
    return
  }
  visible.value = false
  if (item.kind === 'space') await router.push({ name: 'space', params: { key: item.space.key } })
  else if (item.kind === 'content') await router.push(contentRoute(item.item))
  else if (item.kind === 'task') {
    const sk = 'spaceKey' in item.task ? item.task.spaceKey : ''
    await router.push(sk ? { name: 'space-tasks', params: { key: sk }, query: { task: item.task.id } } : { name: 'tasks', query: { task: item.task.id } })
  }
  else if (item.kind === 'user') await router.push({ name: 'search', query: { q: item.entry.displayName } })
  else if (item.kind === 'jira') await openIssue(item.reference)
  else if (item.kind === 'action') {
    const def = actionById.value.get(item.id)
    if (def) await def.run()
  }
}

function onKey(e: KeyboardEvent) {
  if (e.key === 'ArrowDown') {
    active.value = Math.min(items.value.length - 1, active.value + 1)
    e.preventDefault()
  } else if (e.key === 'ArrowUp') {
    active.value = Math.max(0, active.value - 1)
    e.preventDefault()
  } else if (e.key === 'Enter') {
    void open(items.value[active.value])
    e.preventDefault()
  }
}
</script>

<template>
  <Dialog v-model:visible="visible" modal dismissable-mask :show-header="false" position="top" :style="{ inlineSize: 'min(36rem, 95vw)' }" content-class="palette">
    <label for="quick-find" class="sr-only">{{ t('wiki.quickFind.label') }}</label>
    <InputText
      id="quick-find"
      ref="input"
      v-model="q"
      :placeholder="t('wiki.quickFind.placeholder')"
      autocomplete="off"
      role="combobox"
      aria-controls="quick-find-results"
      :aria-expanded="items.length > 0"
      :aria-activedescendant="items.length ? `qf-${active}` : undefined"
      fluid
      @keydown="onKey"
    />
    <ul id="quick-find-results" class="results" role="listbox" :aria-label="t('wiki.quickFind.label')">
      <li
        v-for="(it, i) in items"
        :id="`qf-${i}`"
        :key="
          it.kind === 'space'
            ? `s-${it.space.id}`
            : it.kind === 'content'
              ? `c-${it.item.id}`
              : it.kind === 'task'
                ? `t-${it.task.id}`
                : it.kind === 'user'
                  ? `u-${it.entry.id}`
                  : it.kind === 'jira'
                    ? `j-${it.reference}`
                    : `a-${it.id}`
        "
        role="option"
        :aria-selected="i === active"
        :class="{ active: i === active }"
        @mousedown.prevent="open(it)"
        @mousemove="active = i"
      >
        <template v-if="it.kind === 'space'">
          <i class="pi pi-th-large" aria-hidden="true" />
          <span class="title">{{ it.space.name }}</span>
          <small class="muted">{{ t('wiki.quickFind.space') }} · {{ it.space.key }}</small>
        </template>
        <template v-else-if="it.kind === 'content'">
          <i :class="it.item.contentType === 'folder' ? 'pi pi-folder' : 'pi pi-file'" aria-hidden="true" />
          <span class="title">{{ it.item.title }}</span>
          <small class="muted">{{ it.item.spaceName }}</small>
        </template>
        <template v-else-if="it.kind === 'task'">
          <i class="pi pi-check-square" aria-hidden="true" />
          <span class="title" dir="auto">{{ it.task.displayNumber }} — {{ it.task.title }}</span>
          <small class="muted" dir="auto">
            {{ t('wiki.quickFind.task') }} · {{ it.task.spaceName
            }}<template v-if="it.task.categoryPath?.length"> · {{ it.task.categoryPath.join(' / ') }}</template>
          </small>
        </template>
        <template v-else-if="it.kind === 'user'">
          <i class="pi pi-user" aria-hidden="true" />
          <span class="title">{{ it.entry.displayName }}</span>
          <small class="muted">{{ t('wiki.quickFind.user') }}{{ it.entry.detail ? ` · ${it.entry.detail}` : '' }}</small>
        </template>
        <template v-else-if="it.kind === 'jira'">
          <i class="pi pi-ticket" aria-hidden="true" />
          <span class="title">{{ t('wiki.quickFind.issueLookup', { key: it.reference }) }}</span>
          <small class="muted">{{ t('wiki.quickFind.issueHint') }}</small>
        </template>
        <template v-else>
          <i :class="it.icon" aria-hidden="true" />
          <span class="title">{{ it.label }}</span>
          <small v-if="it.detail" class="muted">{{ it.detail }}</small>
          <small v-else class="muted">{{ t('wiki.quickFind.command') }}</small>
        </template>
      </li>
      <li v-if="q.trim() && items.length === 0" class="muted empty">{{ t('wiki.quickFind.none') }}</li>
      <li v-if="q.trim().length >= 2" class="text-search" role="option" aria-selected="false" data-testid="palette-text-search" @mousedown.prevent="textSearch">
        <i class="pi pi-sparkles" aria-hidden="true" />
        <span class="title">{{ t('wiki.quickFind.textSearch', { q: q.trim() }) }}</span>
        <small class="muted">{{ t('smartSearch.nav') }}</small>
      </li>
      <li v-if="q.trim().length >= 2" class="text-search" role="option" aria-selected="false" data-testid="palette-fulltext-search" @mousedown.prevent="fulltextSearch">
        <i class="pi pi-search" aria-hidden="true" />
        <span class="title">{{ t('wiki.quickFind.fulltextSearch', { q: q.trim() }) }}</span>
        <small class="muted">{{ t('wiki.quickFind.fulltextSearchHint') }}</small>
      </li>
    </ul>
    <p class="hint muted">{{ t('wiki.quickFind.hint') }}</p>
  </Dialog>
  <ConfluenceResolveDialog v-model:visible="confluenceResolveOpen" />
</template>

<style scoped>
.results { list-style: none; margin: var(--raavi-space-2) 0 0; padding: 0; max-block-size: 22rem; overflow: auto; }
.results li { display: flex; align-items: center; gap: var(--raavi-space-2); padding: var(--raavi-space-2); border-radius: var(--raavi-radius-sm); cursor: pointer; }
.results li.active { background: var(--p-primary-50, rgba(0, 0, 0, 0.05)); }
.title { flex: 1; overflow-wrap: anywhere; }
.muted { color: var(--raavi-text-muted); }
.empty { cursor: default; }
.text-search { border-block-start: 1px solid var(--raavi-border); margin-block-start: var(--raavi-space-1); }
.hint { margin: var(--raavi-space-2) 0 0; font-size: 0.8rem; }
.sr-only { position: absolute; inline-size: 1px; block-size: 1px; overflow: hidden; clip-path: inset(50%); white-space: nowrap; }
</style>
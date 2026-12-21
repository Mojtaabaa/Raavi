<script setup lang="ts">
import CalendarDateInput from '@/app/CalendarDateInput.vue'
import UserAvatar from '@/app/UserAvatar.vue'
import { computed, defineAsyncComponent, onMounted, ref, watch } from 'vue'
import { useI18n } from 'vue-i18n'
import { useRoute, useRouter } from 'vue-router'
import { useConfirm } from 'primevue/useconfirm'
import { useToast } from 'primevue/usetoast'
import Button from 'primevue/button'
import Checkbox from 'primevue/checkbox'
import Dialog from 'primevue/dialog'
import InputText from 'primevue/inputtext'
import Textarea from 'primevue/textarea'
import Select from 'primevue/select'
import SelectButton from 'primevue/selectbutton'
import Tag from 'primevue/tag'
import TaskListGrid from '@/modules/tasks/TaskListGrid.vue'
import {
  tasksApi,
  taskCategoriesApi,
  type Task,
  type TaskAssigneeRole,
  type TaskCategoryAssignmentPreview,
  type TaskChecklist,
  type TaskInboxItem,
  type TaskInboxSourceKind,
  type TaskVisibility,
  type TaskPriority,
  type TaskCategoryTreeNode,
  type TaskTemplateSummary,
  collectTaskCategorySubtreeIds,
} from '@/core/api/tasks'
import TaskCategoryPicker from '@/modules/tasks/TaskCategoryPicker.vue'
import { wikiApi, contentRoute, type Space } from '@/core/api/wiki'
import { errorMessage } from '@/core/api/errors'
import { formatDate } from '@/core/i18n/locales'
import { useLocaleStore } from '@/stores/locale'
import PrincipalPicker from '@/modules/wiki/components/PrincipalPicker.vue'
import TaskCollaborationPanel from '@/modules/tasks/TaskCollaborationPanel.vue'
import TaskTimePanel from '@/modules/tasks/TaskTimePanel.vue'
import TaskKanbanBoard from '@/modules/tasks/TaskKanbanBoard.vue'
import TaskTimelineView from '@/modules/tasks/TaskTimelineView.vue'
import TaskWorkloadView from '@/modules/tasks/TaskWorkloadView.vue'
import TaskAllocationEditor from '@/modules/tasks/TaskAllocationEditor.vue'
import TaskRelatedPagesPanel from '@/modules/tasks/TaskRelatedPagesPanel.vue'
import TaskLinkedJiraPanel from '@/modules/tasks/TaskLinkedJiraPanel.vue'
import TaskCreateWizard from '@/modules/tasks/TaskCreateWizard.vue'
import TaskEditTabs from '@/modules/tasks/TaskEditTabs.vue'
const TaskDetailDialog = defineAsyncComponent(() => import('@/modules/tasks/TaskDetailDialog.vue'))
import TaskInboxKpiBar from '@/modules/tasks/TaskInboxKpiBar.vue'
import { formatDuration } from '@/modules/tasks/duration'
import TaskAiPanel from '@/modules/tasks/TaskAiPanel.vue'
import TaskAnalyticsView from '@/modules/tasks/TaskAnalyticsView.vue'
import AiHandoffDialog from '@/modules/handoff/components/AiHandoffDialog.vue'
import { taskToHandoffText } from '@/modules/handoff/services/contentPrep'
import { googleIntegrationApi, microsoftIntegrationApi, type GoogleTaskItem, type MicrosoftTodoItem } from '@/core/api/googleIntegration'
import { useAuthStore } from '@/stores/auth'
import { useHostStore } from '@/stores/host'
import { presetsForSpace, type TaskFilterPreset } from './taskFilterPresetsStorage'
import {
  removeTaskFilterPresetRemote,
  saveTaskFilterPresetRemote,
  syncTaskFilterPresets,
} from './taskFilterPresetSync'
import { matchesTaskAdvanced, parseTaskAdvancedQuery } from './taskAdvancedSearch'

/**
 * Tasks (Phase 9a + ADR-056). Under a space: create/edit/export need Edit; archive soft-hides.
 * At /tasks: assigned tasks (any role) across viewable spaces. Dates are calendar dates.
 */
const { t, te } = useI18n()
const route = useRoute()
const router = useRouter()
const toast = useToast()
const confirm = useConfirm()
const locale = useLocaleStore()
const auth = useAuthStore()
const host = useHostStore()

const filterPresets = ref<TaskFilterPreset[]>([])
const activePresetId = ref<string>('')
const savePresetOpen = ref(false)
const savePresetName = ref('')

type FormAssignee = { userId: string; name: string; role: TaskAssigneeRole; isPrimary: boolean }
const roleOptions = computed(() =>
  (['Responsible', 'Contributor', 'Reviewer', 'Approver', 'Observer'] as TaskAssigneeRole[]).map((value) => ({
    value,
    label: t(`tasks.role${value}`),
  })),
)

const spaceKey = computed(() => (typeof route.params.key === 'string' ? route.params.key : null))
const tasks = ref<Task[]>([])
const space = ref<Space | null>(null)
const loading = ref(true)
const filter = ref<'Open' | 'Done' | 'All'>('Open')
const sourceKind = ref<TaskInboxSourceKind>('Native')
const inboxItems = ref<TaskInboxItem[]>([])
const sourceKinds = computed(() => [
  { value: 'Native' as const, label: t('tasks.sourceNative') },
  { value: 'Jira' as const, label: t('tasks.sourceJira') },
  { value: 'All' as const, label: t('tasks.sourceAll') },
])
const showArchived = ref(false)
type TaskLayout = 'list' | 'board' | 'timeline' | 'workload' | 'analytics'
const layout = ref<TaskLayout>(
  route.query.view === 'board'
    ? 'board'
    : route.query.view === 'timeline'
      ? 'timeline'
      : route.query.view === 'workload'
        ? 'workload'
        : route.query.view === 'analytics'
          ? 'analytics'
          : 'list',
)
const layoutOptions = computed(() => [
  { value: 'list' as const, label: t('tasks.viewList') },
  { value: 'board' as const, label: t('tasks.viewBoard') },
  { value: 'timeline' as const, label: t('tasks.viewTimeline') },
  { value: 'workload' as const, label: t('tasks.viewWorkload') },
  { value: 'analytics' as const, label: t('tasks.viewAnalytics') },
])
const filters = computed(() => [
  { value: 'Open', label: t('tasks.filterOpen') },
  { value: 'Done', label: t('tasks.filterDone') },
  { value: 'All', label: t('tasks.filterAll') },
])
type SmartFilter = 'all' | 'myDay' | 'planned' | 'important'
const smartFilter = ref<SmartFilter>('all')
const smartFilters = computed(() => [
  { value: 'all' as const, label: t('tasks.smartAll') },
  { value: 'myDay' as const, label: t('tasks.smartMyDay') },
  { value: 'planned' as const, label: t('tasks.smartPlanned') },
  { value: 'important' as const, label: t('tasks.smartImportant') },
])
function todayIso() {
  const d = new Date()
  return `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, '0')}-${String(d.getDate()).padStart(2, '0')}`
}
function matchesSmart(task: Task): boolean {
  if (smartFilter.value === 'all') return true
  if (smartFilter.value === 'important') {
    return task.priority === 'High' || task.priority === 'Highest'
  }
  if (smartFilter.value === 'planned') {
    return task.status !== 'Done' && !!task.dueDate
  }
  if (task.status === 'Done') return false
  const today = todayIso()
  if (task.dueDate && task.dueDate <= today) return true
  if (task.startDate && task.startDate <= today) return true
  return false
}
const priorities = computed(() =>
  (['Lowest', 'Low', 'Normal', 'High', 'Highest'] as TaskPriority[]).map((value) => ({
    value,
    label: t(`tasks.priority${value}`),
  })),
)
const visibilityOptions = computed(() =>
  (['Organizational', 'Confidential'] as TaskVisibility[]).map((value) => ({
    value,
    label: t(`tasks.visibility.${value}`),
  })),
)

const categoryFilterId = ref<string | null>(null)
const categoryTree = ref<TaskCategoryTreeNode[]>([])
const taskTemplates = ref<TaskTemplateSummary[]>([])
const pickerTemplates = computed(() => {
  if (!categoryFilterId.value) return taskTemplates.value
  const subtree = collectTaskCategorySubtreeIds(categoryTree.value, categoryFilterId.value)
  return taskTemplates.value.filter((t) => !t.primaryCategoryId || subtree.has(t.primaryCategoryId))
})
const selectedTemplateId = ref<string | null>(null)
const templateSaving = ref(false)
const saveTemplateOpen = ref(false)
const saveTemplateName = ref('')

const editing = ref<Task | 'new' | null>(null)
const viewingTask = ref<Task | null>(null)
const detailVisible = ref(false)
const handoffOpen = ref(false)
const handoffBody = ref('')
const handoffTitle = ref('')
const handoffSpaceKey = ref('')

function openTaskHandoff(task: Task) {
  handoffBody.value = taskToHandoffText(task)
  handoffTitle.value = task.title
  handoffSpaceKey.value = task.spaceKey
  handoffOpen.value = true
}
const form = ref({
  title: '',
  notes: '',
  dueDate: '',
  startDate: '',
  priority: 'Normal' as TaskPriority,
  progressPercent: '' as string,
  originalEstimateMinutes: '' as string,
  remainingEstimateMinutes: '' as string,
  blockCompleteWhenOpenChildren: true,
  blockCompleteWhenMandatoryIncomplete: true,
  parentTaskId: null as string | null,
  primaryCategoryId: null as string | null,
  visibility: 'Organizational' as TaskVisibility,
  assignees: [] as FormAssignee[],
})
const categoryPreview = ref<TaskCategoryAssignmentPreview | null>(null)
const categoryPreviewLoading = ref(false)
const assigneeTouched = ref(false)
const saving = ref(false)
const children = ref<Task[]>([])
const checklists = ref<TaskChecklist[]>([])
const newChildTitle = ref('')
const newChecklistTitle = ref('')
const newItemTitle = ref<Record<string, string>>({})
const detailLoading = ref(false)
const detailLoadedFor = ref<string | null>(null)

const roots = computed(() => tasks.value.filter((t) => !t.parentTaskId || !tasks.value.some((x) => x.id === t.parentTaskId)))
const advancedQuery = ref('')
const advTokens = computed(() => parseTaskAdvancedQuery(advancedQuery.value))

const displayTasks = computed(() => {
  const base = spaceKey.value ? roots.value : tasks.value
  const today = todayIso()
  return base.filter(matchesSmart).filter((t) => matchesTaskAdvanced(t, advTokens.value, today))
})

const listSearchInput = ref('')
const listSearchQuery = ref('')
let listSearchTimer: ReturnType<typeof setTimeout> | undefined
watch(listSearchInput, (v) => {
  clearTimeout(listSearchTimer)
  listSearchTimer = setTimeout(() => {
    listSearchQuery.value = v
  }, 220)
})

const todayIsoComputed = computed(() => todayIso())

function matchesListSearch(task: Task): boolean {
  const q = listSearchQuery.value.trim().toLocaleLowerCase(locale.locale)
  if (!q) return true
  const hay = [
    task.title,
    task.notes,
    task.displayNumber,
    task.spaceName,
    task.spaceKey,
    ...(task.categoryPath ?? []),
    ...people(task).map((p) => p.name),
  ]
    .filter(Boolean)
    .join(' ')
    .toLocaleLowerCase(locale.locale)
  return hay.includes(q)
}

const gridTasks = computed(() => displayTasks.value.filter(matchesListSearch))

const listFiltersActive = computed(
  () =>
    !!listSearchQuery.value.trim() ||
    !!advancedQuery.value.trim() ||
    smartFilter.value !== 'all' ||
    (spaceKey.value && !!categoryFilterId.value),
)

function clearListFilters() {
  listSearchInput.value = ''
  listSearchQuery.value = ''
  advancedQuery.value = ''
  smartFilter.value = 'all'
  categoryFilterId.value = null
  void load()
}

function primaryName(task: Task) {
  const p = people(task).find((a) => a.role === 'Responsible') ?? people(task)[0]
  return p?.name ?? task.assigneeName ?? null
}

function applyKpiFilter(token: 'overdue' | 'today' | 'week' | 'unassigned' | 'sla' | 'important' | 'attachment') {
  smartFilter.value = 'all'
  listSearchInput.value = ''
  listSearchQuery.value = ''
  const map: Record<typeof token, string> = {
    overdue: 'overdue',
    today: 'today:yes',
    week: 'due7:yes',
    unassigned: 'unassigned:yes',
    sla: 'sla:yes',
    important: 'priority:yes',
    attachment: 'ضمیمه:yes',
  }
  advancedQuery.value = map[token]
  if (token === 'important') smartFilter.value = 'important'
}

function syncViewingTask(updated: Task) {
  if (viewingTask.value?.id === updated.id) viewingTask.value = updated
  tasks.value = tasks.value.map((x) => (x.id === updated.id ? updated : x))
}

async function openTaskDetail(task: Task) {
  viewingTask.value = task
  detailVisible.value = true
  void loadDetail(task.id)
}

function openEditFromDetail() {
  const task = viewingTask.value
  if (!task) return
  detailVisible.value = false
  viewingTask.value = null
  openEditor(task)
}

async function detailToggleComplete(done: boolean) {
  const task = viewingTask.value
  if (!task) return
  try {
    const updated = await (done ? tasksApi.complete(task.id) : tasksApi.reopen(task.id))
    tasks.value = tasks.value.map((x) => (x.id === updated.id ? updated : x))
    if (filter.value !== 'All' && updated.status !== filter.value) {
      detailVisible.value = false
      viewingTask.value = null
      tasks.value = tasks.value.filter((x) => x.status === filter.value)
    } else {
      syncViewingTask(updated)
    }
  } catch (e) {
    fail(e)
    await load()
  }
}

const moveOpen = ref(false)
const moveTarget = ref<Task | null>(null)
const moveCategoryId = ref<string | null>(null)
const moveBusy = ref(false)

function canToggleDone(task: Task) {
  if (task.archivedAt) return false
  return task.status === 'Open' ? task.rights.canComplete : (task.rights.canReopen ?? task.rights.canComplete)
}

function openMoveBoard(task: Task) {
  moveTarget.value = task
  moveCategoryId.value = task.primaryCategoryId
  moveOpen.value = true
}

async function confirmMoveBoard() {
  const task = moveTarget.value
  if (!task || !spaceKey.value) return
  moveBusy.value = true
  try {
    const updated = await tasksApi.update(task, {
      title: task.title,
      notes: task.notes,
      assigneeId: task.assigneeId,
      dueDate: task.dueDate,
      startDate: task.startDate ?? null,
      contentId: task.contentId,
      priority: task.priority,
      primaryCategoryId: moveCategoryId.value,
      setPrimaryCategory: true,
      visibility: task.visibility,
      setVisibility: false,
    })
    tasks.value = tasks.value.map((x) => (x.id === updated.id ? updated : x))
    moveOpen.value = false
    await load()
    toast.add({ severity: 'success', summary: t('tasks.movedBoard'), life: 3000 })
  } catch (e) {
    fail(e)
  } finally {
    moveBusy.value = false
  }
}

const showMineCreate = ref(false)
const mineCreateSpace = ref<string | null>(null)
const mineCreateTitle = ref('')
const mineCreateBusy = ref(false)
const creatableSpaces = ref<{ key: string; name: string }[]>([])

async function loadCreatableSpaces() {
  if (spaceKey.value) {
    creatableSpaces.value = []
    return
  }

  try {
    const list = await wikiApi.spaces({ includeArchived: false })
    const picks: { key: string; name: string }[] = []
    await Promise.all(
      list.slice(0, 40).map(async (s) => {
        try {
          const sp = (await wikiApi.space(s.key)).value
          if (sp.rights.canCreate) picks.push({ key: s.key, name: sp.name })
        } catch {
          /* skip */
        }
      }),
    )
    creatableSpaces.value = picks.sort((a, b) => a.name.localeCompare(b.name))
  } catch {
    creatableSpaces.value = []
  }
}

async function confirmMineCreate() {
  if (!mineCreateSpace.value || !mineCreateTitle.value.trim()) return
  mineCreateBusy.value = true
  try {
    const task = await tasksApi.create(mineCreateSpace.value, {
      title: mineCreateTitle.value.trim(),
      notes: null,
      assigneeId: null,
      dueDate: null,
      contentId: null,
    })
    showMineCreate.value = false
    mineCreateTitle.value = ''
    await router.push({ name: 'space-tasks', params: { key: mineCreateSpace.value }, query: { task: task.id } })
  } catch (e) {
    fail(e)
  } finally {
    mineCreateBusy.value = false
  }
}
const childrenOf = (id: string) => tasks.value.filter((t) => t.parentTaskId === id)

const fail = (e: unknown) => toast.add({ severity: 'error', summary: errorMessage(e, t, te), life: 6000 })

async function createFromTemplate() {
  if (!spaceKey.value || !selectedTemplateId.value) return
  try {
    const task = await tasksApi.createFromTemplate(spaceKey.value, selectedTemplateId.value)
    selectedTemplateId.value = null
    await load()
    void openTaskDetail(task)
    toast.add({ severity: 'success', summary: t('tasks.templateApplied'), life: 2500 })
  } catch (e) {
    fail(e)
  }
}

async function pushGoogleTasks() {
  if (!editing.value || editing.value === 'new') return
  pushGoogleTasksBusy.value = true
  try {
    const res = await tasksApi.pushGoogleTasks(editing.value.id)
    toast.add({ severity: 'success', summary: t('tasks.googleTasksPushed'), life: 3500 })
    if (res.webUrl) window.open(res.webUrl, '_blank', 'noopener')
  } catch (e) {
    fail(e)
  } finally {
    pushGoogleTasksBusy.value = false
  }
}

async function pushMicrosoftTodo() {
  if (!editing.value || editing.value === 'new') return
  pushMicrosoftTodoBusy.value = true
  try {
    const res = await tasksApi.pushMicrosoftTodo(editing.value.id)
    toast.add({ severity: 'success', summary: t('tasks.microsoftTodoPushed'), life: 3500 })
    if (res.webUrl) window.open(res.webUrl, '_blank', 'noopener')
  } catch (e) {
    fail(e)
  } finally {
    pushMicrosoftTodoBusy.value = false
  }
}

async function confirmSaveTemplate() {
  if (!editing.value || editing.value === 'new' || !saveTemplateName.value.trim()) return
  templateSaving.value = true
  try {
    await tasksApi.saveAsTemplate(editing.value.id, { name: saveTemplateName.value.trim() })
    saveTemplateOpen.value = false
    saveTemplateName.value = ''
    if (spaceKey.value) {
      if (!space.value) space.value = (await wikiApi.space(spaceKey.value)).value
      await loadTaskTemplates()
    }
    toast.add({ severity: 'success', summary: t('tasks.templateSaved'), life: 2500 })
  } catch (e) {
    fail(e)
  } finally {
    templateSaving.value = false
  }
}
const canCreate = computed(() => !!spaceKey.value && !!space.value?.rights.canCreate)
const canBulk = computed(() => !!spaceKey.value && layout.value === 'list' && sourceKind.value === 'Native' && !!space.value?.rights.canCreate)
const bulkMode = ref(false)
const bulkIds = ref<string[]>([])
const bulkBusy = ref(false)
const googleTasks = ref<GoogleTaskItem[]>([])
const googleTasksLoading = ref(false)
const microsoftTodoTasks = ref<MicrosoftTodoItem[]>([])
const microsoftTodoLoading = ref(false)
const pushMicrosoftTodoBusy = ref(false)
const pushGoogleTasksBusy = ref(false)

function toggleBulkPick(id: string) {
  const set = new Set(bulkIds.value)
  if (set.has(id)) set.delete(id)
  else set.add(id)
  bulkIds.value = [...set]
}

async function runBulk(operation: 'archive' | 'complete') {
  if (!spaceKey.value || bulkIds.value.length === 0) return
  bulkBusy.value = true
  try {
    const res = await tasksApi.bulk(spaceKey.value, { operation, taskIds: bulkIds.value })
    bulkIds.value = []
    bulkMode.value = false
    await load()
    toast.add({ severity: res.failed ? 'warn' : 'success', summary: t('tasks.bulkResult', { ok: res.succeeded, fail: res.failed }), life: 4000 })
  } catch (e) {
    fail(e)
  } finally {
    bulkBusy.value = false
  }
}

const dueLabel = (d: string | null) => (d ? formatDate(`${d}T00:00:00Z`, locale.locale, { dateStyle: 'medium', timeZone: 'UTC' }) : '')
const people = (task: Task) => (task.assignees?.length ? task.assignees : task.assigneeId ? [{ userId: task.assigneeId, name: task.assigneeName, role: 'Responsible', isPrimary: true }] : [])

async function loadTaskTemplates() {
  if (!spaceKey.value || !space.value?.rights.canCreate) {
    taskTemplates.value = []
    categoryTree.value = []
    return
  }
  const [tpls, tree] = await Promise.all([tasksApi.taskTemplates(spaceKey.value), taskCategoriesApi.tree(false)])
  taskTemplates.value = tpls
  categoryTree.value = tree
}

async function load() {
  loading.value = true
  try {
    const status = filter.value === 'All' ? undefined : filter.value
    if (spaceKey.value) {
      const spacePromise = space.value?.key === spaceKey.value ? Promise.resolve(space.value) : wikiApi.space(spaceKey.value).then((r) => r.value)
      if (layout.value === 'board' || layout.value === 'timeline' || layout.value === 'workload') {
        space.value = await spacePromise
      } else {
        if (categoryFilterId.value) {
          const [rows, sp] = await Promise.all([
            tasksApi.list(spaceKey.value, status, { archived: showArchived.value, category: categoryFilterId.value }),
            spacePromise,
          ])
          inboxItems.value = []
          tasks.value = rows
          space.value = sp
        } else {
          const [items, sp] = await Promise.all([
            tasksApi.inbox(spaceKey.value, { status, sourceKind: sourceKind.value, archived: showArchived.value }),
            spacePromise,
          ])
          inboxItems.value = items
          tasks.value = items.filter((i) => i.task).map((i) => i.task!)
          space.value = sp
        }
      }
      await loadTaskTemplates()
    } else {
      layout.value = 'list'
      await tasksApi.syncExternalTodos().catch(() => undefined)
      const items = await tasksApi.mineInbox({ status, sourceKind: sourceKind.value })
      inboxItems.value = items
      tasks.value = items.filter((i) => i.task).map((i) => i.task!)
      googleTasksLoading.value = true
      microsoftTodoLoading.value = true
      const [gTasks, msTasks] = await Promise.all([
        googleIntegrationApi.tasks().catch(() => [] as GoogleTaskItem[]),
        microsoftIntegrationApi.todoTasks().catch(() => [] as MicrosoftTodoItem[]),
      ])
      googleTasks.value = gTasks
      microsoftTodoTasks.value = msTasks
      googleTasksLoading.value = false
      microsoftTodoLoading.value = false
    }
  } catch (e) {
    fail(e)
  } finally {
    loading.value = false
  }
}
onMounted(() => {
  void syncPresets().then(() => load())
  void loadCreatableSpaces()
})
watch([filter, spaceKey, showArchived, layout, sourceKind, categoryFilterId], () => {
  void load()
  void loadCreatableSpaces()
})
watch(pickerTemplates, (opts) => {
  if (selectedTemplateId.value && !opts.some((t) => t.id === selectedTemplateId.value)) selectedTemplateId.value = null
})

function refreshPresets() {
  filterPresets.value = presetsForSpace(host.tenant?.slug, auth.me?.id, spaceKey.value)
}

async function syncPresets() {
  await syncTaskFilterPresets(host.tenant?.slug, auth.me?.id)
  refreshPresets()
}

const presetOptions = computed(() => [
  { id: '', name: t('tasks.filterPresetNone') },
  ...filterPresets.value,
])

function applyPreset(id: string | null | undefined) {
  activePresetId.value = id ?? ''
  if (!id) return
  const p = filterPresets.value.find((x) => x.id === id)
  if (!p) return
  filter.value = p.state.filter
  sourceKind.value = p.state.sourceKind
  showArchived.value = p.state.showArchived
  layout.value = p.state.layout
}

function openSavePreset() {
  savePresetName.value = ''
  savePresetOpen.value = true
}

async function confirmSavePreset() {
  const name = savePresetName.value.trim()
  if (!name) return
  await saveTaskFilterPresetRemote(host.tenant?.slug, auth.me?.id, {
    name,
    spaceKey: spaceKey.value,
    state: {
      filter: filter.value,
      sourceKind: sourceKind.value,
      showArchived: showArchived.value,
      layout: layout.value,
    },
  })
  refreshPresets()
  const saved = filterPresets.value.find((p) => p.name === name)
  activePresetId.value = saved?.id ?? ''
  savePresetOpen.value = false
  toast.add({ severity: 'success', summary: t('tasks.filterPresetSaved'), life: 2500 })
}

async function deletePreset() {
  if (!activePresetId.value) return
  const id = activePresetId.value
  await removeTaskFilterPresetRemote(host.tenant?.slug, auth.me?.id, id)
  refreshPresets()
  activePresetId.value = ''
}

watch(spaceKey, () => {
  refreshPresets()
  activePresetId.value = ''
})

watch(layout, (v) => {
  if (!spaceKey.value) return
  const want = v === 'list' ? undefined : v
  const cur = typeof route.query.view === 'string' ? route.query.view : undefined
  if (want === cur || (!want && !cur)) return
  const query = { ...route.query }
  if (want) query.view = want
  else delete query.view
  router.replace({ query })
})

watch(
  () => route.query.view,
  (v) => {
    const next: TaskLayout =
      spaceKey.value && (v === 'board' || v === 'timeline' || v === 'workload' || v === 'analytics')
        ? (v as TaskLayout)
        : 'list'
    if (layout.value !== next) layout.value = next
  },
)

async function openTaskFromQuery() {
  const taskId = typeof route.query.task === 'string' ? route.query.task : null
  if (!taskId) return
  try {
    const task = await tasksApi.one(taskId)
    void openTaskDetail(task)
    const query = { ...route.query }
    delete query.task
    router.replace({ query })
  } catch (e) {
    fail(e)
  }
}

watch(() => route.query.task, () => void openTaskFromQuery(), { immediate: true })

function openNewFromQuery() {
  if (route.query.new !== '1') return
  if (spaceKey.value && canCreate.value) {
    openEditor('new')
    const titleQ = typeof route.query.title === 'string' ? route.query.title.trim() : ''
    if (titleQ) {
      form.value.title = titleQ.slice(0, 500)
      if (!form.value.notes && typeof route.query.notes === 'string') {
        form.value.notes = route.query.notes.slice(0, 4000)
      }
    }
  }
  const query = { ...route.query }
  delete query.new
  delete query.title
  delete query.notes
  router.replace({ query })
}

watch(
  () => [route.query.new, spaceKey.value, space.value?.rights.canCreate],
  () => openNewFromQuery(),
  { immediate: true },
)

async function openInboxNativeTask(taskId: string) {
  try {
    const local = tasks.value.find((t) => t.id === taskId)
    void openTaskDetail(local ?? (await tasksApi.one(taskId)))
  } catch (e) {
    fail(e)
  }
}

async function toggle(task: Task) {
  try {
    const updated = await (task.status === 'Open' ? tasksApi.complete(task.id) : tasksApi.reopen(task.id))
    tasks.value = tasks.value.map((x) => (x.id === updated.id ? updated : x))
    if (filter.value !== 'All') tasks.value = tasks.value.filter((x) => x.status === filter.value)
  } catch (e) {
    fail(e)
    await load()
  }
}

function openEditor(task: Task | 'new') {
  detailVisible.value = false
  viewingTask.value = null
  editing.value = task
  if (task === 'new') {
    form.value = {
      title: '', notes: '', dueDate: '', startDate: '', priority: 'Normal', progressPercent: '',
      originalEstimateMinutes: '', remainingEstimateMinutes: '',
      blockCompleteWhenOpenChildren: true, blockCompleteWhenMandatoryIncomplete: true, parentTaskId: null, primaryCategoryId: null, visibility: 'Organizational', assignees: [],
    }
    categoryPreview.value = null
    assigneeTouched.value = false
    children.value = []
    checklists.value = []
    return
  }
  form.value = {
    title: task.title,
    notes: task.notes ?? '',
    dueDate: task.dueDate ?? '',
    startDate: task.startDate ?? '',
    priority: task.priority ?? 'Normal',
    progressPercent: task.progressPercent == null ? '' : String(task.progressPercent),
    originalEstimateMinutes: task.originalEstimateMinutes == null ? '' : String(task.originalEstimateMinutes),
    remainingEstimateMinutes: task.remainingEstimateMinutes == null ? '' : String(task.remainingEstimateMinutes),
    blockCompleteWhenOpenChildren: task.blockCompleteWhenOpenChildren !== false,
    blockCompleteWhenMandatoryIncomplete: task.blockCompleteWhenMandatoryIncomplete !== false,
    parentTaskId: task.parentTaskId,
    primaryCategoryId: task.primaryCategoryId,
    visibility: task.visibility ?? 'Organizational',
    assignees: people(task).map((a) => ({
      userId: a.userId,
      name: a.name ?? '',
      role: (a.role as TaskAssigneeRole) || 'Contributor',
      isPrimary: a.role === 'Responsible',
    })),
  }
  void loadDetail(task.id)
}

async function loadDetail(taskId: string, force = false) {
  if (!force && detailLoadedFor.value === taskId) return
  detailLoading.value = true
  try {
    const [kids, lists] = await Promise.all([tasksApi.children(taskId), tasksApi.checklists(taskId)])
    children.value = kids
    checklists.value = lists
    detailLoadedFor.value = taskId
  } catch (e) {
    fail(e)
  } finally {
    detailLoading.value = false
  }
}

async function refreshCategoryPreview() {
  if (!spaceKey.value || !form.value.primaryCategoryId) {
    categoryPreview.value = null
    return
  }
  categoryPreviewLoading.value = true
  try {
    const primary = form.value.assignees.find((a) => a.role === 'Responsible')
    const preview = await taskCategoriesApi.resolveAssignment({
      spaceKey: spaceKey.value,
      categoryId: form.value.primaryCategoryId,
      manualAssigneeUserId: primary?.userId ?? null,
    })
    categoryPreview.value = preview
    if (
      !assigneeTouched.value &&
      preview.assigneeUserId &&
      !form.value.assignees.some((a) => a.role === 'Responsible')
    ) {
      form.value.assignees.push({
        userId: preview.assigneeUserId,
        name: preview.assigneeName ?? '',
        role: 'Responsible',
        isPrimary: true,
      })
    }
    if (!assigneeTouched.value && preview.defaultPriority && editing.value === 'new') {
      const p = preview.defaultPriority as TaskPriority
      if (['Lowest', 'Low', 'Normal', 'High', 'Highest'].includes(p)) form.value.priority = p
    }
  } catch (e) {
    categoryPreview.value = null
  } finally {
    categoryPreviewLoading.value = false
  }
}

watch(
  () => [form.value.primaryCategoryId, spaceKey.value, form.value.assignees.map((a) => a.userId).join(',')] as const,
  () => void refreshCategoryPreview(),
)

function pickAssignee(s: { subjectType: string; subjectId: string | null; name: string }) {
  if (s.subjectType !== 'User' || !s.subjectId) return
  assigneeTouched.value = true
  if (form.value.assignees.some((a) => a.userId === s.subjectId)) return
  const needsResponsible = !form.value.assignees.some((a) => a.role === 'Responsible')
  form.value.assignees.push({
    userId: s.subjectId,
    name: s.name,
    role: needsResponsible ? 'Responsible' : 'Contributor',
    isPrimary: needsResponsible,
  })
}

function setAssigneeRole(userId: string, role: TaskAssigneeRole) {
  const list = form.value.assignees
  const target = list.find((a) => a.userId === userId)
  if (!target) return
  if (role === 'Responsible') {
    for (const a of list) a.isPrimary = a.userId === userId
  }
  target.role = role
  target.isPrimary = role === 'Responsible'
  // Only one Responsible: demote others.
  if (role === 'Responsible') {
    for (const a of list) {
      if (a.userId !== userId && a.role === 'Responsible') {
        a.role = 'Contributor'
        a.isPrimary = false
      }
    }
  }
}

function dropAssignee(userId: string) {
  assigneeTouched.value = true
  form.value.assignees = form.value.assignees.filter((a) => a.userId !== userId)
}

async function save() {
  const target = editing.value
  if (!target || !form.value.title.trim()) return
  saving.value = true
  const responsibles = form.value.assignees.filter((a) => a.role === 'Responsible')
  if (responsibles.length > 1) {
    toast.add({ severity: 'warn', summary: t('tasks.oneResponsible'), life: 5000 })
    saving.value = false
    return
  }
  const primary = responsibles[0] ?? null
  const progressRaw = form.value.progressPercent.trim()
  const progressPercent = progressRaw === '' ? null : Math.min(100, Math.max(0, Number.parseInt(progressRaw, 10) || 0))
  const parseMinutes = (raw: string) => {
    const t = raw.trim()
    if (t === '') return null
    const n = Number.parseInt(t, 10)
    return Number.isFinite(n) && n >= 0 ? n : null
  }
  const body = {
    title: form.value.title.trim(),
    notes: form.value.notes.trim() || null,
    assigneeId: primary?.userId ?? null,
    dueDate: form.value.dueDate || null,
    startDate: form.value.startDate || null,
    contentId: target === 'new' ? null : target.contentId,
    priority: form.value.priority,
    progressPercent,
    originalEstimateMinutes: parseMinutes(form.value.originalEstimateMinutes),
    remainingEstimateMinutes: parseMinutes(form.value.remainingEstimateMinutes),
    parentTaskId: form.value.parentTaskId,
    blockCompleteWhenOpenChildren: form.value.blockCompleteWhenOpenChildren,
    blockCompleteWhenMandatoryIncomplete: form.value.blockCompleteWhenMandatoryIncomplete,
    assignees: form.value.assignees.map((a) => ({
      userId: a.userId,
      role: a.role,
      isPrimary: a.role === 'Responsible',
    })),
    primaryCategoryId: form.value.primaryCategoryId,
    ...(target !== 'new' ? { setPrimaryCategory: true } : {}),
    visibility: form.value.visibility,
    setVisibility: true,
  }
  try {
    if (target === 'new') await tasksApi.create(spaceKey.value!, body)
    else await tasksApi.update(target, body)
    editing.value = null
    await load()
  } catch (e) {
    fail(e)
  } finally {
    saving.value = false
  }
}

function remove(task: Task) {
  confirm.require({
    header: t('common.confirmTitle'),
    message: t('tasks.confirmDelete', { title: task.title }),
    acceptLabel: t('common.yes'),
    rejectLabel: t('common.no'),
    accept: async () => {
      try {
        await tasksApi.remove(task.id)
        tasks.value = tasks.value.filter((x) => x.id !== task.id)
      } catch (e) {
        fail(e)
      }
    },
  })
}

async function archiveOrRestore(task: Task) {
  try {
    const updated = await (task.archivedAt ? tasksApi.restore(task.id) : tasksApi.archive(task.id))
    if (!showArchived.value && updated.archivedAt) {
      tasks.value = tasks.value.filter((x) => x.id !== updated.id)
    } else {
      tasks.value = tasks.value.map((x) => (x.id === updated.id ? updated : x))
    }
  } catch (e) {
    fail(e)
  }
}

function openAsChild(parent: Task) {
  openEditor('new')
  form.value.parentTaskId = parent.id
}

async function addChild() {
  const parent = editing.value
  if (parent === 'new' || !parent || !spaceKey.value || !newChildTitle.value.trim()) return
  try {
    await tasksApi.create(spaceKey.value, {
      title: newChildTitle.value.trim(), notes: null, assigneeId: null, dueDate: null, startDate: null,
      contentId: null, priority: 'Normal', parentTaskId: parent.id, assignees: [],
    })
    newChildTitle.value = ''
    await Promise.all([load(), loadDetail(parent.id)])
  } catch (e) {
    fail(e)
  }
}

async function promoteCurrent() {
  const parent = editing.value
  if (parent === 'new' || !parent) return
  try {
    const updated = await tasksApi.promote(parent.id)
    editing.value = updated
    form.value.parentTaskId = null
    await load()
  } catch (e) {
    fail(e)
  }
}

async function addChecklist() {
  const parent = editing.value
  if (parent === 'new' || !parent || !newChecklistTitle.value.trim()) return
  try {
    await tasksApi.createChecklist(parent.id, newChecklistTitle.value.trim())
    newChecklistTitle.value = ''
    checklists.value = await tasksApi.checklists(parent.id)
  } catch (e) {
    fail(e)
  }
}

async function addItem(checklistId: string) {
  const title = (newItemTitle.value[checklistId] ?? '').trim()
  if (!title || editing.value === 'new' || !editing.value) return
  try {
    await tasksApi.addChecklistItem(checklistId, { title, isRequired: false })
    newItemTitle.value[checklistId] = ''
    checklists.value = await tasksApi.checklists(editing.value.id)
  } catch (e) {
    fail(e)
  }
}

async function toggleItem(itemId: string, done: boolean) {
  if (editing.value === 'new' || !editing.value) return
  try {
    await tasksApi.updateChecklistItem(itemId, { isDone: done })
    checklists.value = await tasksApi.checklists(editing.value.id)
  } catch (e) {
    fail(e)
  }
}

async function toggleRequired(itemId: string, required: boolean) {
  if (editing.value === 'new' || !editing.value) return
  try {
    await tasksApi.updateChecklistItem(itemId, { isRequired: required })
    checklists.value = await tasksApi.checklists(editing.value.id)
  } catch (e) {
    fail(e)
  }
}

async function removeItem(itemId: string) {
  if (editing.value === 'new' || !editing.value) return
  try {
    await tasksApi.deleteChecklistItem(itemId)
    checklists.value = await tasksApi.checklists(editing.value.id)
  } catch (e) {
    fail(e)
  }
}
</script>

<template>
  <section :class="['tasks', { 'tasks-inbox': !spaceKey }]" data-testid="tasks">
    <header class="head">
      <div class="title-block">
        <h1>{{ spaceKey ? t('tasks.spaceTitle', { name: space?.name ?? spaceKey }) : t('tasks.myTitle') }}</h1>
        <p v-if="!spaceKey" class="muted inbox-lead" data-testid="task-inbox-lead">{{ t('tasks.inboxLead') }}</p>
      </div>
      <div class="tools">
        <SelectButton v-if="spaceKey" v-model="layout" :options="layoutOptions" option-label="label" option-value="value" :allow-empty="false" :aria-label="t('tasks.layout')" data-testid="task-layout" />
        <SelectButton v-model="filter" :options="filters" option-label="label" option-value="value" :allow-empty="false" :aria-label="t('tasks.filter')" />
        <div v-if="layout === 'list' && sourceKind === 'Native'" class="inbox-search">
          <InputText
            v-model="listSearchInput"
            type="search"
            :placeholder="t('tasks.inboxSearchPlaceholder')"
            :aria-label="t('tasks.inboxSearch')"
            data-testid="task-inbox-search"
            class="inbox-search-input"
          />
        </div>
        <SelectButton
          v-if="layout === 'list'"
          v-model="smartFilter"
          :options="smartFilters"
          option-label="label"
          option-value="value"
          :allow-empty="false"
          :aria-label="t('tasks.smartFilter')"
          data-testid="task-smart-filter"
        />
        <Button
          v-if="layout === 'list' && listFiltersActive"
          type="button"
          text
          size="small"
          icon="pi pi-filter-slash"
          :label="t('tasks.clearFilters')"
          data-testid="task-clear-filters"
          @click="clearListFilters"
        />
        <div v-if="layout === 'list'" class="adv-search">
          <InputText
            v-model="advancedQuery"
            type="search"
            :placeholder="t('tasks.advancedSearchPlaceholder')"
            :aria-label="t('tasks.advancedSearch')"
            data-testid="task-advanced-search"
            class="adv-search-input"
          />
          <p class="muted small adv-hint">{{ t('tasks.advancedSearchHint') }}</p>
        </div>
        <Select
          v-if="spaceKey"
          v-model="activePresetId"
          :options="presetOptions"
          option-label="name"
          option-value="id"
          :aria-label="t('tasks.filterPresets')"
          data-testid="task-filter-preset"
          @update:model-value="applyPreset"
        />
        <Button v-if="spaceKey" type="button" text size="small" icon="pi pi-save" :label="t('tasks.saveFilterPreset')" data-testid="task-save-preset" @click="openSavePreset" />
        <Button
          v-if="activePresetId"
          type="button"
          text
          size="small"
          severity="danger"
          icon="pi pi-trash"
          :aria-label="t('tasks.deleteFilterPreset')"
          @click="deletePreset"
        />
        <div v-if="spaceKey && layout === 'list'" class="category-filter">
          <TaskCategoryPicker v-model="categoryFilterId" input-id="task-category-filter" />
          <nav v-if="categoryFilterId" class="cat-search-links" :aria-label="t('tasks.categories.searchInCategory')">
            <RouterLink
              :to="{ name: 'search', query: { scope: 'tasks', taskCategory: categoryFilterId, ...(spaceKey ? { space: spaceKey } : {}) } }"
              class="cat-search-link"
              data-testid="tasks-smart-search-category"
            >
              {{ t('tasks.categories.smartSearchInCategory') }}
            </RouterLink>
            <RouterLink
              :to="{ name: 'wiki-search', query: { taskCategory: categoryFilterId, ...(spaceKey ? { spaces: spaceKey } : {}) } }"
              class="cat-search-link"
              data-testid="tasks-wiki-search-category"
            >
              {{ t('tasks.categories.wikiSearchInCategory') }}
            </RouterLink>
          </nav>
          <Button
            v-if="categoryFilterId"
            type="button"
            text
            icon="pi pi-times"
            :aria-label="t('tasks.categories.clearFilter')"
            @click="categoryFilterId = null; load()"
          />
        </div>
        <SelectButton v-if="layout === 'list' && !categoryFilterId" v-model="sourceKind" :options="sourceKinds" option-label="label" option-value="value" :allow-empty="false" :aria-label="t('tasks.sourceKind')" data-testid="task-source-kind" />
        <label v-if="spaceKey" class="archived">
          <Checkbox v-model="showArchived" binary input-id="tasks-archived" data-testid="show-archived" />
          <span>{{ t('tasks.showArchived') }}</span>
        </label>
        <Select
          v-if="canCreate && pickerTemplates.length"
          v-model="selectedTemplateId"
          :options="pickerTemplates"
          option-label="name"
          option-value="id"
          :placeholder="t('tasks.pickTemplate')"
          show-clear
          data-testid="task-template-pick"
        />
        <Button
          v-if="canCreate && selectedTemplateId"
          type="button"
          icon="pi pi-copy"
          :label="t('tasks.fromTemplate')"
          data-testid="task-from-template"
          @click="createFromTemplate"
        />
        <Button
          v-if="!spaceKey && creatableSpaces.length"
          icon="pi pi-plus"
          :label="t('tasks.new')"
          data-testid="new-task-mine"
          @click="showMineCreate = true"
        />
        <Button v-if="canCreate" icon="pi pi-plus" :label="t('tasks.new')" data-testid="new-task" @click="openEditor('new')" />
        <Button v-if="spaceKey" as="a" :href="tasksApi.exportUrl(spaceKey)" icon="pi pi-download" text :label="t('tasks.export')" data-testid="export-tasks" />
        <template v-if="canBulk">
          <Button
            type="button"
            text
            :icon="bulkMode ? 'pi pi-check-square' : 'pi pi-stop'"
            :label="bulkMode ? t('tasks.bulkDone') : t('tasks.bulkSelect')"
            data-testid="task-bulk-mode"
            @click="bulkMode = !bulkMode; bulkIds = []"
          />
          <Button v-if="bulkMode && bulkIds.length" type="button" severity="secondary" :loading="bulkBusy" icon="pi pi-box" :label="t('tasks.bulkArchive')" data-testid="task-bulk-archive" @click="runBulk('archive')" />
          <Button v-if="bulkMode && bulkIds.length" type="button" :loading="bulkBusy" icon="pi pi-check" :label="t('tasks.bulkComplete')" data-testid="task-bulk-complete" @click="runBulk('complete')" />
        </template>
      </div>
    </header>

    <TaskAiPanel
      v-if="spaceKey && layout === 'list'"
      :space-key="spaceKey"
      :task-id="editing && editing !== 'new' ? editing.id : null"
      :can-create="canCreate"
      data-testid="task-ai-wrap"
      @task-created="load"
    />

    <TaskKanbanBoard
      v-if="spaceKey && layout === 'board'"
      :space-key="spaceKey"
      :filter="filter"
      :show-archived="showArchived"
      :category-id="categoryFilterId"
      @fail="fail"
    />
    <TaskTimelineView
      v-else-if="spaceKey && layout === 'timeline'"
      :space-key="spaceKey"
      :filter="filter"
      :show-archived="showArchived"
      @fail="fail"
    />
    <TaskWorkloadView
      v-else-if="spaceKey && layout === 'workload'"
      :space-key="spaceKey"
      :show-archived="showArchived"
      @fail="fail"
    />
    <TaskAnalyticsView
      v-else-if="spaceKey && layout === 'analytics'"
      :space-key="spaceKey"
      :show-archived="showArchived"
      :category-id="categoryFilterId"
      @fail="fail"
    />
    <p v-else-if="loading && layout === 'list'" class="muted" role="status" aria-busy="true">{{ t('common.loading') }}</p>
    <template v-else-if="layout === 'list'">
      <TaskInboxKpiBar
        v-if="sourceKind === 'Native' && displayTasks.length"
        :tasks="gridTasks.length ? gridTasks : displayTasks"
        :today-iso="todayIsoComputed"
        class="mb-2"
        @filter="applyKpiFilter"
      />
      <p v-if="filter === 'Done'" class="muted done-hint" data-testid="task-done-hint">{{ t('tasks.doneFilterHint') }}</p>
      <p
        v-if="!loading && sourceKind === 'Native' && gridTasks.length === 0"
        class="muted"
        data-testid="no-tasks"
      >
        {{ displayTasks.length === 0 ? (spaceKey ? t('tasks.noneSpace') : t('tasks.noneMine')) : t('tasks.inboxSearchEmpty') }}
      </p>
      <p v-else-if="!loading && sourceKind !== 'Native' && inboxItems.length === 0" class="muted" data-testid="no-tasks">
        {{ spaceKey ? t('tasks.noneSpace') : t('tasks.noneMine') }}
      </p>
      <TaskListGrid
        v-else-if="sourceKind === 'Native'"
        :loading="loading"
        :tasks="gridTasks"
        :variant="spaceKey ? 'space' : 'inbox'"
        :bulk-mode="!!(spaceKey && bulkMode)"
        :bulk-ids="bulkIds"
        :can-toggle-done="canToggleDone"
        :due-label="dueLabel"
        :primary-name="primaryName"
        @row-click="(task) => openTaskDetail(task)"
        @open="openTaskDetail"
        @toggle="toggle"
        @handoff="openTaskHandoff"
        @move-board="openMoveBoard"
        @add-child="openAsChild"
        @archive="archiveOrRestore"
        @remove="remove"
        @toggle-bulk="toggleBulkPick"
      />
      <p
        v-if="sourceKind === 'Native' && gridTasks.length"
        class="grid-meta muted"
        data-testid="task-grid-count"
      >
        {{ t('tasks.gridShowing', { n: gridTasks.length, total: displayTasks.length }) }}
      </p>
      <ul v-else class="list">
        <li
          v-for="item in inboxItems"
          :key="`${item.sourceKind}-${item.external?.linkId ?? item.task?.id}`"
          :class="['task', { external: !!item.external, done: item.task?.status === 'Done' || item.external?.isDone, archived: !!item.task?.archivedAt }]"
          data-testid="task-inbox-row"
        >
          <template v-if="item.task">
            <Checkbox
              :model-value="item.task.status === 'Done'"
              binary
              :disabled="!canToggleDone(item.task)"
              :input-id="`t-${item.task.id}`"
              v-tooltip.bottom="item.task.status === 'Open' ? t('tasks.tipComplete') : t('tasks.tipReopen')"
              @update:model-value="toggle(item.task)"
            />
            <div class="body">
              <button type="button" class="title title-open" dir="auto" :aria-label="t('tasks.openTask', { title: item.task.title })" @click="openTaskDetail(item.task)">
                {{ item.task.title }}
              </button>
              <p class="meta"><Tag severity="info" :value="t('tasks.sourceNative')" /></p>
            </div>
            <div v-if="item.task.rights.canEdit" class="actions">
              <Button text rounded size="small" icon="pi pi-pencil" :aria-label="t('common.edit')" @click="openTaskDetail(item.task)" />
            </div>
          </template>
          <template v-else-if="item.external">
            <Tag severity="contrast" :value="t('tasks.sourceJira')" />
            <div class="body">
              <a v-if="item.external.issueUrl" :href="item.external.issueUrl" target="_blank" rel="noopener" class="title" dir="ltr">{{ item.external.issueKey }}</a>
              <span v-else class="title" dir="ltr">{{ item.external.issueKey }}</span>
              <p v-if="item.external.summary" class="notes" dir="auto">{{ item.external.summary }}</p>
              <p class="meta">
                <Tag v-if="item.external.status" severity="secondary" :value="item.external.status" />
                <span v-if="item.external.taskTitle">· {{ t('tasks.jiraLinkedTask', { title: item.external.taskTitle }) }}</span>
                <span>· {{ item.external.connectorName }}</span>
              </p>
            </div>
            <div class="actions">
              <Button text rounded size="small" icon="pi pi-pencil" :aria-label="t('common.edit')" @click="openInboxNativeTask(item.external.taskId)" />
            </div>
          </template>
        </li>
      </ul>
    </template>

    <aside v-if="!spaceKey && layout === 'list'" class="google-tasks surface-card border-round p-3 mt-3" data-testid="google-tasks-panel">
      <h2 class="google-tasks-title">{{ t('tasks.googleTasksTitle') }}</h2>
      <p class="muted google-tasks-hint">{{ t('tasks.googleTasksHint') }}</p>
      <p v-if="googleTasksLoading" class="muted" role="status" aria-busy="true">{{ t('common.loading') }}</p>
      <p v-else-if="!googleTasks.length" class="muted">{{ t('tasks.googleTasksEmpty') }}</p>
      <ul v-else class="google-tasks-list">
        <li v-for="g in googleTasks" :key="g.id" class="google-tasks-row">
          <span class="google-tasks-name" dir="auto">{{ g.title }}</span>
          <a v-if="g.webUrl" class="google-tasks-link" :href="g.webUrl" target="_blank" rel="noopener">{{ t('tasks.googleTasksOpen') }}</a>
        </li>
      </ul>
    </aside>
    <aside v-if="!spaceKey && layout === 'list'" class="google-tasks surface-card border-round p-3 mt-3" data-testid="microsoft-todo-panel">
      <h2 class="google-tasks-title">{{ t('tasks.microsoftTodoTitle') }}</h2>
      <p class="muted google-tasks-hint">{{ t('tasks.microsoftTodoHint') }}</p>
      <p v-if="microsoftTodoLoading" class="muted" role="status" aria-busy="true">{{ t('common.loading') }}</p>
      <p v-else-if="!microsoftTodoTasks.length" class="muted">{{ t('tasks.microsoftTodoEmpty') }}</p>
      <ul v-else class="google-tasks-list">
        <li v-for="m in microsoftTodoTasks" :key="m.id" class="google-tasks-row">
          <span class="google-tasks-name" dir="auto">{{ m.title }}</span>
          <a v-if="m.webUrl" class="google-tasks-link" :href="m.webUrl" target="_blank" rel="noopener">{{ t('tasks.microsoftTodoOpen') }}</a>
        </li>
      </ul>
    </aside>

    <TaskDetailDialog
      v-model:visible="detailVisible"
      :task="viewingTask"
      :space-key="spaceKey"
      :children="children"
      :checklists="checklists"
      :detail-loading="detailLoading"
      @close="viewingTask = null"
      @edit="openEditFromDetail"
      @handoff="viewingTask && openTaskHandoff(viewingTask)"
      @complete="detailToggleComplete"
      @refreshed="syncViewingTask"
    />

    <Dialog
      :visible="!!editing"
      modal
      :header="editing === 'new' ? t('tasks.newWizard') : t('tasks.editTabs')"
      :style="{ inlineSize: editing === 'new' ? 'min(34rem, 95vw)' : 'min(42rem, 95vw)' }"
      @update:visible="(v) => !v && (editing = null)"
    >
      <form class="form" @submit.prevent="save">
        <TaskCreateWizard
          v-if="editing === 'new'"
          v-model="form"
          :space-key="spaceKey"
          :category-preview="categoryPreview"
          :category-preview-loading="categoryPreviewLoading"
          :priorities="priorities"
          :visibility-options="visibilityOptions"
          :role-options="roleOptions"
          :saving="saving"
          @submit="save"
          @pick-assignee="(p) => pickAssignee({ subjectType: 'User', subjectId: p.userId, name: p.name })"
          @set-assignee-role="(id, role) => setAssigneeRole(id, role)"
          @drop-assignee="dropAssignee"
        />
        <TaskEditTabs
          v-else-if="editing"
          v-model="form"
          v-model:new-child-title="newChildTitle"
          v-model:new-checklist-title="newChecklistTitle"
          v-model:new-item-title="newItemTitle"
          :task="editing"
          :space-key="spaceKey"
          :category-preview="categoryPreview"
          :category-preview-loading="categoryPreviewLoading"
          :priorities="priorities"
          :visibility-options="visibilityOptions"
          :role-options="roleOptions"
          :children="children"
          :checklists="checklists"
          :detail-loading="detailLoading"
          @pick-assignee="(p) => pickAssignee({ subjectType: 'User', subjectId: p.userId, name: p.name })"
          @set-assignee-role="(id, role) => setAssigneeRole(id, role)"
          @drop-assignee="dropAssignee"
          @promote="promoteCurrent"
          @add-child="addChild"
          @add-checklist="addChecklist"
          @add-item="addItem"
          @toggle-item="toggleItem"
          @toggle-required="toggleRequired"
          @remove-item="removeItem"
          @refreshed="(t) => { editing = t; tasks = tasks.map((x) => (x.id === t.id ? t : x)) }"
          @fail="fail"
        />

        <Button
          v-if="editing && editing !== 'new'"
          type="submit"
          :label="t('common.save')"
          :loading="saving"
          :disabled="!form.title.trim() || saving"
          data-testid="save-task"
        />
        <Button
          v-if="editing && editing !== 'new' && editing.rights.canEdit"
          type="button"
          text
          :label="t('tasks.saveAsTemplate')"
          data-testid="save-as-template"
          @click="saveTemplateName = form.title; saveTemplateOpen = true"
        />
        <Button
          v-if="editing && editing !== 'new'"
          type="button"
          text
          icon="pi pi-external-link"
          :loading="pushMicrosoftTodoBusy"
          :label="t('tasks.pushMicrosoftTodo')"
          data-testid="push-microsoft-todo"
          @click="pushMicrosoftTodo"
        />
        <Button
          v-if="editing && editing !== 'new'"
          type="button"
          text
          icon="pi pi-external-link"
          :loading="pushGoogleTasksBusy"
          :label="t('tasks.pushGoogleTasks')"
          data-testid="push-google-tasks"
          @click="pushGoogleTasks"
        />
      </form>
    </Dialog>
    <Dialog v-model:visible="moveOpen" modal :header="t('tasks.moveBoard')" :style="{ inlineSize: 'min(26rem, 95vw)' }">
      <p class="muted">{{ t('tasks.moveBoardHint') }}</p>
      <TaskCategoryPicker v-if="spaceKey" v-model="moveCategoryId" input-id="move-task-category" />
      <div class="dialog-actions">
        <Button :label="t('common.save')" :loading="moveBusy" data-testid="move-task-submit" @click="confirmMoveBoard" />
        <Button text :label="t('common.cancel')" @click="moveOpen = false" />
      </div>
    </Dialog>

    <Dialog v-model:visible="saveTemplateOpen" modal :header="t('tasks.saveAsTemplate')" :style="{ inlineSize: 'min(24rem, 95vw)' }">
      <label for="tpl-name">{{ t('tasks.templateName') }}</label>
      <InputText id="tpl-name" v-model="saveTemplateName" maxlength="200" data-testid="template-name" />
      <div class="row">
        <Button type="button" :label="t('common.save')" :loading="templateSaving" :disabled="!saveTemplateName.trim()" @click="confirmSaveTemplate" />
      </div>
    </Dialog>
    <Dialog v-model:visible="showMineCreate" modal :header="t('tasks.mineCreateTitle')" :style="{ inlineSize: 'min(26rem, 95vw)' }">
      <p class="muted">{{ t('tasks.mineCreateLead') }}</p>
      <label for="mine-create-space">{{ t('tasks.mineCreateSpace') }}</label>
      <Select
        id="mine-create-space"
        v-model="mineCreateSpace"
        :options="creatableSpaces"
        option-label="name"
        option-value="key"
        :placeholder="t('tasks.mineCreateSpacePlaceholder')"
        data-testid="mine-create-space"
      />
      <label for="mine-create-title">{{ t('tasks.title') }}</label>
      <InputText id="mine-create-title" v-model="mineCreateTitle" maxlength="300" data-testid="mine-create-title" />
      <div class="dialog-actions">
        <Button :label="t('tasks.new')" :loading="mineCreateBusy" :disabled="!mineCreateSpace || !mineCreateTitle.trim()" data-testid="mine-create-submit" @click="confirmMineCreate" />
        <Button text :label="t('common.cancel')" @click="showMineCreate = false" />
      </div>
    </Dialog>

    <Dialog v-model:visible="savePresetOpen" modal :header="t('tasks.saveFilterPreset')" :style="{ inlineSize: 'min(22rem, 95vw)' }">
      <label for="filter-preset-name">{{ t('tasks.filterPresetName') }}</label>
      <InputText id="filter-preset-name" v-model="savePresetName" maxlength="80" data-testid="filter-preset-name" />
      <div class="row">
        <Button type="button" :label="t('common.save')" :disabled="!savePresetName.trim()" @click="confirmSavePreset" />
      </div>
    </Dialog>

    <AiHandoffDialog
      v-model:visible="handoffOpen"
      :modes="['custom']"
      :space-key="handoffSpaceKey"
      :content-title="t('handoff.taskSource', { title: handoffTitle })"
      :get-content="() => handoffBody"
    />
  </section>
</template>

<style scoped>
.title-block h1 { margin: 0; }
.inbox-lead { margin: 0.25rem 0 0; font-size: 0.95rem; max-inline-size: 40rem; }
.tasks { display: grid; gap: var(--raavi-space-3); max-inline-size: min(72rem, 100%); }
.tasks-inbox { max-inline-size: min(80rem, 100%); }
.grid-meta { margin: 0; font-size: 0.85rem; text-align: end; }
.inbox-search { inline-size: min(22rem, 100%); }
.inbox-search-input { inline-size: 100%; }
.inbox-grid { font-size: 0.92rem; }
.inbox-grid :deep(.p-datatable-tbody > tr) { cursor: pointer; }
.grid-notes { margin: 0.2rem 0 0; font-size: 0.85rem; color: var(--raavi-text-muted); overflow-wrap: anywhere; }
.tasks:has([data-testid="task-workload"]) { max-inline-size: none; }
.head { display: flex; justify-content: space-between; gap: var(--raavi-space-3); flex-wrap: wrap; align-items: center; }
h1 { margin: 0; font-size: 1.5rem; }
.tools { display: flex; gap: var(--raavi-space-2); flex-wrap: wrap; align-items: center; }
.adv-search { flex: 1 1 14rem; min-inline-size: 12rem; max-inline-size: 28rem; }
.adv-search-input { inline-size: 100%; }
.adv-hint { margin: 0.25rem 0 0; }
.small { font-size: 0.875rem; }
.dialog-actions { display: flex; gap: 0.5rem; margin-block-start: 0.75rem; flex-wrap: wrap; }
.archived { display: inline-flex; gap: var(--raavi-space-2); align-items: center; color: var(--raavi-text-muted); font-size: 0.9rem; }
.list { list-style: none; margin: 0; padding: 0; display: grid; gap: var(--raavi-space-2); }
.task { display: flex; gap: var(--raavi-space-3); align-items: flex-start; padding: var(--raavi-space-3); border: 1px solid var(--raavi-border); border-radius: var(--raavi-radius-sm); }
.task.done .title { text-decoration: line-through; color: var(--raavi-text-muted); }
.task.archived { opacity: 0.72; }
.task.child { margin-inline-start: var(--raavi-space-5); border-style: dashed; }
.body { flex: 1; min-inline-size: 0; }
.row { display: flex; gap: var(--raavi-space-2); flex-wrap: wrap; align-items: center; }
.checklist { display: grid; gap: var(--raavi-space-2); padding-block: var(--raavi-space-2); border-block-start: 1px solid var(--raavi-border); }
.checklist .item { display: flex; gap: var(--raavi-space-2); flex-wrap: wrap; align-items: center; }
h3 { margin: var(--raavi-space-3) 0 0; font-size: 1rem; }
.title { font-weight: 600; overflow-wrap: anywhere; }
.title-open {
  display: block;
  border: 0;
  padding: 0;
  margin: 0;
  background: none;
  font: inherit;
  color: inherit;
  text-align: start;
  cursor: pointer;
  inline-size: 100%;
}
.title-open:hover { color: var(--p-primary-color); }
.title-open:focus-visible { outline: 2px solid var(--p-primary-color); outline-offset: 2px; border-radius: var(--raavi-radius-sm); }
.notes { margin: var(--raavi-space-1) 0 0; color: var(--raavi-text-muted); white-space: pre-wrap; overflow-wrap: anywhere; }
.meta { margin: var(--raavi-space-1) 0 0; display: flex; gap: var(--raavi-space-2); flex-wrap: wrap; align-items: center; font-size: 0.85rem; color: var(--raavi-text-muted); }
.actions { display: flex; }
.form { display: grid; gap: var(--raavi-space-2); }
.assignees { list-style: none; margin: 0; padding: 0; display: grid; gap: var(--raavi-space-1); }
.assignees li { display: flex; justify-content: space-between; gap: var(--raavi-space-2); align-items: center; }
.muted { color: var(--raavi-text-muted); margin: 0; }
.who { display: inline-flex; gap: 0.25rem; align-items: center; }
.google-tasks-title { margin: 0 0 var(--raavi-space-2); font-size: 1.05rem; }
.google-tasks-hint { margin-block: 0 var(--raavi-space-2); font-size: 0.9rem; }
.google-tasks-list { list-style: none; margin: 0; padding: 0; display: grid; gap: var(--raavi-space-2); }
.google-tasks-row { display: flex; justify-content: space-between; gap: var(--raavi-space-2); align-items: baseline; flex-wrap: wrap; }
.google-tasks-name { font-weight: 500; overflow-wrap: anywhere; }
.google-tasks-link { font-size: 0.85rem; white-space: nowrap; }
.category-filter { display: flex; flex-wrap: wrap; gap: var(--raavi-space-2); align-items: center; }
.cat-search-links { display: flex; flex-wrap: wrap; gap: var(--raavi-space-2); align-items: center; }
.cat-search-link { font-size: 0.88rem; color: var(--raavi-link); text-decoration: none; }
.cat-search-link:hover { text-decoration: underline; }
@media (max-width: 640px) {
  .head { flex-direction: column; align-items: stretch; }
  .tools { inline-size: 100%; }
  .tools :deep(.p-selectbutton) { flex-wrap: wrap; max-inline-size: 100%; }
  .task { flex-wrap: wrap; }
  .task .actions { inline-size: 100%; justify-content: flex-end; flex-wrap: wrap; }
  h1 { font-size: 1.25rem; }
}
</style>

<script setup lang="ts">
import { isoToZonedInput, zonedInputToIso } from '@/core/runtime/display'
import CalendarDateInput from '@/app/CalendarDateInput.vue'
import { computed, onBeforeUnmount, onMounted, ref, watch } from 'vue'
import { useI18n } from 'vue-i18n'
import { onBeforeRouteLeave, useRoute, useRouter } from 'vue-router'
import { useToast } from 'primevue/usetoast'
import { useConfirm } from 'primevue/useconfirm'
import Button from 'primevue/button'
import Menu from 'primevue/menu'
import type { MenuItem } from 'primevue/menuitem'
import InputText from 'primevue/inputtext'
import Password from 'primevue/password'
import Select from 'primevue/select'
import SelectButton from 'primevue/selectbutton'
import Message from 'primevue/message'
import Dialog from 'primevue/dialog'
import Checkbox from 'primevue/checkbox'
import { ApiError } from '@/core/api/http'
import { calendarApi } from '@/core/api/calendar'
import { wikiApi, type Draft, type Page, type RaaviDoc, type Template, type TemplateVariable } from '@/core/api/wiki'
import { groupTemplatesByCategory, systemTemplateI18nKey } from '../templateCategories'
import { errorMessage, errorSteps } from '@/core/api/errors'
import ErrorHelp from '@/app/ErrorHelp.vue'
import { formatDate } from '@/core/i18n/locales'
import { useLocaleStore } from '@/stores/locale'
import RaaviEditor from '@/modules/editor/components/RaaviEditor.vue'
import type { EditorTextSelection } from '@/modules/editor/components/RaaviEditor.vue'
import type { CollaborationTarget } from '@/modules/editor/collaboration'
import EditorAiDialog, { type EditorAiAction } from '@/modules/ai/EditorAiDialog.vue'
import { aiApi } from '@/core/api/ai'
import { useAuthStore } from '@/stores/auth'
import { useSpaceContext } from '../spaceContext'
import PageQuickTaskDialog from '../components/PageQuickTaskDialog.vue'
import PageCustomFieldsPanel from '../components/PageCustomFieldsPanel.vue'
import WebImportDialog from '../components/WebImportDialog.vue'
import ConfluencePagePanel from '../components/ConfluencePagePanel.vue'
import { markdownToRaaviDoc } from '@/modules/editor/markdownToDoc'
import PagePromptsDialog from '@/modules/prompts/PagePromptsDialog.vue'
import AiHandoffDialog from '@/modules/handoff/components/AiHandoffDialog.vue'
import { docToPlainText } from '@/modules/handoff/services/contentPrep'
import type { HandoffContentType } from '@/modules/handoff/services/contentPrep'
import type { TextQuote } from '@/modules/editor/extensions/commentAnchors'
import type { HighlightColor } from '@/modules/editor/extensions/personalHighlights'
import { usePersonalHighlights } from '../composables/usePersonalHighlights'
import PersonalHighlightButtons from '../components/PersonalHighlightButtons.vue'
import PersonalHighlightsPanel from '../components/PersonalHighlightsPanel.vue'

/**
 * Create (title, type, template → private draft page) or edit the shared draft of a page (ADR-019). Every change is
 * autosaved to the draft (If-Match on the draft revision); readers keep seeing the published version until "Publish".
 * Folders have no draft: their title is saved directly.
 */
const { t, te } = useI18n()

function categoryLabel(category: string) {
  const key = `wiki.templates.category.${category}`
  return te(key) ? t(key) : category
}
const route = useRoute()
const router = useRouter()
const toast = useToast()
const confirm = useConfirm()
const locale = useLocaleStore()
const ctx = useSpaceContext()
const auth = useAuthStore()

/** Real-time mode (Phase 6): the collaboration server stores the body; this view saves the title and publishes. */
const live = ref<CollaborationTarget | null>(null)
const liveRevoked = ref(false)
const editorKey = ref(0)
const editorRef = ref<{
  replaceRange: (from: number, to: number, text: string) => void
  replaceMarkdown: (from: number, to: number, text: string) => void
  appendMarkdown: (text: string) => void
  getActiveBlockPlainText: () => string
  scrollToPersonalHighlight: (id: string) => void
} | null>(null)
const textSel = ref<EditorTextSelection | null>(null)
const aiAvailable = ref(false)
const aiAction = ref<EditorAiAction | null>(null)
const aiMenuRef = ref<InstanceType<typeof Menu> | null>(null)

const aiMenuItems = computed<MenuItem[]>(() => {
  if (!aiAvailable.value) return []
  return [
    { label: t('editor.ai.summarize'), icon: 'pi pi-align-left', command: () => { aiAction.value = 'summarize' } },
    { label: t('editor.ai.rewrite'), icon: 'pi pi-pencil', command: () => { aiAction.value = 'rewrite' } },
    { label: t('editor.ai.expand'), icon: 'pi pi-expand', command: () => { aiAction.value = 'expand' } },
    { label: t('editor.ai.simplify'), icon: 'pi pi-minus-circle', command: () => { aiAction.value = 'simplify' } },
    { label: t('editor.ai.fixGrammar'), icon: 'pi pi-check', command: () => { aiAction.value = 'fix_grammar' } },
    { label: t('editor.ai.continue'), icon: 'pi pi-forward', command: () => { aiAction.value = 'continue' } },
  ]
})
const canCreateTask = ref(false)
const taskCreateOpen = ref(false)
const promptsOpen = ref(false)
const handoffOpen = ref(false)
const webImportOpen = ref(false)
const webImportUrl = ref<string | null>(null)
const linkCalendarEventId = ref<string | null>(null)

function handoffContent(mode: HandoffContentType): string {
  if (mode === 'selection') return textSel.value?.text ?? ''
  if (mode === 'block') return editorRef.value?.getActiveBlockPlainText() ?? ''
  if (mode === 'page') return docToPlainText(body.value)
  return ''
}

const handoffModes = computed((): HandoffContentType[] =>
  textSel.value?.text?.trim() ? ['selection', 'block', 'page', 'custom'] : ['block', 'page', 'custom'],
)

function applyCapturePrefillFromRoute() {
  const ct = route.query.captureTitle
  const cb = route.query.captureBody
  if (typeof ct === 'string' && ct.trim()) title.value = ct.trim().slice(0, 500)
  if (typeof cb === 'string' && cb.trim()) {
    body.value = markdownToRaaviDoc(cb.trim())
    importedBody.value = body.value
  }
  if (typeof ct === 'string' || typeof cb === 'string') {
    const q = { ...route.query }
    delete q.captureTitle
    delete q.captureBody
    void router.replace({ query: q })
  }
}

onMounted(() => {
  void aiApi.status().then((s) => (aiAvailable.value = s.available)).catch(() => (aiAvailable.value = false))
  const wi = route.query.webImport
  if (typeof wi === 'string' && wi.trim()) {
    webImportUrl.value = wi.trim()
    webImportOpen.value = true
    const q = { ...route.query }
    delete q.webImport
    void router.replace({ query: q })
  }
})

function onSelectionText(sel: EditorTextSelection | null) {
  textSel.value = sel
}

function applyAi(text: string, from: number, to: number, replace = true) {
  if (replace) {
    editorRef.value?.replaceRange(from, to, text)
  } else {
    editorRef.value?.replaceRange(to, to, text)
  }
  aiAction.value = null
  textSel.value = null
  toast.add({ severity: 'success', summary: t('editor.ai.applied'), life: 2500 })
}

function insertFromPromptHub(text: string) {
  if (!text.trim()) return
  if (textSel.value) {
    editorRef.value?.replaceMarkdown(textSel.value.from, textSel.value.to, text)
  } else {
    editorRef.value?.appendMarkdown(text)
  }
  textSel.value = null
  promptsOpen.value = false
  void saveDraft()
  toast.add({ severity: 'success', summary: t('editor.ai.applied'), life: 2500 })
}

async function joinLive(): Promise<void> {
  const me = auth.me
  if (!me) return
  try {
    if (!(await wikiApi.collaborationConfig()).enabled) return
    const issued = await wikiApi.collaborationTicket(id.value)
    let first: string | null = issued.ticket
    live.value = {
      documentName: issued.documentName,
      url: issued.url,
      // The first ticket is used for the first connection; every reconnect fetches a fresh one (re-checked by the API).
      ticket: async () => {
        if (first) {
          const t = first
          first = null
          return t
        }
        return (await wikiApi.collaborationTicket(id.value)).ticket
      },
      user: { id: me.id, name: me.displayName },
    }
  } catch {
    live.value = null // no live editing: the REST draft autosave is used
  }
}

function onLiveReset() {
  // The draft was replaced (discarded/restored elsewhere): rejoin with fresh local state.
  void reloadDraft()
  editorKey.value++
}

const isCreate = computed(() => route.name === 'page-create')
const key = computed(() => String(route.params.key))
const parentId = computed(() => (typeof route.query.parentId === 'string' ? route.query.parentId : null))
const id = computed(() => String(route.params.id ?? ''))

const editHighlightQuote = ref<TextQuote | null>(null)
const {
  items: personalHighlightItems,
  addFromQuote: addPersonalHighlightFromQuote,
  remove: removePersonalHighlight,
  clearAll: clearPersonalHighlights,
  removeOrphans: removePersonalHighlightOrphans,
} = usePersonalHighlights({
  contentId: computed(() => (id.value && !isCreate.value ? id.value : null)),
  versionId: computed(() => null),
})

function onEditHighlightQuote(q: TextQuote | null) {
  editHighlightQuote.value = q
}

const highlightLocatedIds = ref<string[]>([])
const activePersonalHighlight = ref<string | null>(null)
const highlightsPanelOpen = ref(false)

function applyEditHighlight(color: HighlightColor) {
  if (!editHighlightQuote.value) return
  addPersonalHighlightFromQuote(editHighlightQuote.value, color)
  highlightsPanelOpen.value = true
  editHighlightQuote.value = null
}

function jumpToPersonalHighlight(id: string) {
  activePersonalHighlight.value = id
  editorRef.value?.scrollToPersonalHighlight(id)
}

function onPersonalHighlightClick(id: string) {
  confirm.require({
    message: t('wiki.highlights.removeClickConfirm'),
    accept: () => {
      removePersonalHighlight(id)
      if (activePersonalHighlight.value === id) activePersonalHighlight.value = null
      toast.add({ severity: 'info', summary: t('wiki.highlights.removed'), life: 2500 })
    },
  })
}

function confirmClearHighlights() {
  confirm.require({
    message: t('wiki.highlights.clearConfirm'),
    accept: () => {
      clearPersonalHighlights()
      activePersonalHighlight.value = null
    },
  })
}

function pruneHighlightOrphans() {
  const removed = removePersonalHighlightOrphans(highlightLocatedIds.value)
  if (removed > 0) {
    toast.add({ severity: 'info', summary: t('wiki.highlights.removed'), life: 2500 })
  }
}

const loaded = ref(false)
const page = ref<Page | null>(null)

watch(page, async (p) => {
  if (!p) {
    canCreateTask.value = false
    return
  }
  try {
    canCreateTask.value = (await wikiApi.space(p.spaceKey)).value.rights.canCreate
  } catch {
    canCreateTask.value = false
  }
})

const pageEtag = ref<string | null>(null)
const draft = ref<Draft | null>(null)
const draftEtag = ref<string | null>(null)
const title = ref('')
const body = ref<RaaviDoc | null>(null)
const contentType = ref<'page' | 'folder'>('page')
const templates = ref<Template[]>([])
const templateId = ref<string | null>(null)
const tplVarsOpen = ref(false)
const tplVarValues = ref<Record<string, string>>({})
const tplVarDefs = ref<TemplateVariable[]>([])
const confluenceUrl = ref('')
const confluenceToken = ref('')
const confluenceConfigured = ref(false)
const confluenceBase = ref('')
const confluenceImporting = ref(false)
const confluenceImported = ref(false)
const fileImporting = ref(false)
const fileImported = ref(false)
const fileInput = ref<HTMLInputElement | null>(null)
const importedBody = ref<RaaviDoc | null>(null)

type SaveState = 'idle' | 'pending' | 'saving' | 'saved' | 'conflict' | 'error'
const saveState = ref<SaveState>('idle')
const busy = ref(false)
let timer: ReturnType<typeof setTimeout> | undefined
let suppress = true // ignore the editor's initial normalisation
let leaving = false
let lastSavedKey = ''
let lastKeystrokeAt = 0
let lastSaveFinishedAt = 0

const AUTOSAVE_MIN_MS = 900
const AUTOSAVE_MAX_MS = 3200

function draftSnapshotKey(): string {
  try {
    return `${title.value}\0${JSON.stringify(body.value)}`
  } catch {
    return `${title.value}\0`
  }
}

function autosaveDelayMs(): number {
  const sinceType = Date.now() - lastKeystrokeAt
  const sinceSave = Date.now() - lastSaveFinishedAt
  const idle = sinceType > 2500
  const base = idle ? AUTOSAVE_MIN_MS : Math.min(AUTOSAVE_MAX_MS, AUTOSAVE_MIN_MS + Math.min(sinceType, 1800))
  return Math.min(AUTOSAVE_MAX_MS, base + (sinceSave < 1500 ? 600 : 0))
}

const publishOpen = ref(false)
const changeSummary = ref('')
const schedule = ref(false)
const publishAt = ref('')
const previewOpen = ref(false)

const typeOptions = computed(() => [
  { value: 'page', label: t('wiki.page.typePage') },
  { value: 'folder', label: t('wiki.page.typeFolder') },
])
function templateLabel(tpl: Template) {
  const sk = systemTemplateI18nKey(tpl.systemKey)
  return sk && te(sk) ? t(sk) : tpl.name
}
const templateOptions = computed(() => {
  const blank = { id: null, name: t('wiki.templates.blank') }
  const opts: { id: string | null; name: string }[] = [blank]
  for (const group of groupTemplatesByCategory(templates.value)) {
    for (const tpl of group.items) {
      opts.push({ id: tpl.id, name: `${categoryLabel(group.category)} · ${templateLabel(tpl)}` })
    }
  }
  return opts
})
const selectedTemplate = computed(() => templates.value.find((x) => x.id === templateId.value) ?? null)
const showTplVarsInline = computed(() => !!selectedTemplate.value?.variables?.length)

watch(templateId, (id) => {
  tplVarValues.value = {}
  const tpl = templates.value.find((x) => x.id === id)
  if (tpl?.variables?.length) {
    tplVarValues.value = Object.fromEntries(tpl.variables.map((v) => [v.key, v.defaultValue ?? '']))
  }
})

function templateVarLabel(v: TemplateVariable) {
  return v.label?.trim() || v.key
}
const fmt = (iso: string | null | undefined) => (iso ? formatDate(iso, locale.locale, { dateStyle: 'medium', timeStyle: 'short' }) : '')
/** The last failure that has guidance (steps): shown inline under the title bar, so the person can read what to do, instead of only a toast that disappears. */
// The title bar sticks below the app header; the editor toolbar sticks below the bar (otherwise the bar covers it while scrolling a long page).
const barEl = ref<HTMLElement | null>(null)
const barHeight = ref(0)
let barObserver: ResizeObserver | null = null
watch(barEl, (el) => {
  barObserver?.disconnect()
  barObserver = null
  if (!el) return
  barHeight.value = Math.round(el.getBoundingClientRect().height)
  if (typeof ResizeObserver !== 'undefined') {
    barObserver = new ResizeObserver(() => (barHeight.value = Math.round(el.getBoundingClientRect().height)))
    barObserver.observe(el)
  }
})
onBeforeUnmount(() => barObserver?.disconnect())
const guidedError = ref<unknown>(null)
const fail = (e: unknown) => {
  guidedError.value = errorSteps(e, t, te).length ? e : null
  toast.add({ severity: 'error', summary: errorMessage(e, t, te), life: 6000 })
}

/**
 * page-create and page-edit share this component. Vue reuses the instance on
 * router.replace after "create draft", so we must reload when the route changes
 * (otherwise draft stays null and the editor never mounts).
 */
async function load() {
  clearTimeout(timer)
  suppress = true
  loaded.value = false
  live.value = null
  liveRevoked.value = false
  page.value = null
  pageEtag.value = null
  draft.value = null
  draftEtag.value = null
  body.value = null
  saveState.value = 'idle'
  lastSavedKey = ''
  lastSaveFinishedAt = 0
  guidedError.value = null
  textSel.value = null
  aiAction.value = null
  editorKey.value++

  try {
    if (isCreate.value) {
      contentType.value = 'page'
      title.value = ''
      templateId.value = null
      importedBody.value = null
      confluenceImported.value = false
      fileImported.value = false
      confluenceUrl.value = ''
      confluenceToken.value = ''
      templates.value = await wikiApi.spaceTemplates(key.value).catch(() => [])
      const sysTpl = route.query.systemTemplate
      if (typeof sysTpl === 'string') {
        const match = templates.value.find((tpl) => tpl.systemKey === sysTpl)
        if (match) templateId.value = match.id
      }
      const confluence = await wikiApi.confluenceImportOptions(key.value).catch(() => null)
      confluenceConfigured.value = !!confluence?.baseUrl && !!confluence?.hasToken
      confluenceBase.value = confluence?.baseUrl ?? ''
      applyCapturePrefillFromRoute()
      const calEv = route.query.calendarEventId
      linkCalendarEventId.value = typeof calEv === 'string' && calEv.trim() ? calEv.trim() : null
      if (linkCalendarEventId.value) {
        const q = { ...route.query }
        delete q.calendarEventId
        void router.replace({ query: q })
      }
    } else {
      const p = await wikiApi.content(id.value)
      page.value = p.value
      pageEtag.value = p.etag
      contentType.value = p.value.contentType
      if (!p.value.rights.canEdit) {
        await router.replace({ name: 'page', params: { key: key.value, id: id.value } })
        return
      }
      if (p.value.contentType === 'page') {
        await joinLive()
        const d = await wikiApi.draft(id.value)
        draft.value = d.value
        draftEtag.value = d.etag
        title.value = d.value.title
        body.value = d.value.body
      } else {
        title.value = p.value.title
      }
    }
  } catch (e) {
    fail(e)
  } finally {
    loaded.value = true
    setTimeout(() => (suppress = false), 300)
  }
}

onMounted(() => {
  void load()
})
watch(
  () => [String(route.name ?? ''), String(route.params.id ?? ''), String(route.params.key ?? '')] as const,
  (next, prev) => {
    if (!prev) return
    if (next[0] === prev[0] && next[1] === prev[1] && next[2] === prev[2]) return
    void load()
  },
)

// ── Autosave ────────────────────────────────────────────────────────────────────────────────
watch([title, body], ([newTitle], [oldTitle]) => {
  if (isCreate.value || contentType.value !== 'page' || suppress || saveState.value === 'conflict') return
  if (live.value && newTitle === oldTitle) return // live mode: the body is persisted by the collaboration server
  const key = draftSnapshotKey()
  if (key === lastSavedKey) return
  lastKeystrokeAt = Date.now()
  saveState.value = 'pending'
  clearTimeout(timer)
  timer = setTimeout(() => void saveDraft(), autosaveDelayMs())
})

async function saveDraft(): Promise<boolean> {
  clearTimeout(timer)
  if (saveState.value === 'conflict') return false
  if (!title.value.trim()) return false
  saveState.value = 'saving'
  try {
    if (live.value) {
      draft.value = await wikiApi.saveDraftTitle(id.value, title.value)
      saveState.value = 'saved'
      lastSavedKey = draftSnapshotKey()
      lastSaveFinishedAt = Date.now()
      guidedError.value = null
      return true
    }
    const r = await wikiApi.saveDraft(id.value, draftEtag.value, { title: title.value, body: body.value })
    draft.value = r.value
    draftEtag.value = r.etag
    saveState.value = 'saved'
    lastSavedKey = draftSnapshotKey()
    lastSaveFinishedAt = Date.now()
    guidedError.value = null
    return true
  } catch (e) {
    if (e instanceof ApiError && e.status === 412) saveState.value = 'conflict'
    else {
      saveState.value = 'error'
      fail(e)
    }
    return false
  }
}

function flushPendingDraft() {
  if (isCreate.value || contentType.value !== 'page' || suppress || saveState.value !== 'pending') return
  void saveDraft()
}

function onPageHidden() {
  if (document.visibilityState === 'hidden') flushPendingDraft()
}

onMounted(() => {
  document.addEventListener('visibilitychange', onPageHidden)
  window.addEventListener('pagehide', flushPendingDraft)
})

onBeforeUnmount(() => {
  clearTimeout(timer)
  flushPendingDraft()
  document.removeEventListener('visibilitychange', onPageHidden)
  window.removeEventListener('pagehide', flushPendingDraft)
})
onBeforeRouteLeave(async () => {
  if (leaving || isCreate.value || contentType.value !== 'page') return true
  if (saveState.value === 'pending') await saveDraft()
  return saveState.value !== 'error' || window.confirm(t('wiki.edit.discard'))
})

const saveLabel = computed(() => {
  switch (saveState.value) {
    case 'pending':
    case 'saving':
      return t('wiki.draft.saving')
    case 'saved':
      return t('wiki.draft.savedAt', { time: fmt(draft.value?.updatedAt) })
    case 'conflict':
      return t('wiki.draft.conflict')
    case 'error':
      return t('wiki.draft.error')
    default:
      return draft.value?.exists ? t('wiki.draft.savedAt', { time: fmt(draft.value.updatedAt) }) : t('wiki.draft.noChanges')
  }
})

async function reloadDraft() {
  const d = await wikiApi.draft(id.value)
  suppress = true
  draft.value = d.value
  draftEtag.value = d.etag
  title.value = d.value.title
  body.value = d.value.body
  saveState.value = 'idle'
  setTimeout(() => (suppress = false), 300)
}

// ── Create ──────────────────────────────────────────────────────────────────────────────────
function pickFileImport() {
  fileInput.value?.click()
}

async function onFilePicked(e: Event) {
  const input = e.target as HTMLInputElement
  const file = input.files?.[0]
  input.value = ''
  if (!file) return
  const parentId = typeof route.query.parentId === 'string' ? route.query.parentId : null
  const isMarkdown = /\.md$/i.test(file.name) || file.type === 'text/markdown' || file.type === 'text/x-markdown'
  fileImporting.value = true
  fileImported.value = false
  try {
    if (isMarkdown) {
      const text = await file.text()
      const doc = markdownToRaaviDoc(text)
      importedBody.value = doc
      templateId.value = null
      confluenceImported.value = false
      if (!title.value.trim()) title.value = file.name.replace(/\.md$/i, '')
      fileImported.value = true
      toast.add({ severity: 'success', summary: t('wiki.draft.fileImport.done'), detail: t('wiki.draft.fileImport.mdNote'), life: 6000 })
      return
    }
    const r = await wikiApi.importFilePage(key.value, file, parentId)
    importedBody.value = r.body
    templateId.value = null
    confluenceImported.value = false
    if (!title.value.trim()) title.value = r.title
    fileImported.value = true
    const warnDetail = r.warnings
      .map((w) => (te(`wiki.draft.fileImport.warn.${w}`) ? t(`wiki.draft.fileImport.warn.${w}`) : w))
      .join(' ')
    toast.add({
      severity: 'success',
      summary: t('wiki.draft.fileImport.done'),
      detail: warnDetail || (r.warnings.length ? t('wiki.draft.fileImport.warnings', { n: r.warnings.length }) : undefined),
      life: 7000,
    })
  } catch (err) {
    fail(err)
  } finally {
    fileImporting.value = false
  }
}

async function importConfluence() {
  const url = confluenceUrl.value.trim()
  if (!url) return
  confluenceImporting.value = true
  try {
    const parentId = typeof route.query.parentId === 'string' ? route.query.parentId : null
    const token = confluenceToken.value.trim() || null
    const r = await wikiApi.importConfluencePage(key.value, { pageUrl: url, token }, parentId)
    if (!title.value.trim()) title.value = r.title
    importedBody.value = r.body
    templateId.value = null
    fileImported.value = false
    confluenceImported.value = true
    toast.add({
      severity: r.warnings.length ? 'warn' : 'success',
      summary: t('wiki.draft.confluenceImport.done'),
      detail: r.warnings.length ? t('wiki.draft.confluenceImport.warnings', { n: r.warnings.length }) : undefined,
      life: 5000,
    })
  } catch (e) {
    fail(e)
  } finally {
    confluenceImporting.value = false
  }
}

function applyTplVars(body: RaaviDoc, vars: Record<string, string>): RaaviDoc {
  let json = JSON.stringify(body)
  for (const [k, v] of Object.entries(vars)) {
    json = json.replaceAll(`{{${k}}}`, v)
  }
  return JSON.parse(json) as RaaviDoc
}

async function create() {
  const parentId = typeof route.query.parentId === 'string' ? route.query.parentId : null
  const tpl = selectedTemplate.value

  if (tpl?.variables?.length) {
    const missing = tpl.variables.filter((v) => v.required && !String(tplVarValues.value[v.key] ?? '').trim())
    if (missing.length) {
      toast.add({
        severity: 'warn',
        summary: t('wiki.templates.fillVariables'),
        detail: missing.map((v) => templateVarLabel(v)).join(' · '),
        life: 7000,
      })
      return
    }
  }

  tplVarsOpen.value = false
  busy.value = true
  try {
    const tplBody = tpl ? (Object.keys(tplVarValues.value).length ? applyTplVars(tpl.body, tplVarValues.value) : tpl.body) : null
    const created = await wikiApi.createContent(key.value, {
      title: title.value,
      parentId,
      contentType: contentType.value,
      ...(contentType.value === 'page'
        ? { publish: false, ...(importedBody.value ? { body: importedBody.value } : tplBody ? { body: tplBody } : {}) }
        : {}),
    })
    const calLink = linkCalendarEventId.value
    linkCalendarEventId.value = null
    if (calLink && created.contentType === 'page') {
      try {
        await calendarApi.linkMeetingPage(calLink, created.id)
        toast.add({ severity: 'success', summary: t('wiki.edit.meetingLinked'), life: 5000 })
      } catch (e) {
        toast.add({ severity: 'warn', summary: errorMessage(e, t, te), life: 7000 })
      }
    }
    leaving = true
    ctx.reloadTree()
    await router.replace(created.contentType === 'page' ? { name: 'page-edit', params: { key: created.spaceKey, id: created.id } } : { name: 'page', params: { key: created.spaceKey, id: created.id } })
  } catch (e) {
    fail(e)
  } finally {
    busy.value = false
  }
}

// ── Folder title ────────────────────────────────────────────────────────────────────────────
async function saveFolder() {
  busy.value = true
  try {
    const r = await wikiApi.updateContent(id.value, pageEtag.value, { title: title.value, body: null, changeSummary: null })
    leaving = true
    ctx.reloadTree()
    await router.push({ name: 'page', params: { key: r.value.spaceKey, id: r.value.id } })
  } catch (e) {
    fail(e)
  } finally {
    busy.value = false
  }
}

// ── Publish ─────────────────────────────────────────────────────────────────────────────────
function openPublish() {
  changeSummary.value = ''
  schedule.value = false
  const inOneHour = new Date(Date.now() + 3600_000)
  inOneHour.setSeconds(0, 0)
  publishAt.value = isoToZonedInput(inOneHour.toISOString())
  publishOpen.value = true
}

async function publish() {
  busy.value = true
  try {
    if (saveState.value === 'pending' || (!live.value && !draft.value?.exists)) {
      if (!(await saveDraft())) return
    }
    // Live mode: the API flushes the collaboration server and publishes the latest shared draft (If-Match: *).
    const r = await wikiApi.publish(id.value, live.value ? '*' : draftEtag.value, {
      changeSummary: changeSummary.value || null,
      publishAt: schedule.value && publishAt.value ? zonedInputToIso(publishAt.value) : null,
    })
    publishOpen.value = false
    const outcome = r.value.outcome
    toast.add({ severity: outcome === 'Published' ? 'success' : 'info', summary: t(`wiki.publish.outcome.${outcome}`), life: 4000 })
    leaving = true
    ctx.reloadTree()
    await router.push({ name: 'page', params: { key: r.value.page.spaceKey, id: r.value.page.id, slug: r.value.page.slug || undefined } })
  } catch (e) {
    if (e instanceof ApiError && e.status === 412) saveState.value = 'conflict'
    fail(e)
  } finally {
    busy.value = false
  }
}

async function cancelSchedule() {
  try {
    draft.value = await wikiApi.cancelSchedule(id.value)
    const d = await wikiApi.draft(id.value)
    draftEtag.value = d.etag
  } catch (e) {
    fail(e)
  }
}

function discard() {
  confirm.require({
    header: t('common.confirmTitle'),
    message: page.value?.status === 'Draft' ? t('wiki.draft.confirmDiscardNew') : t('wiki.draft.confirmDiscard'),
    acceptLabel: t('common.yes'),
    rejectLabel: t('common.no'),
    accept: async () => {
      try {
        clearTimeout(timer)
        await wikiApi.discardDraft(id.value)
        leaving = true
        ctx.reloadTree()
        await router.push(page.value?.status === 'Draft' ? { name: 'space', params: { key: key.value } } : { name: 'page', params: { key: key.value, id: id.value } })
      } catch (e) {
        fail(e)
      }
    },
  })
}

function close() {
  void router.push(isCreate.value || !page.value || page.value.status === 'Draft'
    ? { name: 'space', params: { key: key.value } }
    : { name: 'page', params: { key: key.value, id: id.value } })
}
</script>

<template>
  <!-- ── Create ── -->
  <form v-if="loaded && isCreate" class="editor-page narrow" @submit.prevent="create">
    <h1>{{ t('wiki.edit.createTitle') }}</h1>
    <div class="row">
      <span id="ct-label">{{ t('wiki.page.type') }}</span>
      <SelectButton v-model="contentType" :options="typeOptions" option-label="label" option-value="value" :allow-empty="false" aria-labelledby="ct-label" />
    </div>
    <section v-if="contentType === 'page' && templates.length" class="tpl-picker">
      <h2 class="section-title">{{ t('wiki.templates.use') }}</h2>
      <p class="muted">{{ t('wiki.templates.pickerHelp') }}</p>
      <p class="muted small">{{ t('wiki.templates.manageHint') }}</p>
      <label for="tpl">{{ t('wiki.templates.selectTemplate') }}</label>
      <Select
        v-model="templateId"
        input-id="tpl"
        :options="templateOptions"
        option-label="name"
        option-value="id"
        :placeholder="t('wiki.templates.blank')"
        filter
        show-clear
        :disabled="!!importedBody"
        data-testid="page-create-template"
      />
      <p v-if="selectedTemplate?.description" class="muted small">{{ selectedTemplate.description }}</p>
      <div v-if="showTplVarsInline" class="tpl-vars-inline">
        <h3 class="sub">{{ t('wiki.templates.variablesInline') }}</h3>
        <p class="muted small">{{ t('wiki.templates.variablesHint') }}</p>
        <template v-for="v in selectedTemplate!.variables!" :key="v.key">
          <label :for="`tpl-inline-${v.key}`">{{ templateVarLabel(v) }}<span v-if="v.required" class="req"> *</span></label>
          <CalendarDateInput
            v-if="v.kind === 'date'"
            :id="`tpl-inline-${v.key}`"
            :model-value="tplVarValues[v.key] ?? ''"
            @update:model-value="(val) => (tplVarValues[v.key] = val)"
          />
          <InputText
            v-else
            :id="`tpl-inline-${v.key}`"
            v-model="tplVarValues[v.key]"
            :type="v.kind === 'number' ? 'number' : v.kind === 'url' ? 'url' : 'text'"
            :required="v.required"
            :placeholder="v.defaultValue ?? ''"
          />
        </template>
      </div>
    </section>
    <section v-if="contentType === 'page'" class="web-import" data-testid="web-import-entry">
      <h2 class="section-title">{{ t('wiki.draft.webImport.title') }}</h2>
      <p class="muted">{{ t('wiki.draft.webImport.intro') }}</p>
      <Button type="button" icon="pi pi-globe" :label="t('wiki.draft.webImport.open')" data-testid="web-import-open" @click="webImportOpen = true" />
    </section>
    <WebImportDialog
      v-if="contentType === 'page'"
      v-model:visible="webImportOpen"
      :space-key="key"
      :parent-id="parentId"
      :initial-url="webImportUrl"
      @created="(id) => router.push({ name: 'page-edit', params: { pageId: id } })"
    />
    <section v-if="contentType === 'page'" class="file-import" data-testid="file-import">
      <h2 class="section-title">{{ t('wiki.draft.fileImport.title') }}</h2>
      <p class="muted">{{ t('wiki.draft.fileImport.intro') }}</p>
      <input
        ref="fileInput"
        type="file"
        class="visually-hidden"
        accept=".pdf,.docx,.md,text/markdown,application/pdf,application/vnd.openxmlformats-officedocument.wordprocessingml.document"
        data-testid="file-import-input"
        @change="onFilePicked"
      />
      <Button
        type="button"
        :label="t('wiki.draft.fileImport.choose')"
        icon="pi pi-upload"
        :loading="fileImporting"
        data-testid="file-import-button"
        @click="pickFileImport"
      />
      <p v-if="fileImported" class="ok">{{ t('wiki.draft.fileImport.ready') }}</p>
    </section>
    <details v-if="contentType === 'page'" class="confluence" data-testid="confluence-import">
      <summary>{{ t('wiki.draft.confluenceImport.title') }}</summary>
      <p class="muted">{{ t('wiki.draft.confluenceImport.intro') }}</p>
      <p v-if="confluenceBase" class="muted small" dir="ltr">{{ confluenceBase }}</p>
      <Message v-if="!confluenceConfigured" severity="info" :closable="false">{{ t('wiki.draft.confluenceImport.notConfigured') }}</Message>
      <label for="cf-url">{{ t('wiki.draft.confluenceImport.url') }}</label>
      <InputText id="cf-url" v-model="confluenceUrl" dir="ltr" class="wide" :placeholder="t('wiki.draft.confluenceImport.urlPlaceholder')" data-testid="confluence-url" />
      <label for="cf-token">{{ confluenceConfigured ? t('wiki.draft.confluenceImport.tokenOptional') : t('wiki.draft.confluenceImport.token') }}</label>
      <Password id="cf-token" v-model="confluenceToken" input-id="cf-token" class="wide" :feedback="false" toggle-mask autocomplete="off" data-testid="confluence-token" />
      <Button type="button" :label="t('wiki.draft.confluenceImport.fetch')" icon="pi pi-cloud-download" :loading="confluenceImporting" data-testid="confluence-fetch" @click="importConfluence" />
      <p v-if="confluenceImported" class="ok">{{ t('wiki.draft.confluenceImport.ready') }}</p>
    </details>
    <label for="page-title">{{ t('wiki.page.titleLabel') }}</label>
    <InputText id="page-title" v-model="title" required maxlength="255" dir="auto" class="title" autofocus />
    <small v-if="contentType === 'page'" class="muted">{{ t('wiki.draft.createHelp') }}</small>
    <div class="actions">
      <Button type="submit" :label="contentType === 'page' ? t('wiki.draft.create') : t('common.create')" :loading="busy" data-testid="create-content" />
      <Button type="button" text :label="t('common.cancel')" @click="close" />
    </div>
  </form>

  <!-- ── Folder ── -->
  <form v-else-if="loaded && contentType === 'folder'" class="editor-page narrow" @submit.prevent="saveFolder">
    <h1>{{ t('wiki.edit.editTitle') }}</h1>
    <label for="page-title">{{ t('wiki.page.titleLabel') }}</label>
    <InputText id="page-title" v-model="title" required maxlength="255" dir="auto" class="title" />
    <div class="actions">
      <Button type="submit" :label="t('common.save')" :loading="busy" />
      <Button type="button" text :label="t('common.cancel')" @click="close" />
    </div>
  </form>

  <!-- ── Draft editor ── -->
  <div v-else-if="loaded && draft" class="editor-page" :style="{ '--raavi-editor-top': `calc(var(--raavi-header-offset) + ${barHeight}px)` }">
    <header ref="barEl" class="bar">
      <div class="title-row grow">
        <RouterLink
          v-if="page && page.breadcrumbs.length > 0 && page.breadcrumbs[page.breadcrumbs.length - 1]"
          :to="{ name: 'page-edit', params: { key: page.spaceKey, id: page.breadcrumbs[page.breadcrumbs.length - 1]!.id } }"
          class="parent-link"
          :title="t('wiki.edit.editParent')"
        >
          <i class="pi pi-angle-up" aria-hidden="true" />
          {{ page.breadcrumbs[page.breadcrumbs.length - 1]!.title }}
        </RouterLink>
        <InputText id="page-title" v-model="title" required maxlength="255" dir="auto" class="title" :aria-label="t('wiki.page.titleLabel')" />
      </div>
      <span class="save-state" :class="saveState" role="status" data-testid="save-state">{{ saveLabel }}</span>
      <Button
        text
        icon="pi pi-palette"
        :label="t('wiki.highlights.togglePanel')"
        :aria-pressed="highlightsPanelOpen"
        data-testid="highlights-panel-toggle"
        @click="highlightsPanelOpen = !highlightsPanelOpen"
      />
      <Button text :label="t('wiki.draft.preview')" icon="pi pi-eye" @click="previewOpen = true" />
      <Button v-if="page?.rights.canEdit" text icon="pi pi-bookmark" :label="t('prompts.page.button')" data-testid="edit-page-prompts" @click="promptsOpen = true" />
      <Button v-if="page?.rights.canEdit" text icon="pi pi-external-link" :label="t('handoff.button')" data-testid="edit-page-handoff" @click="handoffOpen = true" />
      <Button text severity="danger" :label="t('wiki.draft.discard')" icon="pi pi-trash" :disabled="!draft.exists && page?.status !== 'Draft'" @click="discard" />
      <Button text :label="t('wiki.draft.close')" @click="close" />
      <Button
        :label="page?.requirePublishApproval && !page?.rights.canApprove ? t('wiki.publish.request') : t('wiki.publish.button')"
        icon="pi pi-send"
        :disabled="!page?.rights.canPublish || saveState === 'conflict' || liveRevoked"
        data-testid="publish"
        @click="openPublish"
      />
    </header>

    <ErrorHelp v-if="guidedError" :error="guidedError" data-testid="edit-error-help" />
    <Message v-if="saveState === 'conflict'" severity="warn" :closable="false" data-testid="edit-conflict">
      {{ t('wiki.edit.conflict') }}
      <Button text size="small" :label="t('wiki.draft.reload')" @click="reloadDraft" />
    </Message>
    <Message v-if="draft.isStale" severity="warn" :closable="false">{{ t('wiki.draft.stale', { version: draft.publishedVersion }) }}</Message>
    <Message v-if="page?.status === 'Draft'" severity="info" :closable="false">{{ t('wiki.draft.unpublishedPage') }}</Message>
    <Message v-if="draft.scheduledPublishAt" severity="info" :closable="false">
      {{ t('wiki.publish.scheduledFor', { time: fmt(draft.scheduledPublishAt), name: draft.scheduledByName ?? '' }) }}
      <Button text size="small" :label="t('wiki.publish.cancelSchedule')" @click="cancelSchedule" />
    </Message>
    <Message v-if="draft.pendingRequest" severity="info" :closable="false">
      {{ t('wiki.publish.pending', { name: draft.pendingRequest.requestedByName ?? '', time: fmt(draft.pendingRequest.requestedAt) }) }}
    </Message>
    <p v-if="draft.contributors.length" class="muted small">{{ t('wiki.draft.contributors', { names: draft.contributors.join('، ') }) }}</p>

    <PageCustomFieldsPanel v-if="page" :content-id="id" :can-edit="!!page.rights.canEdit" />

    <ConfluencePagePanel
      v-if="page && page.contentType === 'page'"
      :content-id="page.id"
      :can-edit="!!page.rights.canEdit"
      @synced="reloadDraft"
    />

    <div v-if="textSel && page?.rights.canEdit" class="ai-bar" data-testid="editor-ai-bar">
      <span class="muted">{{ t('editor.ai.selected', { n: textSel.text.length }) }}</span>
      <Button size="small" text icon="pi pi-bookmark" :label="t('prompts.page.button')" data-testid="edit-selection-prompts" @click="promptsOpen = true" />
      <Button size="small" text icon="pi pi-external-link" :label="t('handoff.button')" data-testid="edit-handoff" @click="handoffOpen = true" />
      <Button v-if="canCreateTask" size="small" text icon="pi pi-check-square" :label="t('tasks.pagePanel.createFromSelection')" data-testid="editor-task-create" @click="taskCreateOpen = true" />
      <template v-if="aiAvailable">
        <div class="ai-bar__ai-menu">
          <Button size="small" text icon="pi pi-sparkles" :label="t('editor.ai.menu')" data-testid="editor-ai-menu" @click="(e) => aiMenuRef?.toggle(e)" />
          <Menu ref="aiMenuRef" :model="aiMenuItems" popup />
        </div>
        <div class="ai-bar__ai-inline">
          <Button size="small" text icon="pi pi-align-left" :label="t('editor.ai.summarize')" data-testid="editor-ai-summarize" @click="aiAction = 'summarize'" />
          <Button size="small" text icon="pi pi-pencil" :label="t('editor.ai.rewrite')" data-testid="editor-ai-rewrite" @click="aiAction = 'rewrite'" />
          <Button size="small" text icon="pi pi-expand" :label="t('editor.ai.expand')" data-testid="editor-ai-expand" @click="aiAction = 'expand'" />
          <Button size="small" text icon="pi pi-minus-circle" :label="t('editor.ai.simplify')" data-testid="editor-ai-simplify" @click="aiAction = 'simplify'" />
          <Button size="small" text icon="pi pi-check" :label="t('editor.ai.fixGrammar')" data-testid="editor-ai-fix-grammar" @click="aiAction = 'fix_grammar'" />
          <Button size="small" text icon="pi pi-forward" :label="t('editor.ai.continue')" data-testid="editor-ai-continue" @click="aiAction = 'continue'" />
        </div>
      </template>
    </div>

    <PersonalHighlightsPanel
      v-if="!isCreate && highlightsPanelOpen"
      :items="personalHighlightItems"
      :located-ids="highlightLocatedIds"
      :active-id="activePersonalHighlight"
      @select="jumpToPersonalHighlight"
      @remove="(hid) => removePersonalHighlight(hid)"
      @clear="confirmClearHighlights"
      @prune-orphans="pruneHighlightOrphans"
    />

    <RaaviEditor
      :key="editorKey"
      ref="editorRef"
      v-model="body"
      editable
      :content-id="id"
      :collaboration="live"
      :placeholder="t('editor.placeholder')"
      :personal-highlights="isCreate ? null : personalHighlightItems"
      :active-personal-highlight="isCreate ? null : activePersonalHighlight"
      @reset="onLiveReset"
      @revoked="liveRevoked = true"
      @selection-text="onSelectionText"
      @quote="onEditHighlightQuote"
      @highlight-click="onPersonalHighlightClick"
      @highlight-located="(ids) => (highlightLocatedIds = ids)"
    />

    <div v-if="editHighlightQuote && !isCreate" class="edit-highlight-bar" role="region" :aria-label="t('wiki.highlights.selection')">
      <PersonalHighlightButtons @pick="applyEditHighlight" />
    </div>

    <EditorAiDialog
      v-if="textSel && aiAction"
      :page-id="id"
      :selection="textSel.text"
      :from="textSel.from"
      :to="textSel.to"
      :action="aiAction"
      @close="aiAction = null"
      @apply="applyAi"
    />

    <PageQuickTaskDialog
      v-if="page && !isCreate"
      v-model:visible="taskCreateOpen"
      :space-key="page.spaceKey"
      :content-id="page.id"
      :page-id="page.id"
      :selection="textSel?.text ?? null"
      :preset-title="textSel?.text.slice(0, 500) ?? null"
    />

    <PagePromptsDialog
      v-if="page"
      v-model:visible="promptsOpen"
      :page-id="page.id"
      :space-key="page.spaceKey"
      :selected-text="textSel?.text ?? null"
      @insert="insertFromPromptHub"
    />

    <AiHandoffDialog
      v-if="page"
      v-model:visible="handoffOpen"
      :modes="handoffModes"
      :page-id="page.id"
      :space-key="page.spaceKey"
      :selected-text="textSel?.text ?? null"
      :content-title="title"
      :get-content="handoffContent"
    />

    <Dialog v-model:visible="publishOpen" modal :header="t('wiki.publish.title')" :style="{ inlineSize: 'min(30rem, 95vw)' }">
      <form class="form" @submit.prevent="publish">
        <Message v-if="page?.requirePublishApproval && !page?.rights.canApprove" severity="info" :closable="false">{{ t('wiki.publish.approvalNote') }}</Message>
        <label for="change-summary">{{ t('wiki.edit.changeSummary') }}</label>
        <InputText id="change-summary" v-model="changeSummary" maxlength="500" />
        <div class="row">
          <Checkbox v-model="schedule" input-id="schedule" binary />
          <label for="schedule">{{ t('wiki.publish.schedule') }}</label>
        </div>
        <template v-if="schedule">
          <label for="publish-at">{{ t('wiki.publish.at') }}</label>
          <CalendarDateInput id="publish-at" v-model="publishAt" time required />
        </template>
        <Button type="submit" :label="schedule ? t('wiki.publish.scheduleButton') : t('wiki.publish.button')" :loading="busy" data-testid="confirm-publish" />
      </form>
    </Dialog>

    <Dialog v-model:visible="previewOpen" modal :header="t('wiki.draft.previewTitle', { title })" :style="{ inlineSize: 'min(60rem, 95vw)' }">
      <h1 class="preview-title" dir="auto">{{ title }}</h1>
      <RaaviEditor v-if="previewOpen" :model-value="body" />
    </Dialog>
  </div>

  <!-- ── Template variable fill-in dialog ── -->
  <Dialog v-model:visible="tplVarsOpen" modal :header="t('wiki.templates.fillVariables')" :style="{ width: '32rem' }" :closable="true">
    <div class="tpl-vars-form">
      <template v-for="v in tplVarDefs" :key="v.key">
        <label :for="`tplv-${v.key}`">{{ v.label }}<span v-if="v.required" class="req"> *</span></label>
        <InputText :id="`tplv-${v.key}`" v-model="tplVarValues[v.key]" class="wide" :required="v.required" :placeholder="v.defaultValue ?? ''" />
      </template>
    </div>
    <template #footer>
      <Button :label="t('wiki.draft.create')" icon="pi pi-check" :loading="busy" @click="create" />
      <Button text :label="t('common.cancel')" @click="tplVarsOpen = false" />
    </template>
  </Dialog>
</template>

<style scoped>
.editor-page { display: grid; gap: var(--raavi-space-2); max-inline-size: 64rem; }
.editor-page.narrow { max-inline-size: 40rem; }
h1 { margin: 0 0 var(--raavi-space-2); font-size: 1.4rem; }
.title { font-size: 1.3rem; width: 100%; }
.bar { display: flex; flex-wrap: wrap; align-items: center; gap: var(--raavi-space-2); position: sticky; inset-block-start: var(--raavi-header-offset, var(--raavi-header-height)); z-index: 6; background: var(--raavi-bg); padding-block: var(--raavi-space-2); }
.grow { flex: 1 1 16rem; min-inline-size: 0; }
.title-row { display: grid; gap: 2px; }
.parent-link { font-size: 0.78rem; color: var(--raavi-text-muted); text-decoration: none; display: inline-flex; align-items: center; gap: 2px; overflow: hidden; text-overflow: ellipsis; white-space: nowrap; }
.parent-link:hover { color: var(--p-primary-color); text-decoration: underline; }
.save-state { font-size: 0.85rem; color: var(--raavi-text-muted); white-space: nowrap; }
.save-state.conflict, .save-state.error { color: var(--raavi-danger); }
.row { display: flex; align-items: center; gap: var(--raavi-space-2); }
.actions { display: flex; gap: var(--raavi-space-2); margin-block-start: var(--raavi-space-2); }
.form { display: grid; gap: var(--raavi-space-2); }
.muted { color: var(--raavi-text-muted); }
.small { font-size: 0.85rem; margin: 0; }
.preview-title { font-size: 1.8rem; }
.ai-bar { display: flex; flex-wrap: wrap; align-items: center; gap: var(--raavi-space-2); padding: var(--raavi-space-2); border: 1px solid var(--raavi-border); border-radius: var(--raavi-radius-sm); background: var(--raavi-surface); }
.ai-bar__ai-inline { display: none; flex-wrap: wrap; align-items: center; gap: var(--raavi-space-2); }
.ai-bar__ai-menu { display: flex; align-items: center; }
@media (min-width: 48rem) {
  .ai-bar__ai-inline { display: flex; }
  .ai-bar__ai-menu { display: none; }
}
.tpl-vars-form { display: grid; gap: var(--raavi-space-2); }
.req { color: var(--raavi-danger); }
.section-title { font-size: 1rem; margin: 0; font-weight: 600; }
.tpl-picker { display: grid; gap: var(--raavi-space-2); padding-block: var(--raavi-space-2); border-block-end: 1px solid var(--raavi-border); }
.tpl-vars-inline { display: grid; gap: var(--raavi-space-2); padding: var(--raavi-space-3); border: 1px solid var(--raavi-border); border-radius: var(--raavi-radius-md); background: var(--raavi-surface); }
.tpl-vars-inline .sub { margin: 0; font-size: 0.95rem; }
.file-import { display: grid; gap: var(--raavi-space-2); padding-block: var(--raavi-space-2); border-block-end: 1px solid var(--raavi-border); }
.confluence { margin-block: var(--raavi-space-2); }
.confluence .wide { inline-size: 100%; }
.ok { color: var(--p-green-600); margin: 0; font-size: 0.9rem; }
.visually-hidden { position: absolute; inline-size: 1px; block-size: 1px; padding: 0; margin: -1px; overflow: hidden; clip-path: inset(50%); white-space: nowrap; border: 0; }
.edit-highlight-bar {
  display: flex;
  gap: var(--raavi-space-2);
  margin-block: var(--raavi-space-2);
  padding: var(--raavi-space-2);
  border: 1px solid var(--raavi-border);
  border-radius: var(--raavi-radius-sm);
  background: var(--raavi-surface);
}
</style>

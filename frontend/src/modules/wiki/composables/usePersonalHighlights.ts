import { ref, watch, type Ref } from 'vue'
import { wikiApi, type PageHighlight, type PageHighlights } from '@/core/api/wiki'
import { publicDocsApi } from '@/core/api/publicDocs'
import type { TextQuote } from '@/modules/editor/extensions/commentAnchors'
import type { HighlightColor, PersonalHighlight } from '@/modules/editor/extensions/personalHighlights'

let saveTimer: ReturnType<typeof setTimeout> | undefined

function toPersonal(items: PageHighlight[]): PersonalHighlight[] {
  return items.map((h) => ({
    id: h.id,
    color: h.color as HighlightColor,
    exact: h.exact,
    prefix: h.prefix,
    suffix: h.suffix,
    createdAt: h.createdAt,
  }))
}

export function usePersonalHighlights(options: {
  contentId: Ref<string | null>
  versionId: Ref<string | null | undefined>
  publicSpaceKey?: Ref<string | null>
  publicSlug?: Ref<string | null>
  isPublicGuest?: Ref<boolean>
}) {
  const items = ref<PersonalHighlight[]>([])
  const loading = ref(false)
  const dirty = ref(false)

  async function load() {
    const pid = options.contentId.value
    const pub = options.isPublicGuest?.value && options.publicSpaceKey?.value && options.publicSlug?.value
    if (!pid && !pub) {
      items.value = []
      return
    }
    loading.value = true
    try {
      let res: PageHighlights
      if (pub) {
        res = await publicDocsApi.highlights(options.publicSpaceKey!.value!, options.publicSlug!.value!)
      } else if (pid) {
        res = await wikiApi.pageHighlights(pid)
      } else {
        return
      }
      items.value = toPersonal(res.items)
      dirty.value = false
    } catch {
      items.value = []
    } finally {
      loading.value = false
    }
  }

  function scheduleSave() {
    dirty.value = true
    if (saveTimer) clearTimeout(saveTimer)
    saveTimer = setTimeout(() => void save(), 600)
  }

  async function save() {
    if (!dirty.value) return
    const pid = options.contentId.value
    const pub = options.isPublicGuest?.value && options.publicSpaceKey?.value && options.publicSlug?.value
    const payload = items.value.map((h) => ({
      id: h.id,
      color: h.color,
      exact: h.exact,
      prefix: h.prefix,
      suffix: h.suffix,
      savedAtVersionId: options.versionId.value ?? null,
      createdAt: h.createdAt ?? new Date().toISOString(),
    }))
    try {
      if (pub) {
        await publicDocsApi.putHighlights(options.publicSpaceKey!.value!, options.publicSlug!.value!, payload)
      } else if (pid) {
        await wikiApi.putPageHighlights(pid, payload)
      }
      dirty.value = false
    } catch {
      /* keep dirty for retry */
    }
  }

  function addFromQuote(quote: TextQuote | null, color: HighlightColor) {
    if (!quote?.exact) return
    const id = crypto.randomUUID()
    const next: PersonalHighlight = {
      id,
      color,
      exact: quote.exact,
      prefix: quote.prefix,
      suffix: quote.suffix,
      createdAt: new Date().toISOString(),
    }
    items.value = [...items.value, next]
    scheduleSave()
  }

  function remove(id: string) {
    items.value = items.value.filter((h) => h.id !== id)
    scheduleSave()
  }

  function clearAll() {
    items.value = []
    scheduleSave()
  }

  function removeOrphans(locatedIds: readonly string[]) {
    const ok = new Set(locatedIds)
    const next = items.value.filter((h) => ok.has(h.id))
    if (next.length === items.value.length) return 0
    const removed = items.value.length - next.length
    items.value = next
    scheduleSave()
    return removed
  }

  watch(
    () => [options.contentId.value, options.publicSpaceKey?.value, options.publicSlug?.value],
    () => void load(),
    { immediate: true },
  )

  return { items, loading, load, addFromQuote, remove, clearAll, removeOrphans, save }
}
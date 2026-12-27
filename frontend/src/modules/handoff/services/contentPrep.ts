import type { RaaviDoc } from '@/core/api/wiki'
import type { BoardElement } from '@/core/api/whiteboards'

export type HandoffContentType = 'selection' | 'block' | 'page' | 'slide' | 'custom'

export function slideToHandoffText(slide: { title: string; body: string; notes?: string | null }): string {
  const parts: string[] = []
  if (slide.title.trim()) parts.push(slide.title.trim())
  if (slide.body.trim()) parts.push(slide.body.trim())
  const notes = slide.notes?.trim()
  if (notes) parts.push('', 'Notes:', notes)
  return parts.join('\n').trimEnd()
}

export function slidesDeckToHandoffText(
  deckTitle: string,
  slides: { title: string; body: string; notes: string }[],
  opts?: { includeNotes?: boolean },
): string {
  const lines = [deckTitle.trim(), '']
  slides.forEach((s, i) => {
    lines.push(`--- ${i + 1} ---`)
    const slide = opts?.includeNotes === false ? { ...s, notes: '' } : s
    lines.push(slideToHandoffText(slide), '')
  })
  return lines.join('\n').trimEnd()
}

export function combineHandoffText(instructions: string | null | undefined, content: string, contentTitle?: string | null): string {
  const parts: string[] = []
  const instr = (instructions ?? '').trim()
  const body = content.replace(/\r\n/g, '\n').trimEnd()
  if (instr) {
    parts.push('Instructions:', instr, '')
  }
  if (contentTitle?.trim()) {
    parts.push(`Source: ${contentTitle.trim()}`, '')
  }
  parts.push('Content:', '--------------------------------', body, '--------------------------------')
  return parts.join('\n')
}

/** Walk document JSON and extract readable plain text (no HTML). */
export function docToPlainText(doc: RaaviDoc | null | undefined): string {
  if (!doc?.doc?.content?.length) return ''
  return walkNodes(doc.doc.content).trimEnd()
}

/** Plain text for a single top-level block node (editor handoff). */
export function docFragmentToPlainText(node: DocNode | null | undefined): string {
  if (!node) return ''
  return walkNodes([node]).trimEnd()
}

export function taskToHandoffText(task: { title: string; notes?: string | null }): string {
  const title = task.title.trim()
  const notes = task.notes?.trim()
  if (!notes) return title
  return `${title}\n\n${notes}`.trimEnd()
}

export function calendarEventToHandoffText(event: {
  title: string
  description?: string | null
  location?: string | null
  allDay?: boolean
  startDate: string
  startTime?: string | null
  endDate: string
  endTime?: string | null
  timeZone?: string | null
  type?: string | null
  status?: string | null
  priority?: string | null
  onlineUrl?: string | null
  attendees?: { name: string; optional?: boolean }[]
}): string {
  const lines: string[] = [event.title.trim()]
  const when = formatEventWhen(event)
  if (when) lines.push('', when)
  const meta: string[] = []
  if (event.type?.trim()) meta.push(`Type: ${event.type.trim()}`)
  if (event.status?.trim()) meta.push(`Status: ${event.status.trim()}`)
  if (event.priority?.trim()) meta.push(`Priority: ${event.priority.trim()}`)
  if (meta.length) lines.push(...meta)
  const loc = event.location?.trim()
  if (loc) lines.push('', `Location: ${loc}`)
  const url = event.onlineUrl?.trim()
  if (url) lines.push(`Online: ${url}`)
  const attendees = event.attendees?.filter((a) => a.name.trim())
  if (attendees?.length) {
    lines.push('', 'Attendees:')
    for (const a of attendees) {
      lines.push(a.optional ? `- ${a.name.trim()} (optional)` : `- ${a.name.trim()}`)
    }
  }
  const desc = event.description?.trim()
  if (desc) lines.push('', desc)
  return lines.join('\n').trimEnd()
}

export function blogPostListToHandoffText(
  spaceTitle: string,
  posts: { title: string; createdAt: string; createdByName?: string | null; featured?: boolean }[],
): string {
  const lines = [spaceTitle.trim(), '']
  if (!posts.length) {
    lines.push('(no posts)')
    return lines.join('\n').trimEnd()
  }
  posts.forEach((p, i) => {
    const meta = [p.createdByName?.trim(), p.createdAt?.trim()].filter(Boolean).join(' · ')
    let line = `${i + 1}. ${p.title.trim()}`
    if (meta) line += ` (${meta})`
    if (p.featured) line += ' [featured]'
    lines.push(line)
  })
  return lines.join('\n').trimEnd()
}

export function blogPostToHandoffText(post: {
  title: string
  createdAt?: string | null
  createdByName?: string | null
  bodyText: string
}): string {
  const lines = [post.title.trim()]
  const author = post.createdByName?.trim()
  if (author) lines.push(`Author: ${author}`)
  if (post.createdAt?.trim()) lines.push(`Date: ${post.createdAt.trim()}`)
  const body = post.bodyText.trim()
  if (body) lines.push('', body)
  return lines.join('\n').trimEnd()
}

export type HandoffCalendarOccurrence = {
  startDate: string
  startTime?: string | null
  endDate?: string | null
  endTime?: string | null
  allDay?: boolean
  freeBusyOnly?: boolean
  title: string
  calendarName?: string | null
  location?: string | null
}

/** Plain-text list of occurrences in the current calendar range (agenda / week / month, etc.). */
export function calendarOccurrencesToHandoffText(rangeLabel: string, occurrences: HandoffCalendarOccurrence[]): string {
  const lines = [rangeLabel.trim(), '']
  if (!occurrences.length) {
    lines.push('(no events)')
    return lines.join('\n').trimEnd()
  }
  occurrences.forEach((o, i) => {
    const when = formatOccurrenceWhen(o)
    const title = o.freeBusyOnly ? '(free/busy)' : o.title.trim() || '(untitled)'
    const where = o.location?.trim()
    const cal = o.calendarName?.trim()
    let line = `${i + 1}. ${when} — ${title}`
    if (cal) line += ` [${cal}]`
    if (where) line += ` @ ${where}`
    lines.push(line)
  })
  return lines.join('\n').trimEnd()
}

function formatOccurrenceWhen(o: HandoffCalendarOccurrence): string {
  if (o.allDay) {
    if (o.startDate === o.endDate || !o.endDate) return `${o.startDate} (all day)`
    return `${o.startDate} – ${o.endDate} (all day)`
  }
  const start = [o.startDate, o.startTime?.trim()].filter(Boolean).join(' ')
  const end = o.endDate && (o.endDate !== o.startDate || o.endTime) ? [o.endDate, o.endTime?.trim()].filter(Boolean).join(' ') : null
  return end ? `${start} – ${end}` : start
}

function formatEventWhen(event: {
  allDay?: boolean
  startDate: string
  startTime?: string | null
  endDate: string
  endTime?: string | null
  timeZone?: string | null
}): string {
  const tz = event.timeZone?.trim()
  const tzSuffix = tz ? ` (${tz})` : ''
  if (event.allDay) {
    if (event.startDate === event.endDate) return `When: ${event.startDate} (all day)${tzSuffix}`
    return `When: ${event.startDate} – ${event.endDate} (all day)${tzSuffix}`
  }
  const start = [event.startDate, event.startTime?.trim()].filter(Boolean).join(' ')
  const end = [event.endDate, event.endTime?.trim()].filter(Boolean).join(' ')
  return `When: ${start} – ${end}${tzSuffix}`
}

export function searchHitsToHandoffText(query: string, hits: { title: string; spaceKey: string; snippet: string }[]): string {
  const lines = [`Query: ${query.trim()}`, '']
  hits.forEach((h, i) => {
    lines.push(`${i + 1}. ${h.title} (${h.spaceKey})`, h.snippet.trim(), '')
  })
  return lines.join('\n').trimEnd()
}

export function askAnswerToHandoffText(
  query: string,
  answerText: string,
  sources: { number: number; title: string; spaceKey: string; snippet: string }[],
): string {
  const lines = [`Question: ${query.trim()}`, '', 'Answer:', answerText.trim(), '']
  if (sources.length) {
    lines.push('Sources:')
    for (const s of sources) {
      lines.push(`[${s.number}] ${s.title} (${s.spaceKey})`, s.snippet.trim(), '')
    }
  }
  return lines.join('\n').trimEnd()
}

type DocNode = { type?: string; text?: string; content?: DocNode[]; attrs?: Record<string, unknown> }

function walkNodes(nodes: DocNode[], depth = 0): string {
  const lines: string[] = []
  for (const node of nodes) {
    const type = node.type ?? ''
  switch (type) {
      case 'text':
        if (node.text) lines.push(node.text)
        break
      case 'hardBreak':
        lines.push('\n')
        break
      case 'paragraph':
      case 'heading': {
        const t = walkNodes(node.content ?? [], depth)
        if (t.trim()) lines.push(t)
        break
      }
      case 'bulletList':
      case 'orderedList':
      case 'taskList':
        for (const li of node.content ?? []) {
          const item = walkNodes(li.content ?? [], depth + 1)
          if (item.trim()) lines.push(`${'  '.repeat(depth)}• ${item.replace(/\n+/g, ' ').trim()}`)
        }
        break
      case 'listItem':
      case 'taskItem':
        lines.push(walkNodes(node.content ?? [], depth))
        break
      case 'blockquote':
        lines.push(walkNodes(node.content ?? [], depth))
        break
      case 'codeBlock':
        lines.push((node.content ?? []).map((c) => c.text ?? '').join(''))
        break
      case 'horizontalRule':
        lines.push('---')
        break
      case 'table': {
        for (const row of node.content ?? []) {
          const cells = (row.content ?? []).map((cell) => walkNodes(cell.content ?? [], depth).replace(/\s+/g, ' ').trim())
          lines.push(cells.filter(Boolean).join('\t'))
        }
        break
      }
      default:
        if (node.content?.length) lines.push(walkNodes(node.content, depth))
        break
    }
  }
  return lines.join('\n')
}

function boardElementText(e: BoardElement): string | null {
  if (e.hidden) return null
  if (e.type === 'Table') {
    const rows = e.rows ?? 1
    const cols = e.cols ?? 1
    const cells = e.cells ?? []
    const lines: string[] = []
    for (let r = 0; r < rows; r++) {
      const line: string[] = []
      for (let c = 0; c < cols; c++) {
        line.push((cells[r * cols + c] ?? '').replace(/\s+/g, ' ').trim())
      }
      if (line.some(Boolean)) lines.push(line.join('\t'))
    }
    return lines.length ? lines.join('\n') : null
  }
  if (e.type === 'Image') {
    const alt = e.alt?.trim()
    return alt || null
  }
  if (e.type === 'Text' || e.type === 'Sticky' || e.type === 'Connector') {
    const t = e.text.trim()
    return t || null
  }
  const t = e.text?.trim()
  if (t) return t
  if (e.type === 'Pen' && (e.points?.length ?? 0) > 0) return `[${e.type}]`
  if (['Rect', 'Ellipse', 'RoundRect', 'Star', 'Arrow'].includes(e.type)) return `[${e.type}]`
  return null
}

/** Readable text from board elements (selection or full board). */
export function whiteboardToHandoffText(opts: {
  title: string
  description?: string | null
  elements: BoardElement[]
  selectedIds?: string[] | null
}): string {
  const visible = opts.elements.filter((e) => !e.hidden)
  const pool = opts.selectedIds?.length ? visible.filter((e) => opts.selectedIds!.includes(e.id)) : visible
  const lines: string[] = [opts.title.trim()]
  const desc = opts.description?.trim()
  if (desc) lines.push('', desc)
  lines.push('')
  for (const e of pool) {
    const text = boardElementText(e)
    if (!text) continue
    if (e.type === 'Table') {
      lines.push(`[Table]`, text, '')
      continue
    }
    lines.push(text, '')
  }
  return lines.join('\n').trimEnd()
}

export type HandoffDbColumn = { id: string; name: string; type: string }
export type HandoffDbRow = { values: Record<string, unknown> }

export function databaseTableToHandoffText(
  name: string,
  columns: HandoffDbColumn[],
  rows: HandoffDbRow[],
  formatValue: (col: HandoffDbColumn, value: unknown) => string,
  opts?: { total?: number; showing?: number },
): string {
  const lines = [name.trim(), '']
  if (opts?.total != null && opts.showing != null && opts.total > opts.showing) {
    lines.push(`(${opts.showing} / ${opts.total} rows)`, '')
  }
  if (!columns.length) return lines.join('\n').trimEnd()
  lines.push(columns.map((c) => c.name).join('\t'))
  for (const row of rows) {
    lines.push(columns.map((c) => formatValue(c, row.values[c.id])).join('\t'))
  }
  return lines.join('\n').trimEnd()
}

export function assertHandoffContentLength(text: string, max: number): { ok: true } | { ok: false; length: number } {
  const len = [...text].length
  if (len > max) return { ok: false, length: len }
  return { ok: true }
}
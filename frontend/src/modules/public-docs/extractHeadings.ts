import type { RaaviDoc } from '@/core/api/wiki'

export interface TocHeading {
  id: string
  level: number
  text: string
}

function textOf(node: { content?: { type: string; text?: string }[] }): string {
  return (node.content ?? []).filter((c) => c.type === 'text' && c.text).map((c) => c.text!).join('')
}

/** Headings from Raavi Document JSON (for public TOC). */
export function extractHeadings(doc: RaaviDoc | null): TocHeading[] {
  if (!doc?.doc?.content) return []
  const out: TocHeading[] = []
  let index = 0
  for (const block of doc.doc.content) {
    if (block.type !== 'heading') continue
    const level = Math.min(6, Math.max(1, Number((block as { attrs?: { level?: number } }).attrs?.level ?? 1)))
    const text = textOf(block as { content?: { type: string; text?: string }[] }).trim()
    if (!text) continue
    const id = `h-${index++}`
    out.push({ id, level, text })
  }
  return out
}

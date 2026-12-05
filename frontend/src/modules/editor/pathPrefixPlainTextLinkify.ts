/** Display-only: wrap plain-text path prefixes (and matching absolute URLs) in link marks. Storage unchanged. */

import { getPathRewriteRules, rewritePathHref, type PathRewrite } from './pathRewrites'

type DocNode = Record<string, unknown>

function isPathChar(c: string): boolean {
  return /^[A-Za-z0-9/._~%?&=-]$/.test(c)
}

function hasLinkMark(node: DocNode): boolean {
  const marks = node.marks
  return Array.isArray(marks) && marks.some((m) => m && typeof m === 'object' && (m as DocNode).type === 'link')
}

function cloneMarks(marks: unknown): DocNode[] {
  return Array.isArray(marks) ? (structuredClone(marks) as DocNode[]) : []
}

type Part = { text: string; href: string | null }

function collectUrlMatches(text: string, rules: readonly PathRewrite[]): Array<{ start: number; end: number; href: string }> {
  const matches: Array<{ start: number; end: number; href: string }> = []
  for (let i = 0; i < text.length; i++) {
  if (!text.startsWith('http://', i) && !text.startsWith('https://', i)) continue
    let j = i
    while (j < text.length && !/[\s"'<>)\]]/.test(text[j]!)) j++
    let candidate = text.slice(i, j)
    while (candidate.length > 0 && /[.,;:]/.test(candidate.at(-1)!)) {
      candidate = candidate.slice(0, -1)
      j--
    }
    if (rewritePathHref(candidate)) matches.push({ start: i, end: j, href: candidate })
    i = j
  }
  return matches
}

function collectPathMatches(text: string, rules: readonly PathRewrite[]): Array<{ start: number; end: number; href: string }> {
  const matches: Array<{ start: number; end: number; href: string }> = []
  for (const rule of rules) {
    const p = rule.prefix
    if (!p) continue
    const pl = p.length
    for (let i = 0; i <= text.length - pl; i++) {
      if (text.slice(i, i + pl).toLowerCase() !== p.toLowerCase()) continue
      if (i > 0 && /[A-Za-z0-9/_-]/.test(text[i - 1]!)) continue
      const after = i + pl
      if (after >= text.length || text[after] !== '/') continue
      let end = after + 1
      while (end < text.length && isPathChar(text[end]!)) end++
      const candidate = text.slice(i, end)
      if (rewritePathHref(candidate)) matches.push({ start: i, end, href: candidate })
    }
  }
  return matches
}

function splitPlainText(text: string, rules: readonly PathRewrite[]): Part[] {
  const matches = [...collectUrlMatches(text, rules), ...collectPathMatches(text, rules)]
  if (matches.length === 0) return [{ text, href: null }]
  matches.sort((a, b) => a.start - b.start || b.end - b.start - (a.end - a.start))
  const merged: typeof matches = []
  for (const m of matches) {
    if (merged.some((x) => m.start < x.end && m.end > x.start)) continue
    merged.push(m)
  }
  merged.sort((a, b) => a.start - b.start)
  const parts: Part[] = []
  let pos = 0
  for (const { start, end, href } of merged) {
    if (start > pos) parts.push({ text: text.slice(pos, start), href: null })
    parts.push({ text: text.slice(start, end), href })
    pos = end
  }
  if (pos < text.length) parts.push({ text: text.slice(pos), href: null })
  return parts
}

function walkInlines(inlines: DocNode[], rules: readonly PathRewrite[]) {
  for (let i = 0; i < inlines.length; i++) {
    const t = inlines[i]
    if (!t || t.type !== 'text' || hasLinkMark(t)) continue
    const text = typeof t.text === 'string' ? t.text : ''
    if (!text) continue
    const splits = splitPlainText(text, rules)
    if (splits.length === 1 && !splits[0]!.href) continue
    const replacement: DocNode[] = []
    for (const part of splits) {
      if (!part.text) continue
      if (part.href) {
        const linkMarks = cloneMarks(t.marks)
        linkMarks.push({ type: 'link', attrs: { href: part.href } })
        replacement.push({ type: 'text', text: part.text, marks: linkMarks })
      } else {
        const plain: DocNode = { type: 'text', text: part.text }
        if (Array.isArray(t.marks) && t.marks.length) plain.marks = cloneMarks(t.marks)
        replacement.push(plain)
      }
    }
    inlines.splice(i, 1, ...replacement)
    i += replacement.length - 1
  }
}

const INLINE_CONTAINER_TYPES = new Set(['paragraph', 'heading', 'tableCell', 'tableHeader'])

function walkBlocks(nodes: DocNode[], rules: readonly PathRewrite[]) {
  for (const node of nodes) {
    if (!node || typeof node !== 'object') continue
    const type = node.type
    const inner = node.content
    if (!Array.isArray(inner)) continue
    if (typeof type === 'string' && INLINE_CONTAINER_TYPES.has(type)) {
      walkInlines(inner as DocNode[], rules)
    }
    walkBlocks(inner as DocNode[], rules)
  }
}

export function linkifyPlainTextPaths<T extends DocNode>(doc: T): T {
  const rules = getPathRewriteRules()
  if (!rules.length) return doc
  const clone = structuredClone(doc) as T
  if (Array.isArray(clone.content)) walkBlocks(clone.content as DocNode[], rules)
  return clone
}
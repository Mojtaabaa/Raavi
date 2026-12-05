/** Extract plain text from a Raavi document envelope or Tiptap doc node (best-effort). */

export function extractDocPlainText(body: unknown, maxChars: number): string {
  if (!body || typeof body !== 'object') return ''
  const record = body as Record<string, unknown>
  const doc = record.doc ?? body
  const lines: string[] = []
  walk(doc, lines)
  const joined = lines.join('\n').replace(/\n{3,}/g, '\n\n').trim()
  if (joined.length <= maxChars) return joined
  return joined.slice(0, maxChars) + '\n…'
}

function walk(node: unknown, out: string[]): void {
  if (!node || typeof node !== 'object') return
  const n = node as Record<string, unknown>
  if (n.type === 'text' && typeof n.text === 'string') {
    out.push(n.text)
    return
  }
  const content = n.content
  if (Array.isArray(content)) {
    for (const child of content) walk(child, out)
    if (n.type === 'paragraph' || n.type === 'heading' || n.type === 'listItem') out.push('')
  }
}
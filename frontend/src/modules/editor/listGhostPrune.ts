/** Mirror of wiki ListGhostPruner — normalizes Confluence-style list markup before the editor renders. */

type DocNode = Record<string, unknown>

function isListType(n: DocNode): boolean {
  const t = n.type
  return t === 'bulletList' || t === 'orderedList'
}

function isInvisibleText(text: string): boolean {
  return text.replace(/[\u00a0\u200b\ufeff]/g, ' ').trim() === ''
}

function isEmptyParagraph(node: unknown): boolean {
  if (!node || typeof node !== 'object') return false
  const n = node as DocNode
  if (n.type !== 'paragraph') return false
  const c = n.content
  if (!Array.isArray(c) || c.length === 0) return true
  for (const child of c) {
    if (!child || typeof child !== 'object') return false
    const inline = child as DocNode
    const type = inline.type
    if (type === 'hardBreak') continue
    if (type === 'text') {
      const text = typeof inline.text === 'string' ? inline.text : ''
      if (isInvisibleText(text)) continue
      return false
    }
    return false
  }
  return true
}

function isWrapperOnlyListItem(content: DocNode[]): boolean {
  let nestedList: DocNode | null = null
  for (const block of content) {
    if (!block || typeof block !== 'object') return false
    if (isListType(block)) {
      if (nestedList) return false
      nestedList = block
      continue
    }
    if (!isEmptyParagraph(block)) return false
  }
  return nestedList !== null
}

function isGhostOnlyListItem(item: DocNode): boolean {
  const content = item.content
  if (!Array.isArray(content) || content.length === 0) return true
  if (content.some((n) => n && typeof n === 'object' && isListType(n as DocNode))) return false
  return content.every((n) => isEmptyParagraph(n))
}

function hoistWrapperItems(items: DocNode[]): void {
  for (let i = 0; i < items.length; i++) {
    const item = items[i]
    if (!item || typeof item !== 'object' || item.type !== 'listItem') continue
    const content = item.content
    if (!Array.isArray(content) || !isWrapperOnlyListItem(content as DocNode[])) continue
    const nested = (content as DocNode[]).find((n) => isListType(n))
    const nestedItems = nested?.content
    if (!Array.isArray(nestedItems) || nestedItems.length === 0) continue
    items.splice(i, 1, ...(nestedItems as DocNode[]))
    i--
  }
}

function stripLeadingEmptyParagraphs(content: DocNode[]): void {
  while (content.length >= 2 && isEmptyParagraph(content[0]) && isEmptyParagraph(content[1])) {
    content.shift()
  }
}

function walk(nodes: DocNode[]): void {
  for (let i = nodes.length - 1; i >= 0; i--) {
    const node = nodes[i]
    if (!node || typeof node !== 'object') continue
    const inner = node.content
    if (!Array.isArray(inner)) continue
    walk(inner as DocNode[])
    const type = node.type
    if (type === 'bulletList' || type === 'orderedList') {
      hoistWrapperItems(inner as DocNode[])
      for (let j = inner.length - 1; j >= 0; j--) {
        const li = inner[j]
        if (li && typeof li === 'object' && isGhostOnlyListItem(li as DocNode)) inner.splice(j, 1)
      }
    } else if (type === 'listItem') {
      stripLeadingEmptyParagraphs(inner as DocNode[])
    }
  }
}

/** Returns a deep-cloned document root with list ghosts removed. */
function removeEmptyLists(nodes: DocNode[]): void {
  for (let i = nodes.length - 1; i >= 0; i--) {
    const node = nodes[i]
    if (!node || typeof node !== 'object') continue
    const inner = node.content
    if (Array.isArray(inner)) removeEmptyLists(inner as DocNode[])
    if (isListType(node) && Array.isArray(inner) && inner.length === 0) nodes.splice(i, 1)
  }
}

export function pruneListGhosts<T extends DocNode>(doc: T): T {
  const clone = structuredClone(doc) as T
  if (Array.isArray(clone.content)) {
    walk(clone.content as DocNode[])
    removeEmptyLists(clone.content as DocNode[])
  }
  return clone
}
import { marked, type Token, type Tokens } from 'marked'
import type { DocBlock } from '@/core/api/wiki'

type InlineMark = { type: string; attrs?: Record<string, unknown> }
type InlineNode = { type: 'text'; text: string; marks?: InlineMark[] }

const RTL = /[\u0590-\u08FF\uFB50-\uFDFF\uFE70-\uFEFF]/
const LATIN = /[A-Za-z]/

/** Block-level direction for mixed Persian/English (editor uses attrs.dir). */
function blockDir(text: string): 'auto' | 'rtl' | 'ltr' | undefined {
  const t = text.trim()
  if (!t) return undefined
  const rtl = RTL.test(t)
  const latin = LATIN.test(t)
  if (rtl && !latin) return 'rtl'
  if (rtl && latin) return 'auto'
  if (latin) return 'ltr'
  return 'auto'
}

function textNode(text: string, marks?: InlineMark[]): InlineNode {
  return marks?.length ? { type: 'text', text, marks } : { type: 'text', text }
}

function inlineFromTokens(tokens: Token[] | undefined, fallback: string): InlineNode[] {
  const nodes: InlineNode[] = []
  const list = tokens?.length ? tokens : fallback ? [({ type: 'text', text: fallback, raw: fallback } as Tokens.Text)] : []
  for (const t of list) {
    if (t.type === 'text') {
      if (t.text) nodes.push(textNode(t.text))
    } else if (t.type === 'strong') {
      const inner = (t as Tokens.Strong).tokens?.map((x) => (x as Tokens.Text).text).join('') ?? ''
      if (inner) nodes.push(textNode(inner, [{ type: 'bold' }]))
    } else if (t.type === 'em') {
      const inner = (t as Tokens.Em).tokens?.map((x) => (x as Tokens.Text).text).join('') ?? ''
      if (inner) nodes.push(textNode(inner, [{ type: 'italic' }]))
    } else if (t.type === 'codespan') {
      nodes.push(textNode((t as Tokens.Codespan).text, [{ type: 'code' }]))
    } else if (t.type === 'link') {
      const inner = (t as Tokens.Link).tokens?.map((x) => (x as Tokens.Text).text).join('') ?? (t as Tokens.Link).href
      nodes.push({ type: 'text', text: inner, marks: [{ type: 'link', attrs: { href: (t as Tokens.Link).href } }] })
    }
  }
  return nodes
}

function paragraph(tok: Tokens.Paragraph): DocBlock {
  const content = inlineFromTokens(tok.tokens, tok.text)
  const dir = blockDir(tok.text)
  return {
    type: 'paragraph',
    ...(dir ? { attrs: { dir } } : {}),
    content: content.length ? (content as DocBlock['content']) : undefined,
  } as DocBlock
}

function listItem(item: Tokens.ListItem): DocBlock {
  const blocks: DocBlock[] = []
  const textParts: string[] = []
  for (const tok of item.tokens ?? []) {
    if (tok.type === 'text') textParts.push((tok as Tokens.Text).text)
    else if (tok.type === 'list') blocks.push(convertList(tok as Tokens.List))
  }
  if (textParts.length) {
    blocks.unshift(paragraph({ type: 'paragraph', text: textParts.join('\n'), tokens: [], raw: textParts.join('\n') } as Tokens.Paragraph))
  }
  if (!blocks.length) blocks.push({ type: 'paragraph' } as DocBlock)
  return { type: 'listItem', content: blocks as DocBlock['content'] } as DocBlock
}

function convertList(tok: Tokens.List): DocBlock {
  return {
    type: tok.ordered ? 'orderedList' : 'bulletList',
    content: (tok.items ?? []).map(listItem) as DocBlock['content'],
  } as DocBlock
}

function convertTop(token: Token): DocBlock[] {
  switch (token.type) {
    case 'heading': {
      const h = token as Tokens.Heading
      const level = Math.min(4, Math.max(1, h.depth))
      const dir = blockDir(h.text)
      return [{
        type: 'heading',
        attrs: { level, ...(dir ? { dir } : {}) },
        content: inlineFromTokens(h.tokens, h.text) as DocBlock['content'],
      } as DocBlock]
    }
    case 'paragraph':
      return (token as Tokens.Paragraph).text.trim() ? [paragraph(token as Tokens.Paragraph)] : []
    case 'code':
      return [{
        type: 'codeBlock',
        attrs: { language: (token as Tokens.Code).lang || null },
        content: [{ type: 'text', text: (token as Tokens.Code).text }],
      } as DocBlock]
    case 'blockquote': {
      const inner: DocBlock[] = []
      for (const t of (token as Tokens.Blockquote).tokens ?? []) inner.push(...convertTop(t))
      return [{ type: 'blockquote', content: (inner.length ? inner : [{ type: 'paragraph' }]) as DocBlock['content'] } as DocBlock]
    }
    case 'list':
      return [convertList(token as Tokens.List)]
    case 'hr':
      return [{ type: 'horizontalRule' } as DocBlock]
    case 'space':
      return []
    default:
      return []
  }
}

/** Markdown → Raavi doc blocks (headings, lists, code, blockquote; inline bold/italic/code/link). */
export function markdownToDocBlocks(markdown: string): DocBlock[] {
  const tokens = marked.lexer(markdown.replace(/\r\n/g, '\n'), { gfm: true })
  const blocks: DocBlock[] = []
  for (const t of tokens) blocks.push(...convertTop(t))
  return blocks.length ? blocks : [{ type: 'paragraph' } as DocBlock]
}

export function markdownToRaaviDoc(markdown: string) {
  const content = markdownToDocBlocks(markdown)
  const dir = blockDir(markdown.slice(0, 8000)) ?? 'auto'
  return {
    schema: 'raavi.doc' as const,
    schemaVersion: 7,
    doc: { type: 'doc' as const, attrs: { dir }, content },
  }
}
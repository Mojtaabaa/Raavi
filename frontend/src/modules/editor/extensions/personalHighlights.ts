import { Extension } from '@tiptap/core'
import type { Node as PMNode } from '@tiptap/pm/model'
import { Plugin, PluginKey } from '@tiptap/pm/state'
import { Decoration, DecorationSet } from '@tiptap/pm/view'
import { flatten, locate, type TextQuote } from './commentAnchors'

export type HighlightColor = 'amber' | 'mint' | 'sky' | 'rose'

export interface PersonalHighlight extends TextQuote {
  id: string
  color: HighlightColor
  createdAt?: string
}

const COLOR_BG: Record<HighlightColor, string> = {
  amber: '#fef08a',
  mint: '#bbf7d0',
  sky: '#bae6fd',
  rose: '#fce7f3',
}

type HighlightState = {
  items: PersonalHighlight[]
  activeId: string | null
  decorations: DecorationSet
  located: string[]
}

export type PersonalHighlightMeta = { items: PersonalHighlight[]; activeId: string | null }

export const personalHighlightsKey = new PluginKey<HighlightState>('raavi-personal-highlights')

function build(doc: PMNode, items: PersonalHighlight[], activeId: string | null): { decorations: DecorationSet; located: string[] } {
  const f = flatten(doc)
  const decorations: Decoration[] = []
  const located: string[] = []
  for (const h of items) {
    const range = locate(f, h)
    if (!range) continue
    located.push(h.id)
    const isActive = h.id === activeId
    decorations.push(
      Decoration.inline(range.from, range.to, {
        class: isActive ? 'raavi-personal-highlight active' : 'raavi-personal-highlight',
        style: `background-color:${COLOR_BG[h.color] ?? COLOR_BG.amber}`,
        'data-highlight-id': h.id,
      }),
    )
  }
  return { decorations: DecorationSet.create(doc, decorations), located }
}

export interface PersonalHighlightOptions {
  items: PersonalHighlight[]
  activeId: string | null
  onLocated: (ids: string[]) => void
}

export const PersonalHighlights = Extension.create<PersonalHighlightOptions>({
  name: 'personalHighlights',

  addOptions() {
    return { items: [] as PersonalHighlight[], activeId: null, onLocated: () => undefined }
  },

  addProseMirrorPlugins() {
    const options = this.options
    return [
      new Plugin<HighlightState>({
        key: personalHighlightsKey,
        state: {
          init: (_, state) => {
            const built = build(state.doc, options.items, options.activeId)
            return { items: options.items, activeId: options.activeId, ...built }
          },
          apply(tr, value, _old, newState) {
            const meta = tr.getMeta(personalHighlightsKey) as PersonalHighlightMeta | undefined
            const items = meta?.items ?? value.items
            const activeId = meta ? meta.activeId : value.activeId
            if (!meta && !tr.docChanged) return value
            const built = build(newState.doc, items, activeId)
            return { items, activeId, ...built }
          },
        },
        view: () => {
          let last = ''
          return {
            update: (view) => {
              const located = personalHighlightsKey.getState(view.state)?.located ?? []
              const key = located.join(',')
              if (key !== last) {
                last = key
                options.onLocated(located)
              }
            },
          }
        },
        props: {
          decorations: (state) => personalHighlightsKey.getState(state)?.decorations,
        },
      }),
    ]
  },
})

export function pushPersonalHighlights(
  editor: { view: { state: import('@tiptap/pm/state').EditorState; dispatch: (tr: import('@tiptap/pm/state').Transaction) => void } },
  items: PersonalHighlight[],
  activeId: string | null,
) {
  editor.view.dispatch(editor.view.state.tr.setMeta(personalHighlightsKey, { items, activeId }))
}

export function findHighlightRange(editor: import('@tiptap/core').Editor, id: string, items: PersonalHighlight[]) {
  const h = items.find((x) => x.id === id)
  if (!h) return null
  return locate(flatten(editor.state.doc), h)
}
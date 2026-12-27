import { describe, expect, it } from 'vitest'
import { Editor } from '@tiptap/core'
import { createEditorRegistry } from '@/modules/editor/setup'
import { setPathRewritesForTests } from '@/modules/editor/pathRewrites'
import { pruneListGhosts } from '@/modules/editor/listGhostPrune'
import { linkifyPlainTextPaths } from '@/modules/editor/pathPrefixPlainTextLinkify'

const nestedListDoc = {
  type: 'doc',
  content: [
    {
      type: 'bulletList',
      content: [
        {
          type: 'listItem',
          content: [
            { type: 'paragraph' },
            {
              type: 'bulletList',
              content: [
                {
                  type: 'listItem',
                  content: [
                    {
                      type: 'paragraph',
                      content: [{ type: 'text', text: '(vianna/UI/LMS/Teacher/Create-normal-exam.html)' }],
                    },
                  ],
                },
              ],
            },
          ],
        },
      ],
    },
  ],
}

function openInEditor(doc: Record<string, unknown>) {
  const registry = createEditorRegistry({ t: (k) => k, searchUsers: async () => [] })
  let editor!: Editor
  expect(() => {
    editor = new Editor({
      extensions: registry.extensions({ views: true }),
      editable: false,
      content: doc,
    })
  }).not.toThrow()
  const text = editor!.getText()
  editor!.destroy()
  return text
}

describe('read-view document transform', () => {
  it('opens nested list after prune + linkify', () => {
    setPathRewritesForTests([{ prefix: 'vianna', baseUrl: 'https://svn.viannacloud.ir' }])
    const pruned = pruneListGhosts(nestedListDoc)
    const linked = linkifyPlainTextPaths(pruned)
    const text = openInEditor(linked)
    expect(text).toContain('vianna/UI/LMS/Teacher/Create-normal-exam.html')
  })
})
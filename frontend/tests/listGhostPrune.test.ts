import { describe, expect, it } from 'vitest'
import { pruneListGhosts } from '@/modules/editor/listGhostPrune'

describe('pruneListGhosts', () => {
  it('hoists wrapper list items with only empty paragraph before nested list', () => {
    const doc = {
      type: 'doc',
      content: [
        {
          type: 'bulletList',
          content: [
            {
              type: 'listItem',
              content: [
                { type: 'paragraph', content: [{ type: 'hardBreak' }] },
                {
                  type: 'bulletList',
                  content: [
                    {
                      type: 'listItem',
                      content: [{ type: 'paragraph', content: [{ type: 'text', text: 'nested' }] }],
                    },
                  ],
                },
              ],
            },
          ],
        },
      ],
    }
    const out = pruneListGhosts(doc)
    const list = (out.content as { content: unknown[] }[])[0]
    expect(list).toBeDefined()
    const items = list!.content
    expect(items).toHaveLength(1)
    expect(JSON.stringify(out)).toContain('nested')
  })

  it('keeps a leading empty paragraph before nested list (editor schema)', () => {
    const doc = {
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
                      content: [{ type: 'paragraph', content: [{ type: 'text', text: 'x' }] }],
                    },
                  ],
                },
              ],
            },
          ],
        },
      ],
    }
    const out = pruneListGhosts(doc)
    const item = (out.content as { content: { content: { type: string }[] }[] }[])[0]!.content[0]!
    expect(item.content[0]?.type).toBe('paragraph')
    expect(JSON.stringify(out)).toContain('x')
  })

  it('drops spacer list items', () => {
    const doc = {
      type: 'doc',
      content: [
        {
          type: 'bulletList',
          content: [
            { type: 'listItem', content: [{ type: 'paragraph' }] },
            { type: 'listItem', content: [{ type: 'paragraph', content: [{ type: 'text', text: 'ok' }] }] },
          ],
        },
      ],
    }
    const out = pruneListGhosts(doc)
    const list = (out.content as { content: unknown[] }[])[0]
    expect(list).toBeDefined()
    const items = list!.content
    expect(items).toHaveLength(1)
  })
})
import { describe, expect, it } from 'vitest'
import { markdownToDocBlocks } from '@/modules/editor/markdownToDoc'

describe('markdownToDocBlocks', () => {
  it('converts headings, lists, and code', () => {
    const blocks = markdownToDocBlocks('## Title\n\n- one\n- two\n\n```js\nx=1\n```')
    expect(blocks[0]?.type).toBe('heading')
    expect(blocks.some((b) => b.type === 'bulletList')).toBe(true)
    expect(blocks.some((b) => b.type === 'codeBlock')).toBe(true)
  })
})
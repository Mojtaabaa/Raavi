import { describe, expect, it } from 'vitest'
import { setPathRewritesForTests } from '@/modules/editor/pathRewrites'
import { linkifyPlainTextPaths } from '@/modules/editor/pathPrefixPlainTextLinkify'

describe('pathPrefixPlainTextLinkify', () => {
  it('wraps plain vianna paths in link marks for read view only', () => {
    setPathRewritesForTests([{ prefix: 'vianna', baseUrl: 'https://svn.viannacloud.ir' }])
    const doc = {
      type: 'doc',
      content: [
        {
          type: 'paragraph',
          content: [{ type: 'text', text: '(vianna/UI/a.html)' }],
        },
      ],
    }
    const out = linkifyPlainTextPaths(doc)
    const inlines = (out.content as { content: { type: string; marks?: { type: string; attrs?: { href: string } }[] }[] }[])[0]!
      .content
    const link = inlines.find((n) => n.marks?.some((m) => m.type === 'link'))
    expect(link?.marks?.[0]?.attrs?.href).toBe('vianna/UI/a.html')
  })
})
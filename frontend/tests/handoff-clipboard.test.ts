import { describe, expect, it, vi, beforeEach } from 'vitest'
import { writeHandoffClipboard } from '@/modules/handoff/services/clipboard'
import { isSafeHandoffUrl, openHandoffDestination } from '@/modules/handoff/services/navigation'

describe('handoff clipboard', () => {
  const nav = globalThis.navigator as Navigator & { clipboard: Clipboard }

  beforeEach(() => {
    vi.restoreAllMocks()
    nav.clipboard = { writeText: vi.fn() } as unknown as Clipboard
    Object.defineProperty(document, 'execCommand', { configurable: true, value: vi.fn(() => false) })
  })

  it('reports unsupported when clipboard API is missing', async () => {
    const prev = nav.clipboard
    // @ts-expect-error test override
    delete nav.clipboard
    expect(await writeHandoffClipboard('hello', false)).toEqual({ ok: false, code: 'unsupported' })
    nav.clipboard = prev
  })

  it('succeeds when writeText resolves', async () => {
    vi.spyOn(nav.clipboard, 'writeText').mockResolvedValue()
    expect(await writeHandoffClipboard('text', false)).toEqual({ ok: true })
  })

  it('maps permission denial', async () => {
    vi.spyOn(nav.clipboard, 'writeText').mockRejectedValue(new DOMException('denied', 'NotAllowedError'))
    expect(await writeHandoffClipboard('text', false)).toEqual({ ok: false, code: 'denied' })
  })
})

describe('handoff navigation', () => {
  it('validates safe urls', () => {
    expect(isSafeHandoffUrl('https://a.example')).toBe(true)
    expect(isSafeHandoffUrl('javascript:alert(1)')).toBe(false)
  })

  it('rejects javascript urls', () => {
    expect(openHandoffDestination('javascript:alert(1)')).toBeNull()
  })

  it('opens https with noopener', () => {
    const open = vi.fn().mockReturnValue({})
    vi.stubGlobal('open', open)
    openHandoffDestination('https://chatgpt.com')
    expect(open).toHaveBeenCalledWith('https://chatgpt.com/', '_blank', 'noopener,noreferrer')
    vi.unstubAllGlobals()
  })
})
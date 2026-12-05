import { describe, expect, it, vi, beforeEach } from 'vitest'
import type { HandoffProvider } from '@/modules/handoff/api/handoff'

vi.mock('@/modules/handoff/api/handoff', () => ({
  handoffApi: {
    config: vi.fn().mockResolvedValue({ maxContentLength: 100 }),
    updatePreferences: vi.fn().mockResolvedValue({}),
  },
}))

import { completeHandoffTransfer, ensureHandoffConfig, resetHandoffConfigCacheForTests } from '@/modules/handoff/services/handoffService'
import { writeHandoffClipboard } from '@/modules/handoff/services/clipboard'

vi.mock('@/modules/handoff/services/clipboard', () => ({
  writeHandoffClipboard: vi.fn(),
}))

const provider: HandoffProvider = {
  id: 'p1',
  name: 'chatgpt',
  displayName: 'ChatGPT',
  description: null,
  baseUrl: 'https://chatgpt.com',
  icon: null,
  isEnabled: true,
  sortOrder: 0,
  isDefault: true,
  openMode: 'NewTab',
  isInstallationDefault: true,
}

describe('completeHandoffTransfer', () => {
  beforeEach(async () => {
    resetHandoffConfigCacheForTests()
    await ensureHandoffConfig()
    vi.mocked(writeHandoffClipboard).mockReset()
    vi.mocked(writeHandoffClipboard).mockResolvedValue({ ok: true })
  })

  it('rejects empty prepared text', async () => {
    const result = await completeHandoffTransfer(
      { provider, content: '', contentType: 'custom' },
      {} as Window,
    )
    expect(result).toEqual({ status: 'empty_content' })
  })

  it('rejects when tab was blocked after sync copy', async () => {
    vi.mocked(writeHandoffClipboard).mockClear()
    const result = await completeHandoffTransfer(
      { provider, content: 'hello', contentType: 'page' },
      null,
      { copiedSync: true },
    )
    expect(result).toEqual({ status: 'popup_blocked' })
    expect(writeHandoffClipboard).not.toHaveBeenCalled()
  })

  it('rejects oversized content', async () => {
    const result = await completeHandoffTransfer(
      { provider, content: 'x'.repeat(101), contentType: 'page' },
      {} as Window,
    )
    expect(result.status).toBe('too_long')
  })

  it('succeeds when clipboard and tab are ok', async () => {
    vi.mocked(writeHandoffClipboard).mockResolvedValue({ ok: true })
    const result = await completeHandoffTransfer(
      { provider, content: 'hello', contentType: 'page' },
      {} as Window,
    )
    expect(result).toEqual({ status: 'success', tabOpened: true })
  })

  it('skips async clipboard when copiedSync is true', async () => {
    vi.mocked(writeHandoffClipboard).mockClear()
    const result = await completeHandoffTransfer(
      { provider, content: 'hello', contentType: 'page' },
      {} as Window,
      { copiedSync: true },
    )
    expect(result).toEqual({ status: 'success', tabOpened: true })
    expect(writeHandoffClipboard).not.toHaveBeenCalled()
  })
})
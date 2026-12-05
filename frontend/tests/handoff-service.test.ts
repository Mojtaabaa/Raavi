import { describe, expect, it } from 'vitest'
import { buildHandoffPayload, resolveDefaultProvider } from '@/modules/handoff/services/handoffService'
import type { HandoffProvider } from '@/modules/handoff/api/handoff'

const base = (id: string, extra?: Partial<HandoffProvider>): HandoffProvider => ({
  id,
  name: id,
  displayName: id,
  description: null,
  baseUrl: 'https://example.com',
  icon: null,
  isEnabled: true,
  sortOrder: 0,
  isDefault: false,
  openMode: 'NewTab',
  isInstallationDefault: false,
  ...extra,
})

describe('handoff service', () => {
  it('resolves preferred, then last, then default, then first', async () => {
    const list = [base('a'), base('b', { isDefault: true }), base('c')]
    expect((await resolveDefaultProvider(list, { preferredProviderId: 'c', lastProviderId: 'a' }))?.id).toBe('c')
    expect((await resolveDefaultProvider(list, { preferredProviderId: null, lastProviderId: 'a' }))?.id).toBe('a')
    expect((await resolveDefaultProvider(list, { preferredProviderId: 'missing', lastProviderId: null }))?.id).toBe('b')
    expect((await resolveDefaultProvider([base('only')], { preferredProviderId: null, lastProviderId: null }))?.id).toBe('only')
  })

  it('builds combined payload', () => {
    const text = buildHandoffPayload({
      provider: base('x'),
      content: 'Body',
      contentType: 'page',
      contentTitle: 'Spec',
      prompt: 'Review',
      customInstruction: 'Be brief',
    })
    expect(text).toContain('Review')
    expect(text).toContain('Be brief')
    expect(text).toContain('Body')
    expect(text).toContain('Spec')
  })
})
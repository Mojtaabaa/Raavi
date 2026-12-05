import { describe, expect, it } from 'vitest'
import { promptFitsHandoff, resolveHandoffPromptKind } from '@/modules/handoff/services/handoffPromptFilter'

describe('handoff prompt filter', () => {
  const surface = { hasSelection: true, hasSection: true, hasSpace: true }

  it('excludes jira and multi-page prompts', () => {
    expect(promptFitsHandoff(['page', 'jira-issue'], surface)).toBe(false)
    expect(promptFitsHandoff(['pages'], surface)).toBe(false)
  })

  it('allows page and generic prompts', () => {
    expect(promptFitsHandoff(['page'], surface)).toBe(true)
    expect(promptFitsHandoff(['generic'], surface)).toBe(true)
  })

  it('resolves kind from declared contexts', () => {
    expect(resolveHandoffPromptKind(['selection', 'page'], surface, 'selection', true)).toBe('selection')
    expect(resolveHandoffPromptKind(['generic'], surface, 'page', false)).toBe('generic')
  })
})
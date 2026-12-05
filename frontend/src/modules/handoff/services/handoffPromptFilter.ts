/** Prompt Hub contexts that need connectors or data Handoff does not supply. */
export const HANDOFF_BLOCKED_PROMPT_CONTEXTS = ['jira-issue', 'jira-project', 'templar-report', 'pages'] as const

export type HandoffPromptSurface = {
  hasSelection: boolean
  hasSection: boolean
  hasSpace: boolean
}

/** Prompts listed in AI Handoff must be renderable with page/selection/section/space/generic only. */
export function promptFitsHandoff(contexts: string[], surface: HandoffPromptSurface): boolean {
  if (!contexts.length) return false
  if (contexts.some((c) => (HANDOFF_BLOCKED_PROMPT_CONTEXTS as readonly string[]).includes(c))) {
    return false
  }
  return contexts.some(
    (c) =>
      c === 'generic' ||
      c === 'page' ||
      (c === 'space' && surface.hasSpace) ||
      (c === 'selection' && surface.hasSelection) ||
      (c === 'section' && surface.hasSection),
  )
}

export function resolveHandoffPromptKind(
  contexts: string[],
  surface: HandoffPromptSurface,
  contentMode: 'selection' | 'block' | 'page' | 'slide' | 'custom',
  hasSelectedText: boolean,
): 'page' | 'selection' | 'section' | 'space' | 'generic' {
  if (contentMode === 'selection' && hasSelectedText && contexts.includes('selection')) {
    return 'selection'
  }
  if (contentMode === 'block' && surface.hasSection && contexts.includes('section')) {
    return 'section'
  }
  if (contexts.includes('page')) {
    return 'page'
  }
  if (surface.hasSpace && contexts.includes('space') && !contexts.includes('page')) {
    return 'space'
  }
  if (contexts.includes('generic')) {
    return 'generic'
  }
  return 'page'
}
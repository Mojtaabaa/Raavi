type Translate = (key: string, values?: Record<string, unknown>) => string
type HasKey = (key: string) => boolean

/** Maps stored workflow run result text to localized copy and optional errorHelp code. */
export function describeWorkflowRunMessage(
  raw: string,
  t: Translate,
  te: HasKey,
): { text: string; helpCode: string | null } {
  const trimmed = (raw ?? '').trim()
  if (!trimmed) return { text: '—', helpCode: null }

  const elseBranch = trimmed.startsWith('else: ')
  const body = elseBranch ? trimmed.slice(6).trim() : trimmed

  if (te(`workflows.reasons.${body}`)) {
    return { text: t(`workflows.reasons.${body}`), helpCode: `workflow.run.${body}` }
  }

  const parts = body.split('; ').map((p) => translateOutcome(p, t, te))
  const text = (elseBranch ? `${t('workflows.run.elseBranch')}: ` : '') + parts.join('; ')
  const helpCode = body.includes('webhook failed') ? 'workflow.run.webhook_failed' : null
  return { text, helpCode }
}

function translateOutcome(segment: string, t: Translate, te: HasKey): string {
  if (te(`workflows.run.outcomes.${segment}`)) return t(`workflows.run.outcomes.${segment}`)

  const labelAdded = segment.match(/^label '([^']+)' added$/)
  if (labelAdded) return t('workflows.run.outcomes.label_added', { name: labelAdded[1] })

  const labelPresent = segment.match(/^label '([^']+)' already present$/)
  if (labelPresent) return t('workflows.run.outcomes.label_present', { name: labelPresent[1] })

  const labelCap = segment.match(/^label '([^']+)' not added: page has 100 labels$/)
  if (labelCap) return t('workflows.run.outcomes.label_cap', { name: labelCap[1] })

  const webhookOk = segment.match(/^webhook delivered \((\d+)\)$/)
  if (webhookOk) return t('workflows.run.outcomes.webhook_ok', { status: webhookOk[1] })

  const webhookFail = segment.match(/^webhook failed: (.+)$/)
  if (webhookFail) return t('workflows.run.outcomes.webhook_fail', { detail: webhookFail[1] })

  if (segment === 'approval requested') return t('workflows.run.outcomes.approval_requested')
  if (segment === 'webhook skipped: unavailable') return t('workflows.run.outcomes.webhook_unavailable')
  if (segment === 'webhook not found') return t('workflows.run.outcomes.webhook_missing')
  if (segment === 'webhook disabled') return t('workflows.run.outcomes.webhook_disabled')
  if (segment === 'webhook wrong space') return t('workflows.run.outcomes.webhook_wrong_space')
  if (segment === 'webhook secret unreadable') return t('workflows.run.outcomes.webhook_secret')

  const fail = segment.match(/^([A-Za-z0-9.]+Exception): (.+)$/)
  if (fail) return t('workflows.run.outcomes.exception', { type: fail[1], detail: fail[2] })

  return segment
}
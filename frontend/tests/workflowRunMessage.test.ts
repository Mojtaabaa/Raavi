import { describe, expect, it } from 'vitest'
import { createRaaviI18n } from '@/core/i18n'
import { describeWorkflowRunMessage } from '@/modules/workflows/workflowRunMessage'

describe('workflowRunMessage', () => {
  const i18n = createRaaviI18n('en')
  const t = (key: string, values?: Record<string, unknown>) => i18n.global.t(key, values ?? {})
  const te = (key: string) => i18n.global.te(key)

  it('translates skip reasons and label outcomes', () => {
    expect(describeWorkflowRunMessage('conditions_not_met', t, te).text).toContain('Conditions not met')
    const added = describeWorkflowRunMessage("label 'needs-review' added", t, te)
    expect(added.text).toContain('needs-review')
    expect(added.helpCode).toBeNull()
  })

  it('flags webhook failures for help', () => {
    const r = describeWorkflowRunMessage('webhook failed: timeout', t, te)
    expect(r.helpCode).toBe('workflow.run.webhook_failed')
    expect(r.text).toContain('timeout')
  })
})
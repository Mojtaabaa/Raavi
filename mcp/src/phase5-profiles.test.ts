import { describe, it } from 'node:test'
import assert from 'node:assert/strict'
import { COMPOSITE_READ_TOOLS, toolsForProfile } from './profiles.js'

describe('Phase 5 composites', () => {
  it('GovernanceAgent and DeveloperAgent get expected composite tools', () => {
    const gov = toolsForProfile('GovernanceAgent')
    const dev = toolsForProfile('DeveloperAgent')
    assert.ok(gov.has('review_knowledge_quality'))
    assert.ok(gov.has('missing_knowledge_links'))
    assert.ok(gov.has('page_knowledge_quality'))
    assert.ok(gov.has('batch_review_due_knowledge_quality'))
    assert.ok(gov.has('doc_vs_jira_coverage'))
    assert.ok(dev.has('doc_vs_jira_coverage'))
    assert.ok(!dev.has('review_knowledge_quality'))
    for (const t of COMPOSITE_READ_TOOLS) {
      assert.ok(typeof t === 'string' && t.length > 0)
    }
  })
})
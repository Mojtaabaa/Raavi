import { describe, it } from 'node:test'
import assert from 'node:assert/strict'
import {
  GOVERNANCE_READ_TOOLS,
  GOVERNANCE_WRITE_TOOLS,
  INTEGRATION_READ_TOOLS,
  JIRA_WRITE_TOOLS,
  KNOWLEDGE_READ_TOOLS,
  AGENT_OPERATION_CORE,
  toolsForProfile,
} from './profiles.js'
import { PROMPT_HUB_TOOLS } from './prompts/tools.js'
import { EKOS_READ_TOOLS } from './ekos/tools.js'
import { INBOX_READ_TOOLS } from './inbox/tools.js'

describe('Phase 4 profiles', () => {
  it('GovernanceAgent includes governance and integration reads', () => {
    const s = toolsForProfile('GovernanceAgent')
    for (const t of GOVERNANCE_READ_TOOLS) assert.ok(s.has(t))
    for (const t of INTEGRATION_READ_TOOLS) assert.ok(s.has(t))
    for (const t of KNOWLEDGE_READ_TOOLS) assert.ok(s.has(t))
    for (const t of GOVERNANCE_WRITE_TOOLS) assert.ok(s.has(t))
    assert.ok(s.has('prepare_agent_operation'))
    assert.ok(!s.has('create_page'))
    assert.ok(s.has('review_knowledge_quality'))
    assert.equal(
      s.size,
      KNOWLEDGE_READ_TOOLS.length +
        GOVERNANCE_READ_TOOLS.length +
        INTEGRATION_READ_TOOLS.length +
        AGENT_OPERATION_CORE.length +
        GOVERNANCE_WRITE_TOOLS.length +
        5 +
        PROMPT_HUB_TOOLS.length +
        EKOS_READ_TOOLS.length +
        INBOX_READ_TOOLS.length +
        2,
    )
  })

  it('DeveloperAgent includes integration reads and Jira writes only (no maintenance admin)', () => {
    const s = toolsForProfile('DeveloperAgent')
    for (const t of INTEGRATION_READ_TOOLS) assert.ok(s.has(t))
    for (const t of JIRA_WRITE_TOOLS) assert.ok(s.has(t))
    assert.ok(s.has('prepare_agent_operation'))
    assert.ok(!s.has('get_knowledge_maintenance'))
    assert.ok(!s.has('create_knowledge_relation'))
    assert.ok(s.has('doc_vs_jira_coverage'))
    assert.equal(
      s.size,
      KNOWLEDGE_READ_TOOLS.length +
        INTEGRATION_READ_TOOLS.length +
        AGENT_OPERATION_CORE.length +
        JIRA_WRITE_TOOLS.length +
        1 +
        PROMPT_HUB_TOOLS.length +
        EKOS_READ_TOOLS.length +
        INBOX_READ_TOOLS.length +
        2,
    )
  })
})
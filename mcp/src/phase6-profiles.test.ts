import { describe, it } from 'node:test'
import assert from 'node:assert/strict'
import { ADMIN_READ_TOOLS, toolsForProfile } from './profiles.js'

describe('Phase 6 admin profile', () => {
  it('AdminAgent exposes admin read tools only among privileged composites', () => {
    const admin = toolsForProfile('AdminAgent')
    for (const t of ADMIN_READ_TOOLS) assert.ok(admin.has(t))
    assert.ok(!admin.has('review_knowledge_quality'))
    assert.ok(!admin.has('prepare_agent_operation'))
  })
})
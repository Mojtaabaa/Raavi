import { describe, it } from 'node:test'
import assert from 'node:assert/strict'
import {
  AGENT_OPERATION_CORE,
  CALENDAR_READ_TOOLS,
  CALENDAR_WRITE_TOOLS,
  INTEGRATION_READ_TOOLS,
  JIRA_WRITE_TOOLS,
  KNOWLEDGE_READ_TOOLS,
  TASK_JIRA_WRITE_TOOLS,
  TASK_READ_TOOLS,
  TASK_WRITE_TOOLS,
  toolsForProfile,
} from './profiles.js'

const PROJECT_MANAGER_COMPOSITE_COUNT = 2

describe('toolsForProfile', () => {
  it('KnowledgeReader includes all read tools', () => {
    const s = toolsForProfile('KnowledgeReader')
    for (const t of KNOWLEDGE_READ_TOOLS) assert.ok(s.has(t))
    assert.equal(s.size, KNOWLEDGE_READ_TOOLS.length)
  })

  it('ProjectManager has task, calendar, integration reads and task Jira writes', () => {
    const s = toolsForProfile('ProjectManager')
    for (const t of TASK_JIRA_WRITE_TOOLS) assert.ok(s.has(t))
    assert.ok(s.has('analyze_project_context'))
    assert.equal(
      s.size,
      TASK_READ_TOOLS.length +
        CALENDAR_READ_TOOLS.length +
        AGENT_OPERATION_CORE.length +
        TASK_WRITE_TOOLS.length +
        CALENDAR_WRITE_TOOLS.length +
        INTEGRATION_READ_TOOLS.length +
        TASK_JIRA_WRITE_TOOLS.length +
        PROJECT_MANAGER_COMPOSITE_COUNT,
    )
  })

  it('DeveloperAgent includes knowledge, integration reads, Jira writes and doc coverage composite', () => {
    const s = toolsForProfile('DeveloperAgent')
    assert.ok(s.has('doc_vs_jira_coverage'))
    assert.equal(
      s.size,
      KNOWLEDGE_READ_TOOLS.length + INTEGRATION_READ_TOOLS.length + AGENT_OPERATION_CORE.length + JIRA_WRITE_TOOLS.length + 1,
    )
  })
})
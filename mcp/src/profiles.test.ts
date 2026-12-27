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
import { PROMPT_HUB_TOOLS } from './prompts/tools.js'
import { EKOS_READ_TOOLS } from './ekos/tools.js'
import { INBOX_READ_TOOLS } from './inbox/tools.js'
import { PHASE_9_COMPOSITE_TOOLS } from './composite/phase9-tools.js'

const PROJECT_MANAGER_COMPOSITE_COUNT = 3
const PM_EKOS_EXTRA = 2

describe('toolsForProfile', () => {
  it('KnowledgeReader includes all read tools', () => {
    const s = toolsForProfile('KnowledgeReader')
    for (const t of KNOWLEDGE_READ_TOOLS) assert.ok(s.has(t))
    assert.equal(
      s.size,
      KNOWLEDGE_READ_TOOLS.length +
        PROMPT_HUB_TOOLS.length +
        EKOS_READ_TOOLS.length +
        INBOX_READ_TOOLS.length +
        PHASE_9_COMPOSITE_TOOLS.length,
    )
    assert.ok(s.has('list_prompts'))
    assert.ok(s.has('get_knowledge_graph'))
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
        PROJECT_MANAGER_COMPOSITE_COUNT +
        PROMPT_HUB_TOOLS.length +
        PM_EKOS_EXTRA +
        INBOX_READ_TOOLS.length,
    )
  })

  it('DeveloperAgent includes knowledge, integration reads, Jira writes and doc coverage composite', () => {
    const s = toolsForProfile('DeveloperAgent')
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
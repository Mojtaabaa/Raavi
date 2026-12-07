import { describe, it } from 'node:test'
import assert from 'node:assert/strict'
import { z } from 'zod'
import {
  AGENT_OPERATION_CORE,
  CALENDAR_READ_TOOLS,
  CALENDAR_WRITE_TOOLS,
  INTEGRATION_READ_TOOLS,
  TASK_JIRA_WRITE_TOOLS,
  TASK_READ_TOOLS,
  TASK_WRITE_TOOLS,
  toolsForProfile,
} from './profiles.js'
import { PROMPT_HUB_TOOLS } from './prompts/tools.js'
import { INBOX_READ_TOOLS } from './inbox/tools.js'

const isoDate = z.string().regex(/^\d{4}-\d{2}-\d{2}$/)

describe('Phase 3 profiles', () => {
  it('ProjectManager exposes task and calendar tools plus integration reads and task Jira writes', () => {
    const s = toolsForProfile('ProjectManager')
    for (const t of TASK_READ_TOOLS) assert.ok(s.has(t))
    for (const t of CALENDAR_READ_TOOLS) assert.ok(s.has(t))
    for (const t of TASK_JIRA_WRITE_TOOLS) assert.ok(s.has(t))
    assert.equal(
      s.size,
      TASK_READ_TOOLS.length +
        CALENDAR_READ_TOOLS.length +
        AGENT_OPERATION_CORE.length +
        TASK_WRITE_TOOLS.length +
        CALENDAR_WRITE_TOOLS.length +
        INTEGRATION_READ_TOOLS.length +
        TASK_JIRA_WRITE_TOOLS.length +
        2 +
        PROMPT_HUB_TOOLS.length +
        2 +
        INBOX_READ_TOOLS.length +
        1,
    )
    assert.ok(!s.has('search_pages'))
    assert.ok(!s.has('create_page'))
  })

  it('KnowledgeReader still has no task tools', () => {
    const s = toolsForProfile('KnowledgeReader')
    assert.ok(!s.has('search_tasks'))
    assert.ok(!s.has('get_calendar_events'))
  })
})

describe('scheduling assistant schema', () => {
  const schema = z.object({
    attendeeIds: z.array(z.string().uuid()).min(1),
    durationMinutes: z.number().int().min(5),
    windowFrom: isoDate,
    windowTo: isoDate,
  })

  it('accepts a valid payload', () => {
    const parsed = schema.safeParse({
      attendeeIds: ['33333333-3333-3333-3333-333333333333'],
      durationMinutes: 30,
      windowFrom: '2026-12-01',
      windowTo: '2026-12-07',
    })
    assert.ok(parsed.success)
  })
})
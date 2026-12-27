import { describe, it } from 'node:test'
import assert from 'node:assert/strict'
import { z } from 'zod'
import { toolsForProfile } from './profiles.js'

const updateSchema = {
  pageId: z.string().uuid(),
  title: z.string().min(1).max(500),
  body: z.record(z.unknown()),
  changeSummary: z.string().max(500).optional(),
}

describe('agent operations MCP', () => {
  it('KnowledgeEditor profile includes write agent tools', () => {
    const tools = toolsForProfile('KnowledgeEditor')
    assert.ok(tools.has('update_page'))
    assert.ok(tools.has('create_page'))
    assert.ok(tools.has('move_page'))
    assert.ok(tools.has('add_page_label'))
    assert.ok(tools.has('set_page_custom_fields'))
    assert.ok(tools.has('add_page_comment'))
    assert.ok(tools.has('append_to_page'))
    assert.ok(tools.has('publish_page'))
    assert.ok(tools.has('set_page_restrictions'))
  })

  it('update_page input schema accepts a valid payload', () => {
    const parsed = z.object(updateSchema).safeParse({
      pageId: '33333333-3333-3333-3333-333333333333',
      title: 'New title',
      body: { schema: 'raavi.doc', schemaVersion: 2, doc: { type: 'doc', content: [] } },
    })
    assert.ok(parsed.success)
  })

  it('update_page input schema rejects missing body', () => {
    const parsed = z.object(updateSchema).safeParse({
      pageId: '33333333-3333-3333-3333-333333333333',
      title: 'New title',
    })
    assert.ok(!parsed.success)
  })
})
import { describe, it } from 'node:test'
import assert from 'node:assert/strict'
import { assertValidPageId, assertValidSpaceKey, normalizeSpaceKey } from './resources/uri-validation.js'

describe('uri-validation', () => {
  it('normalizes space keys', () => {
    assert.equal(normalizeSpaceKey(' demo '), 'DEMO')
  })

  it('accepts valid space keys', () => {
    assert.equal(assertValidSpaceKey('DEMO'), 'DEMO')
    assert.equal(assertValidSpaceKey('ab'), 'AB')
  })

  it('rejects invalid space keys', () => {
    assert.throws(() => assertValidSpaceKey(''), /Invalid space key/)
    assert.throws(() => assertValidSpaceKey('1BAD'), /Invalid space key/)
    assert.throws(() => assertValidSpaceKey('has/slash'), /Invalid space key/)
  })

  it('accepts valid page ids', () => {
    const id = '33333333-3333-3333-3333-333333333333'
    assert.equal(assertValidPageId(id), id)
  })

  it('rejects malformed page ids', () => {
    assert.throws(() => assertValidPageId('not-a-uuid'), /Invalid page id/)
    assert.throws(() => assertValidPageId(''), /Invalid page id/)
  })
})
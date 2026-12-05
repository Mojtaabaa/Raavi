import { describe, it } from 'node:test'
import assert from 'node:assert/strict'
import { formatComposite } from './safe-parts.js'

describe('composite safe-parts', () => {
  it('formatComposite merges data and collects errors', () => {
    const { parts, partialErrors } = formatComposite({
      a: { label: 'a', data: { x: 1 } },
      b: { label: 'b', error: '[ACCESS_DENIED] nope' },
    })
    assert.deepEqual(parts, { a: { x: 1 } })
    assert.equal(partialErrors.length, 1)
    assert.equal(partialErrors[0]?.part, 'b')
  })
})
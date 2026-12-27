import { describe, expect, it } from 'vitest'
import {
  estimateLabelHalfWidth,
  placeEdgeLabel,
  placeNodeLabel,
  truncateGraphLabel,
} from '@/modules/wiki/graph/knowledgeGraphLabel'
import { layoutKnowledgeGraph } from '@/modules/wiki/graph/layoutKnowledgeGraph'

describe('knowledgeGraphLabel', () => {
  it('truncates long titles', () => {
    const long = 'TMS-493: بهم ریختگی جزئی در صفحه مدیریت اجزا'
    expect(truncateGraphLabel(long, 20).length).toBeLessThanOrEqual(20)
    expect(truncateGraphLabel('short').length).toBe(5)
  })

  it('places edge labels only on longer edges', () => {
    expect(placeEdgeLabel(0, 0, 40, 0)).toBeNull()
    expect(placeEdgeLabel(0, 0, 200, 0)).not.toBeNull()
  })

  it('offsets node labels away from centre', () => {
    const top = placeNodeLabel(450, 100, 450, 260, 10, false)
    expect(top.y).toBeLessThan(100)
  })
})

describe('layoutKnowledgeGraph', () => {
  it('separates nodes with label-aware padding', () => {
    const keys = ['a', 'b', 'c', 'd', 'e']
    const widths = new Map(keys.map((k) => [k, estimateLabelHalfWidth(`Issue ${k} title`)]))
    const pos = layoutKnowledgeGraph(
      keys,
      [
        { sourceNodeKey: 'a', targetNodeKey: 'b' },
        { sourceNodeKey: 'a', targetNodeKey: 'c' },
        { sourceNodeKey: 'a', targetNodeKey: 'd' },
        { sourceNodeKey: 'a', targetNodeKey: 'e' },
      ],
      'a',
      900,
      520,
      widths,
    )
    const a = pos.get('a')!
    for (const k of ['b', 'c', 'd', 'e']) {
      const p = pos.get(k)!
      expect(Math.hypot(p.x - a.x, p.y - a.y)).toBeGreaterThan(90)
    }
  })
})
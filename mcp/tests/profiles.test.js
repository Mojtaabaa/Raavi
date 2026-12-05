import { describe, it } from 'node:test';
import assert from 'node:assert/strict';
import { KNOWLEDGE_READ_TOOLS, toolsForProfile } from '../src/profiles.js';
describe('toolsForProfile', () => {
    it('KnowledgeReader includes all read tools', () => {
        const s = toolsForProfile('KnowledgeReader');
        for (const t of KNOWLEDGE_READ_TOOLS)
            assert.ok(s.has(t));
    });
    it('ProjectManager has no Phase 1 tools', () => {
        const s = toolsForProfile('ProjectManager');
        assert.equal(s.size, 0);
    });
});

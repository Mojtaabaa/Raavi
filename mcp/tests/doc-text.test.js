import { describe, it } from 'node:test';
import assert from 'node:assert/strict';
import { extractDocPlainText } from '../src/doc-text.js';
describe('extractDocPlainText', () => {
    it('extracts text nodes', () => {
        const body = {
            schema: 'raavi.doc',
            doc: {
                type: 'doc',
                content: [{ type: 'paragraph', content: [{ type: 'text', text: 'سلام' }] }],
            },
        };
        assert.equal(extractDocPlainText(body, 1000), 'سلام');
    });
});

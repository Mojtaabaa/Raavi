import { describe, it, before, after } from 'node:test'
import assert from 'node:assert/strict'
import http from 'node:http'
import { join } from 'node:path'
import { fileURLToPath } from 'node:url'
import { Client } from '@modelcontextprotocol/sdk/client/index.js'
import { StdioClientTransport } from '@modelcontextprotocol/sdk/client/stdio.js'

const mcpRoot = join(fileURLToPath(new URL('.', import.meta.url)), '..')

const VALID_PAT = 'mcp-test-valid-pat'
const EXPIRED_PAT = 'mcp-test-expired-pat'
const REVOKED_PAT = 'mcp-test-revoked-pat'
const PUBLIC_SPACE = 'DEMO'
const PRIVATE_SPACE = 'NOVIEW'
const SAMPLE_PAGE = '33333333-3333-3333-3333-333333333333'
const PRIVATE_PAGE = '11111111-1111-1111-1111-111111111111'
const CROSS_TENANT_PAGE = '22222222-2222-2222-2222-222222222222'

let baseUrl = ''
let mockServer: http.Server

function startMockRaavi(): Promise<void> {
  const revoked = new Set([REVOKED_PAT])
  const expired = new Set([EXPIRED_PAT])

  mockServer = http.createServer((req, res) => {
    const auth = req.headers.authorization ?? ''
    const token = auth.startsWith('Bearer ') ? auth.slice(7).trim() : ''
    if (!token) {
      res.writeHead(401, { 'Content-Type': 'application/json' })
      res.end(JSON.stringify({ code: 'auth.required' }))
      return
    }
    if (revoked.has(token) || expired.has(token) || token !== VALID_PAT) {
      res.writeHead(401, { 'Content-Type': 'application/json' })
      res.end(JSON.stringify({ code: 'auth.invalid', title: 'Invalid or expired token.' }))
      return
    }

    const url = new URL(req.url ?? '/', 'http://127.0.0.1')
    const p = url.pathname

    if (p.match(/\/api\/v1\/content\/[^/]+$/) && req.method === 'GET') {
      const id = p.split('/').pop()
      if (id === PRIVATE_PAGE || id === CROSS_TENANT_PAGE) {
        res.writeHead(404, { 'Content-Type': 'application/json' })
        res.end(JSON.stringify({ code: 'content.not_found' }))
        return
      }
      if (id === SAMPLE_PAGE) {
        res.writeHead(200, { 'Content-Type': 'application/json' })
        res.end(
          JSON.stringify({
            id: SAMPLE_PAGE,
            title: 'Sample',
            spaceKey: PUBLIC_SPACE,
            body: { schema: 'raavi.doc', schemaVersion: 2, doc: { type: 'doc', content: [{ type: 'paragraph', content: [{ type: 'text', text: 'hello' }] }] } },
          }),
        )
        return
      }
    }

    if (p === `/api/v1/spaces/${PRIVATE_SPACE}`) {
      res.writeHead(404, { 'Content-Type': 'application/json' })
      res.end(JSON.stringify({ code: 'space.not_found' }))
      return
    }

    if (p === `/api/v1/spaces/${PUBLIC_SPACE}`) {
      res.writeHead(200, { 'Content-Type': 'application/json' })
      res.end(JSON.stringify({ key: PUBLIC_SPACE, name: 'Demo' }))
      return
    }

    res.writeHead(404, { 'Content-Type': 'application/json' })
    res.end(JSON.stringify({ code: 'not_found' }))
  })

  return new Promise((resolve) => {
    mockServer.listen(0, '127.0.0.1', () => {
      const addr = mockServer.address()
      const port = typeof addr === 'object' && addr ? addr.port : 0
      baseUrl = `http://127.0.0.1:${port}`
      resolve()
    })
  })
}

async function stdioClient(extra: Record<string, string>): Promise<{ client: Client; transport: StdioClientTransport }> {
  const transport = new StdioClientTransport({
    command: 'node',
    args: [join(mcpRoot, 'dist/stdio.js')],
    env: { ...process.env, RAAVI_BASE_URL: baseUrl, ...extra },
    stderr: 'pipe',
  })
  const client = new Client({ name: 'mcp-integration-test', version: '1.0.0' })
  await client.connect(transport)
  return { client, transport }
}

async function readResourceFails(client: Client, uri: string): Promise<string> {
  try {
    await client.readResource({ uri })
    return ''
  } catch (e) {
    return e instanceof Error ? e.message : String(e)
  }
}

describe('MCP protocol (mock Raavi)', { timeout: 60_000 }, () => {
  before(async () => {
    await startMockRaavi()
  })

  after(() => {
    mockServer.close()
  })

  it('lists zero static resources and two templates', async () => {
    const { client, transport } = await stdioClient({ RAAVI_PAT: VALID_PAT })
    try {
      const resources = await client.listResources()
      assert.equal(resources.resources?.length ?? 0, 0)
      const templates = await client.listResourceTemplates()
      assert.equal(templates.resourceTemplates?.length ?? 0, 2)
      const uris = templates.resourceTemplates?.map((t) => t.uriTemplate) ?? []
      assert.ok(uris.includes('raavi://spaces/{spaceKey}'))
      assert.ok(uris.includes('raavi://pages/{pageId}/text'))
    } finally {
      await client.close()
      await transport.close()
    }
  })

  it('reads a valid space resource', async () => {
    const { client, transport } = await stdioClient({ RAAVI_PAT: VALID_PAT })
    try {
      const read = await client.readResource({ uri: `raavi://spaces/${PUBLIC_SPACE}` })
      const c0 = read.contents?.[0]
      const body = c0 && 'text' in c0 ? c0.text : ''
      assert.ok(body.includes(PUBLIC_SPACE))
    } finally {
      await client.close()
      await transport.close()
    }
  })

  it('rejects invalid and inaccessible resources', async () => {
    const { client, transport } = await stdioClient({ RAAVI_PAT: VALID_PAT })
    try {
      const badKey = await readResourceFails(client, 'raavi://spaces/1INVALID')
      assert.ok(badKey.length > 0)
      const privateSpace = await readResourceFails(client, `raavi://spaces/${PRIVATE_SPACE}`)
      assert.ok(privateSpace.length > 0)
      const privatePage = await readResourceFails(client, `raavi://pages/${PRIVATE_PAGE}/text`)
      assert.ok(privatePage.length > 0)
      const cross = await readResourceFails(client, `raavi://pages/${CROSS_TENANT_PAGE}/text`)
      assert.ok(cross.length > 0)
      const malformed = await readResourceFails(client, 'raavi://pages/not-uuid/text')
      assert.ok(malformed.length > 0)
    } finally {
      await client.close()
      await transport.close()
    }
  })

  it('ProjectManager profile lists task/calendar tools only', async () => {
    const { client, transport } = await stdioClient({
      RAAVI_PAT: VALID_PAT,
      RAAVI_MCP_PROFILE: 'ProjectManager',
    })
    try {
      const tools = await client.listTools()
      const count = tools.tools?.length ?? 0
      assert.equal(count, 41)
      const names = new Set((tools.tools ?? []).map((t) => t.name))
      assert.ok(names.has('search_tasks'))
      assert.ok(names.has('create_jira_issue_for_task'))
      assert.ok(!names.has('get_page'))
      const out = await client.callTool({ name: 'get_page', arguments: { pageId: SAMPLE_PAGE } })
      assert.equal(out.isError, true)
    } finally {
      await client.close()
      await transport.close()
    }
  })

  it('rejects unknown tools and PAT failures', async () => {
    const { client, transport } = await stdioClient({ RAAVI_PAT: VALID_PAT })
    try {
      const ghost = await client.callTool({ name: 'nonexistent_tool', arguments: {} })
      assert.equal(ghost.isError, true)
    } finally {
      await client.close()
      await transport.close()
    }

    for (const pat of [EXPIRED_PAT, REVOKED_PAT]) {
      const { client, transport } = await stdioClient({ RAAVI_PAT: pat })
      try {
        const out = await client.callTool({ name: 'get_space_info', arguments: { spaceKey: PUBLIC_SPACE } })
        assert.equal(out.isError, true)
      } finally {
        await client.close()
        await transport.close()
      }
    }
  })

  it('exposes list_prompts tool on KnowledgeReader', async () => {
    const { client, transport } = await stdioClient({ RAAVI_PAT: VALID_PAT })
    try {
      const tools = await client.listTools()
      const names = new Set((tools.tools ?? []).map((t) => t.name))
      assert.ok(names.has('list_prompts'))
      assert.ok(names.has('get_page_custom_fields'))
    } finally {
      await client.close()
      await transport.close()
    }
  })
})
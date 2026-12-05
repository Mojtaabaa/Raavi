import { ResourceTemplate } from '@modelcontextprotocol/sdk/server/mcp.js'
import { ErrorCode, McpError } from '@modelcontextprotocol/sdk/types.js'
import type { McpServer } from '@modelcontextprotocol/sdk/server/mcp.js'
import type { McpConfig } from '../config.js'
import { extractDocPlainText } from '../doc-text.js'
import { RaaviMcpError } from '../errors.js'
import { RaaviClient } from '../raavi-client.js'
import { assertValidPageId, assertValidSpaceKey } from './uri-validation.js'

function rethrowResourceReadError(err: unknown): never {
  if (err instanceof RaaviMcpError) {
    if (
      err.category === 'RESOURCE_NOT_FOUND' ||
      err.category === 'ACCESS_DENIED' ||
      err.category === 'AUTHENTICATION_REQUIRED'
    ) {
      throw new McpError(ErrorCode.InvalidParams, 'Resource not found')
    }
    throw new McpError(ErrorCode.InvalidParams, err.message)
  }
  if (err instanceof Error) {
    throw new McpError(ErrorCode.InvalidParams, err.message)
  }
  throw new McpError(ErrorCode.InvalidParams, 'Resource read failed')
}

export function registerKnowledgeResources(server: McpServer, client: RaaviClient, config: McpConfig): void {
  server.registerResource(
    'space',
    new ResourceTemplate('raavi://spaces/{spaceKey}', { list: undefined }),
    {
      mimeType: 'application/json',
      description: 'Space metadata (requires view access).',
    },
    async (uri, variables) => {
      try {
        const spaceKey = assertValidSpaceKey(String(variables.spaceKey ?? ''))
        const data = await client.request<unknown>('GET', `/api/v1/spaces/${encodeURIComponent(spaceKey)}`)
        return { contents: [{ uri: uri.href, mimeType: 'application/json', text: JSON.stringify(data) }] }
      } catch (e) {
        rethrowResourceReadError(e)
      }
    },
  )

  server.registerResource(
    'page-text',
    new ResourceTemplate('raavi://pages/{pageId}/text', { list: undefined }),
    {
      mimeType: 'text/plain',
      description: 'Plain text extraction from page body.',
    },
    async (uri, variables) => {
      try {
        const pageId = assertValidPageId(String(variables.pageId ?? ''))
        const page = await client.request<Record<string, unknown>>('GET', `/api/v1/content/${pageId}`)
        const text = extractDocPlainText(page.body, config.maxPageTextChars)
        return { contents: [{ uri: uri.href, mimeType: 'text/plain', text }] }
      } catch (e) {
        rethrowResourceReadError(e)
      }
    },
  )
}
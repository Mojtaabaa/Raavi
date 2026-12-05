export type McpProfile =
  | 'KnowledgeReader'
  | 'KnowledgeEditor'
  | 'ProjectManager'
  | 'DeveloperAgent'
  | 'GovernanceAgent'
  | 'AdminAgent'

export interface McpConfig {
  baseUrl: string
  pat: string
  profile: McpProfile
  clientId: string
  correlationPrefix: string
  httpPort: number
  maxSearchResults: number
  maxPageTextChars: number
}

function trimUrl(url: string): string {
  return url.replace(/\/+$/, '')
}

export function loadConfig(env: NodeJS.ProcessEnv = process.env): McpConfig {
  const baseUrl = trimUrl(env.RAAVI_BASE_URL?.trim() ?? '')
  const pat = env.RAAVI_PAT?.trim() ?? ''
  const profile = (env.RAAVI_MCP_PROFILE?.trim() || 'KnowledgeReader') as McpProfile
  return {
    baseUrl,
    pat,
    profile,
    clientId: env.RAAVI_MCP_CLIENT_ID?.trim() || 'raavi-mcp',
    correlationPrefix: env.RAAVI_MCP_CORRELATION_PREFIX?.trim() || 'mcp',
    httpPort: Number(env.RAAVI_MCP_HTTP_PORT ?? '7823'),
    maxSearchResults: Math.min(Number(env.RAAVI_MCP_MAX_SEARCH ?? '25') || 25, 50),
    maxPageTextChars: Math.min(Number(env.RAAVI_MCP_MAX_PAGE_CHARS ?? '32000') || 32000, 100_000),
  }
}

export function assertConfigReady(config: McpConfig, options?: { requirePat?: boolean }): void {
  if (!config.baseUrl) throw new Error('RAAVI_BASE_URL is required')
  const requirePat = options?.requirePat !== false
  if (requirePat && !config.pat) throw new Error('RAAVI_PAT is required')
}
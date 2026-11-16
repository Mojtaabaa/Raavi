# Jira Cloud REST (spike)

Raavi connectors auto-select **REST API v2** (Jira Server / Data Center) or **v3** (Jira Cloud, including `*.atlassian.net`) per connector. Detection uses `serverInfo` when reachable; otherwise the hostname heuristic applies.

- Page/task issue create uses **ADF** for descriptions on v3.
- Create metadata, search, remote links, and issue read use the same resolved API prefix.
- DC behaviour is unchanged (v2, plain-text description).

Manual QA against a customer instance: see `docs/operations/JIRA_INSTANCE_QA.md`.
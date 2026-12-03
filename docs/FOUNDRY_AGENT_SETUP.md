# Microsoft Foundry Agent & MCP Server Setup Guide

## 1. Local & Cloud Endpoints Exposed by `BloodBankConnect.McpServer` (`:5204`)
- **MCP JSON-RPC 2.0 Endpoint:** `POST http://localhost:5204/mcp` (`initialize`, `tools/list`, `tools/call`)
- **REST Tool Endpoints (Also Routed at Gateway `http://localhost:5200/gateway/mcp/...`):**
  1. `GET /api/mcp/tools/eligible-donors?bloodGroup=O-&city=Chennai` *(finds eligible donors of a blood group within a city)*
  2. `GET /api/mcp/tools/blood-stock?bloodGroup=O-` *(blood stock summary)*
  3. `POST /api/mcp/tools/rag-search` *(grounded RAG over policies, manuals, FAQs)*
  4. `POST /api/mcp/tools/create-request` *(confirmation-gated request creation)*
- **Agent Orchestrator Endpoint:** `POST http://localhost:5204/api/agent/run` (`http://localhost:5200/gateway/agent/run`)

## 2. Connecting to Microsoft Foundry (`ai.azure.com`)
1. Deploy a model (e.g., `gpt-4o-mini`) in your **Microsoft Foundry** project.
2. Configure `Foundry:Endpoint`, `Foundry:Deployment`, and `Foundry:ApiKey` (or Managed Identity) in `BloodBankConnect.McpServer` / Azure Key Vault.
3. In **Microsoft Foundry → Agents → Tools → Add MCP Tool** (or OpenAPI Tool), register:
   - **MCP Server URL:** `https://<deployed-mcp-server>/mcp` (or `https://<apim-gateway>/gateway/mcp/...` OpenAPI spec).
4. Test the end-to-end prompt:
   > *"Find eligible O- donors in Chennai and check current O- blood stock."*
   The Foundry Agent invokes `find_eligible_donors` and `get_blood_stock_summary` via MCP and returns the verified donor list and stock status.

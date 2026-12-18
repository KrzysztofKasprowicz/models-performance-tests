# AzureOpenAiBenchmark

Parallel benchmark that compares **TTFT** (time-to-first-token) and **total
response time** of the same Azure OpenAI deployments hosted in different
Azure AI Foundry resources (regions). A custom runner is used instead of
BenchmarkDotNet because BDN does not support intra-benchmark parallelism nor
capturing two timing metrics per call.

## Test plan

Matrix (`BenchmarkConfig`): regions × deployments × reasoning effort × scenario.

- Regions: every `AzureFoundry:Regions:<region>` user secret (see below).
- Deployments: `gpt-6-luna`, `gpt-6.1-terra` (DataZoneStandard) and
  `gpt-6-luna-global`, `gpt-6.1-terra-global` (GlobalStandard) — the same
  deployment names must exist in every region.
- Reasoning effort: `none`, `low`, `medium`.
- Scenarios: single-turn (12 iterations × 2 parallel calls) and multi-turn
  (8 iterations × 1 conversation × 3 turns).
- 1 warm-up call per cell; all cells (both regions) run concurrently.

Each region is called through its own endpoint
`https://<resource>.services.ai.azure.com/` with `AzureCliCredential`.

Current deployments (2000 units = 2M TPM each, both SKUs in both regions):

| Region | Foundry resource               | Location       |
|--------|--------------------------------|----------------|
| `swe`  | `dev-qia-aila-foundry-swe-ai`  | swedencentral  |
| `weu`  | `dev-qia-aila-foundry-weu-ai`  | westeurope     |

Note: DataZoneStandard processes requests anywhere in the EU data zone and
GlobalStandard anywhere worldwide — not necessarily in the resource's region. The region difference therefore mostly
reflects the network path and routing to the resource endpoint.

## Metrics

Per call: TTFT, total time, response length. Per cell: Min / Avg / P50 / P75 /
P95 / Max. The region comparison table shows P50 TTFT and total time per
region, plus the delta against the first region.

## Output

Console results plus a PDF report in `output/benchmark-YYYYMMDD-HHmmss.pdf`
(repository root, git-ignored).

## 1. Authorization (Azure CLI)

```bash
az login
az account set --subscription "<SUBSCRIPTION-NAME-OR-ID>"
```

The identity needs **Foundry User** or **Cognitive Services User** on each
Foundry resource (or an ancestor scope).

## 2. Configuration (user secrets)

One secret per region: key = region label, value = Foundry resource name.

```bash
cd AzureOpenAiBenchmark

dotnet user-secrets set "AzureFoundry:Regions:swe" "dev-qia-aila-foundry-swe-ai"
dotnet user-secrets set "AzureFoundry:Regions:weu" "dev-qia-aila-foundry-weu-ai"
```

The first region (alphabetical by label) is the baseline for deltas.

## 3. Run

```bash
dotnet run -c Release
```

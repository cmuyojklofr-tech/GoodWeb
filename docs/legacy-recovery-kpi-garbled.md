# Recovery KPI Report

- GeneratedAtUtc: 2026-02-18T19:09:23.5231756Z
- InputFile: C:\Users\user\AppData\Local\GoodWeb\logs\events.jsonl
- TotalParsedEvents: 36749
- ParseErrorCount: 0
- ProcessEventCount: 126
- ResourceSampleCount: 33722

## MTTR
- OperationCount: 0
- MTTR Avg/Max/P95 (sec): 0 / 0 / 0

## Success and Suppression
- SuccessRate(%): 0
- SuppressionRate(%): 0

## Flapping and Jitter
- FlappingRate(% of sites with process failures): 100
- OverallResourceJitterIndex: 0.0441

## Top Environment Jitter
- `site:c9a1a8e7-ebce-4d59-8602-f1e5ec6754ec` | samples=2 | wsAvg=135MB | meanAbsDelta=50MB | jitterIndex=0.3704
- `site:8079db87-c0dd-4bef-81eb-e3013ef80978` | samples=2 | wsAvg=138MB | meanAbsDelta=12MB | jitterIndex=0.087
- `site:ac33e99a-7cc0-4cfa-a456-fcd1caaafd2e` | samples=3 | wsAvg=136.33MB | meanAbsDelta=10MB | jitterIndex=0.0733
- `site:4ccb448e-9fe7-408c-9f1c-325132dbce99` | samples=6 | wsAvg=158.83MB | meanAbsDelta=7MB | jitterIndex=0.0441
- `site:a75b014e-f38a-40cc-bfee-1e97e2c95652` | samples=4 | wsAvg=126.25MB | meanAbsDelta=5.33MB | jitterIndex=0.0422
- `site:4faa0ff3-796e-43a3-b759-e898ff158cc3` | samples=11 | wsAvg=160.45MB | meanAbsDelta=5.3MB | jitterIndex=0.033
- `site:a17ade5e-f8f0-469b-940d-ebf03c6c422d` | samples=7 | wsAvg=146.71MB | meanAbsDelta=4.17MB | jitterIndex=0.0284
- `site:47e1301a-c8a6-4f20-840b-8e05915e5f8f` | samples=10 | wsAvg=130.6MB | meanAbsDelta=2.89MB | jitterIndex=0.0221

## Notes
- MTTR is computed from operationId-linked intent->committed transitions.
- Flapping is defined as >=3 ProcessEvent records within 120 seconds for a site.
- Resource jitter index is mean absolute WS delta divided by environment average WS.

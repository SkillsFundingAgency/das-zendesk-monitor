# Zendesk Monitor – Environments

How the deployed environments are set up, and how to troubleshoot calls to the middleware. For how the monitor works and how to run it locally, see the [Developer Guide](DEVELOPER-GUIDE.md).
## Which environment to test in

**PP is the only fully working test environment** (December 2026).

| | PP |
|---|---|
| Zendesk | Pre-production Zendesk (`esfa-preprod.zendesk.com`) – set by `ZendeskUrl` in the variable group |
| Middleware | Pre-production middleware (APIM `helpdesk-events` API) – set by `MiddlewareUrl` |
| ServiceNow | Escalations from PP have been arriving in `dfetest.service-now.com` (December 2026). The **middleware** decides which ServiceNow instance to use, not the monitor – if PP tickets don't appear there, check with the middleware team. |
| PCRM | Hand-offs go to PP PCRM, also decided by the middleware. |

Tickets escalated in the PP Zendesk (`esfa-preprod.zendesk.com`) should appear in `dfetest.service-now.com`. When the escalation has gone through, the ServiceNow incident number is written back to the Zendesk ticket. If there's no incident number after a few minutes, check the ticket's tags (stuck on `sending_…` means the send failed) and the monitor's logs (see [Troubleshooting middleware calls](#troubleshooting-middleware-calls)).

There's a pipeline stage for TEST, but at the time of writing no working middleware is available there. Use TEST only to check that a build deploys and starts.
## Where to find the settings

The URLs, accounts and credentials for each environment are in its Azure DevOps **variable group** (Pipelines → Library). They aren't documented here because this repo is public.

| TEST | PP | PROD |
|---|---|---|
| `TEST das-zendesk-monitor` | `PREPROD das-zendesk-monitor` | `PROD das-zendesk-monitor` |

The middleware needs **all three** of these to accept a request:

- `MiddlewareUrl`: the API address. It has changed before, so check it's current with the middleware team.
- `MiddlewareSubscriptionKey`: the APIM subscription key.
- `MiddlewareApiBasicAuth`: base64 of `username:password`.

A wrong or missing key or password gives **401**.

## When keys change

Keys and passwords are issued and rotated by the middleware/APIM team. When they change, update the environment's **variable group** and redeploy. Updating only the config table is undone by the next deploy. Never share logs or screenshots without masking credentials.

## Zendesk triggers

The Zendesk triggers that call the monitor must exclude the monitor's own Zendesk account (see the Developer Guide, section 6). If that account changes, update the triggers.

| | PP | PROD |
|---|---|---|
| Triggers exclude the monitor's actual account | ✅ Updated Nov 2026 | ❌ Not yet (December 2026) |
| Solved trigger fires on "changes to Solved" (not "is Solved") | ✅ Updated Nov 2026 | ❌ Not yet |

Until PROD is updated, solved tickets there can be re-sent repeatedly, and closed tickets can be left with a monitor tag. From the .NET 10 release the monitor skips closed tickets, which stops the errors, but the trigger change is still needed to stop the repeat sends. Update this table when PROD is changed.

## Firewall

Requests to the middleware go through a web application firewall. Normal escalation text can occasionally be blocked, giving **403**; the ticket stays on `sending_…` and is retried every 30 minutes. The rules are set per environment by the middleware team. If sends are blocked, give them the ticket number and the time of the failed call from App Insights.

## Troubleshooting middleware calls

Which endpoint an environment is calling, and what comes back (App Insights for the monitor's Function App in that environment; failed calls only):

```kusto
union traces, exceptions
| where timestamp > ago(1d)
| extend text = coalesce(outerMessage, innermostMessage, message, "")
| where text has "status code does not indicate success"
| extend endpoint = extract(@"(https://[^?""]+)", 1, text), code = extract(@"success: (\d{3})", 1, text)
| summarize count() by endpoint, code
```

| Code | Likely cause |
|---|---|
| 401 | Subscription key or password wrong (rotated, or the variable group not updated) |
| 403 on some sends | Firewall blocking content |
| 403 on every send | Wrong endpoint, or not set up for the monitor |
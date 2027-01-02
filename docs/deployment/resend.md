# Resend Email Integration

Transactional email is sent through the **Resend HTTP API** (replacing SMTP). Bounces and
complaints arrive via **Resend webhooks** (replacing the old IMAP bounce poller).

Both environments send from the **root domain `qalam.net.sa`** (one verified Resend domain, one set
of DNS records). Staging and production are isolated by a **separate staging API key**, the
**staging recipient allowlist**, and a **`[STAGING]` subject tag** — not by a separate domain.
Each environment has its own webhook endpoint + signing secret.

---

## 1. Architecture

```
App code → IEmailService.SendEmailAsync(to, subject, body, EmailKind)
  → RabbitMQ email-queue
    → Qalam.MessagingApi EmailConsumerService
      → ResendEmailClient  →  POST https://api.resend.com/emails
                               (From = <kind>@<domain>, Idempotency-Key = MessageId,
                                header X-Qalam-Message-Id = MessageId, tags: kind + env)

Resend  →  POST /Api/V1/Webhooks/Resend  (public, on Qalam.Api)
  → ResendWebhookService: verify Svix signature (raw body), dedupe on svix-id,
    record EmailDeliveryEvent, and on bounce/complaint → EmailSuppressionService
```

`EmailKind` → sender prefix: `Otp→otp@`, `Notification→notifications@`, `Reminder→reminders@`,
`Billing→billing@`, `NoReply→noreply@` (configurable in `ResendSettings`).

---

## 2. Environment configuration

Set these in `.env.staging` / `.env.prod` (secrets never committed). Consumed by compose
(`ResendSettings__*`). See `.env.example`.

| Variable | Staging | Production |
|---|---|---|
| `RESEND_API_KEY` | staging key (`re_...`) | prod key (`re_...`) |
| `RESEND_WEBHOOK_SECRET` | staging `whsec_...` | prod `whsec_...` |
| `RESEND_SENDING_DOMAIN` | `qalam.net.sa` | `qalam.net.sa` |
| `RESEND_FROM_NAME` | `Qalam` | `Qalam` |
| `RESEND_REPLY_TO` | *(blank)* | `info@qalam.net.sa` |
| `RESEND_SUBJECT_TAG` | `[STAGING]` | *(blank)* |
| `RESEND_RESTRICT_RECIPIENTS` | `true` | `false` |
| `RESEND_ALLOWED_RECIPIENTS` | CSV of approved testers | *(blank)* |

The API key is used by `Qalam.MessagingApi` (sender); the webhook secret by `Qalam.Api` (receiver).
Both bind the `ResendSettings` config section.

---

## 3. DNS records (root domain — add once, serves both envs)

Add the domain **`qalam.net.sa`** in Resend and add the records it generates to the `qalam.net.sa`
DNS zone. Resend's current setup is **CNAME-based**, so there is **no change to the existing root SPF
TXT or MX** — the CNAMEs delegate DKIM + return-path to Resend's managed subdomains, and DMARC passes
via DKIM alignment on `qalam.net.sa`. The existing `info@qalam.net.sa` mailbox is untouched.

The three records (copy the **full** Content from the Resend dashboard — values are account-specific):

| Type | Name (relative to qalam.net.sa) | Content |
|---|---|---|
| TXT | `resend._domainkey` | `p=MIG…QAB` (full DKIM public key) |
| CNAME | `rsend` | `rsend-<region>.….mta.net` |
| CNAME | `send` | `send.for….mta.net` |

- Leave Resend's **"Enable receiving"** toggle **off** (send-only; no inbound).
- **Cloudflare:** set the two CNAMEs to **DNS only** (not proxied/orange-cloud).
- Enter `Name` values relative to the zone (`resend._domainkey`, `rsend`, `send`); don't double the domain.

Click **"I've added the records"** → **Verify** in Resend; wait for all three to go green before sending.

---

## 4. Webhook endpoint

- URL (staging): `https://api-staging.qalam.net.sa/Api/V1/Webhooks/Resend`
- URL (prod): `https://api.qalam.net.sa/Api/V1/Webhooks/Resend`
- In Resend → Webhooks, add the endpoint, subscribe to `email.delivered`, `email.bounced`,
  `email.complained`, `email.delivery_delayed`, and copy the signing secret into
  `RESEND_WEBHOOK_SECRET` for that environment.
- Signature is verified over the **raw body** (Svix: `svix-id`/`svix-timestamp`/`svix-signature`);
  replays outside 5 minutes and duplicate `svix-id` are rejected/ignored.

---

## 5. Rollout & validation checklist

**Staging first:**
1. Add the `qalam.net.sa` domain in Resend and add its 3 CNAME/TXT records (§3), then Verify. One domain serves both envs; verification is independent of the code cutover.
2. Set `ResendSettings`/`RESEND_*` in `.env.staging` (`RESTRICT_RECIPIENTS=true`, allowlist your testers).
3. Add the staging webhook endpoint in Resend; copy its secret into `RESEND_WEBHOOK_SECRET`.
4. Deploy staging (`docker compose -f docker-compose.staging.yml -p qalam-staging --env-file .env.staging up -d --build`).
   Run DB migrations (auto on staging) so `messaging.EmailDeliveryEvents` exists.
5. Trigger an OTP email to an allow-listed address → confirm it arrives from
   `otp@qalam.net.sa` with `[STAGING]` in the subject.
6. Confirm a webhook row lands in `messaging.EmailDeliveryEvents`; force a bounce (e.g.
   `bounced@resend.dev`) and confirm the address is added to `messaging.EmailSuppressions`.
7. Confirm a **non**-allow-listed recipient is skipped (logged, not sent).

**Then production:**
8. Set `.env.prod` (`RESTRICT_RECIPIENTS=false`, `REPLY_TO=info@qalam.net.sa`, no subject tag).
9. Add the prod webhook endpoint + secret. Deploy prod.
10. Smoke-test with an internal address; watch `email.delivered` webhooks; monitor the suppression table.
11. Once webhooks are confirmed healthy, the legacy IMAP bounce ingestion stays retired (already
    removed from the stack).

---

## 6. Notes

- Idempotency: every send sets `Idempotency-Key = MessageId`; RabbitMQ retries are therefore safe.
- Never log OTP codes or bodies. Delivery-event `Detail` stores only non-sensitive bounce metadata.
- `EmailDeliveryEvent` correlates to our send via the `X-Qalam-Message-Id` header Resend echoes back.

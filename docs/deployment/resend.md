# Resend Email Integration

Transactional email is sent through the **Resend HTTP API** (replacing SMTP). Bounces and
complaints arrive via **Resend webhooks** (replacing the old IMAP bounce poller). Staging and
production are fully isolated: separate sending domains, API keys, and webhook secrets.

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
| `RESEND_SENDING_DOMAIN` | `staging-notify.qalam.net.sa` | `notify.qalam.net.sa` |
| `RESEND_FROM_NAME` | `Qalam` | `Qalam` |
| `RESEND_REPLY_TO` | *(blank)* | `info@qalam.net.sa` |
| `RESEND_SUBJECT_TAG` | `[STAGING]` | *(blank)* |
| `RESEND_RESTRICT_RECIPIENTS` | `true` | `false` |
| `RESEND_ALLOWED_RECIPIENTS` | CSV of approved testers | *(blank)* |

The API key is used by `Qalam.MessagingApi` (sender); the webhook secret by `Qalam.Api` (receiver).
Both bind the `ResendSettings` config section.

---

## 3. DNS records (per domain, no impact to existing MX/mailbox)

Add the records Resend shows after "Add Domain" for each domain. These are for **sending only** —
do **not** change the existing `qalam.net.sa` MX or mailbox records.

For each of `staging-notify.qalam.net.sa` and `notify.qalam.net.sa`:

| Type | Host | Value | Purpose |
|---|---|---|---|
| TXT | `send.<domain>` (or as shown) | `v=spf1 include:amazonses.com ~all` (exact value from Resend) | SPF |
| TXT/CNAME | `resend._domainkey.<domain>` | DKIM key from the Resend dashboard | DKIM |
| MX | `send.<domain>` | `feedback-smtp.<region>.amazonses.com` (only if Resend requires it for the send subdomain) | bounce routing |
| TXT | `_dmarc.<domain>` | `v=DMARC1; p=none; rua=mailto:dmarc@qalam.net.sa` | DMARC (start at `p=none`, tighten to `quarantine` later) |

Verify the domain in the Resend dashboard before sending. Use the **exact** values Resend generates
(they differ per account/region) — the table above is the shape, not literal values.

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
1. Add + verify both-env DNS in Resend (you can do prod DNS now; verification is independent of cutover).
2. Set `ResendSettings`/`RESEND_*` in `.env.staging` (`RESTRICT_RECIPIENTS=true`, allowlist your testers).
3. Add the staging webhook endpoint in Resend; copy its secret into `RESEND_WEBHOOK_SECRET`.
4. Deploy staging (`docker compose -f docker-compose.staging.yml -p qalam-staging --env-file .env.staging up -d --build`).
   Run DB migrations (auto on staging) so `messaging.EmailDeliveryEvents` exists.
5. Trigger an OTP email to an allow-listed address → confirm it arrives from
   `otp@staging-notify.qalam.net.sa` with `[STAGING]` in the subject.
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

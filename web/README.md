# The shop

A small website that sells ImageToText Panda: landing page, Paystack checkout, download by email. It has no packages to install.

**Host:** HCode builds the `Dockerfile` in the top folder. Port 80. Leave the start and build commands empty.

| Setting | What it is |
|---|---|
| `SITE_URL` | The site's address, such as https://example.com |
| `SUPABASE_URL`, `SUPABASE_KEY` | Database address and publishable key |
| `PANDA_SHOP_KEY` | The shop's own key. It opens only the panda orders. Keep it secret |
| `PAYSTACK_SECRET_KEY` | From Paystack, Settings, API Keys. Use `sk_test_` first, then `sk_live_` |
| `PADDLE_API_KEY` | Optional. From Paddle, Developer tools, Authentication. Permission to read and write transactions |
| `PADDLE_CLIENT_TOKEN` | Client-side token from the same page |
| `PADDLE_PRICE_ID` | The $2 price, starts with `pri_` |
| `PADDLE_WEBHOOK_SECRET` | The secret key of the notification destination (starts with `pdl_ntfset_`) |
| `PADDLE_TESTER` | Only for the sandbox: the one email address that may pay with test cards |
| `PAYSTACK_USD` | Optional. `yes` when your Paystack account can take dollars. Otherwise dollars are offered only with live Paddle |
| `RESEND_API_KEY` | From Resend, API Keys, with sending access |
| `EMAIL_FROM` | Such as `ImageToText Panda <panda@example.com>`, on a domain verified in Resend |
| `SUPPORT_EMAIL` | Optional. Shown on the site and in emails |

`/health` shows `"ready": true` when every required setting is there.

**Orders** are in Supabase, table `panda.orders`. **The installer** is in the private bucket `panda-files` of the ImageToText project, in parts of 24 MB; the function `panda-files` there names the version, size and SHA-256. If it cannot be reached, the shop uses the first storage (`SUPABASE_URL`). **Prices** are at the top of `server.mjs`, and also in `public/site.js` and `public/index.html`.

**Paystack webhook** is optional. The shop checks unfinished orders with Paystack every two minutes. If this Paystack account has no other webhook, set it to `SITE_URL/api/paystack/webhook` for faster emails.

**Paddle** takes the dollar payments when its settings are there; otherwise Paystack does. The API key decides sandbox or live, so going live means new values, not new code: a live API key, a `live_` token, the live price and the live webhook secret. If the two keys do not belong together, Paddle stays off. Set the default payment link in Paddle to `SITE_URL/checkout`.

Webhook: `SITE_URL/api/paddle/webhook`, events `transaction.paid` and `transaction.completed`. It must be signed and come from Paddle's addresses. It only speeds things up: every payment is checked with Paddle itself, and open orders are checked every two minutes. There are no subscriptions, because the app is one payment.

**Test:** `npm test` runs a full purchase with pretend services.

## Pages

The pages in `public` are written by `node web/build/build.mjs` from `web/build/*.json` and `home-parts.html`. Edit those files, not the HTML, then run the command again.

The signature panel is `web/build/sign.js`: the app's own signature code, written for the browser. After changing signatures in the app, change it there too and build. Letters and names are read from `src/Panda.Core/Assets`.

## Launcher

Buyers download `/launcher?order=&key=`: `public/download/PandaLauncher.msi` with the order code in its name. The launcher asks `/api/launcher` for the newest version, then downloads the full installer from `/download`.

New app version: upload it to storage and add its changes to `news.json`. New launcher: raise the version in `src/Panda.Launcher/Panda.Launcher.csproj`, copy the built MSI to `public/download` and update `launcher.json` (version and SHA-256).

## Journey

The panel's Journey page shows visits: pages, clicks, source, device, country and how far each one got. `public/site.js` sends the steps to `/api/step`, the shop saves them every few seconds with the function `panda-journey` in the ImageToText project (tables `panda_site.visits` and `panda_site.steps`, deleted after 180 days). Names, emails and IP addresses are never sent. Robots, signed-in admins, visitors in Europe and visits with `?utm_source=test` are not counted. Add `?utm_source=facebook&utm_campaign=name` to links you post.

## Admin

`/admin` shows sales, customers and downloads. Sign-in is a code by email. The people are in table `panda.admins`; the superadmin adds and removes others in the panel. The numbers come from the database function `panda_admin`. MRR is the last 30 days of sales and ARR is that times twelve, because the app is one payment.

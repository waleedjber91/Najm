# Admin dashboard

React + TypeScript (Vite), Mantine UI, TanStack Query, i18next, Leaflet.
Arabic (RTL, default) and English (LTR); switch with the button in the header.

## Run

```bash
npm install
npm run dev        # http://localhost:5173, proxies /api to http://localhost:5191
```

The API must be running (`dotnet run --project src/Najm.Api` in `backend/`). To proxy to another API URL:
`NAJM_API_URL=http://localhost:5000 npm run dev`.

Sign in with the bootstrap admin mobile. In Development the WhatsApp code is always `123456`.

## Checks

```bash
npm run lint       # oxlint
npm run build      # type-check + production build into dist/
```

For a production build served from a different origin than the API, set `VITE_API_BASE_URL`
(see `.env.example`) and allow that origin in the API's CORS settings (not configured yet).

## Structure

```text
src/
  api/          fetch client (tokens, refresh, Accept-Language, errors) and API types
  auth/         sign-in / sign-out, session hook
  config/       fallback name, time zone, map defaults (the real branding comes from the API: lib/branding.ts)
  i18n/         en.ts / ar.ts translation tables
  layout/       app shell and navigation
  components/   shared UI: tables, prices editor, maps
  pages/        one file per screen
```

Notes:

- Times are shown and entered in business time (Asia/Amman), whatever the browser's time zone.
- Sessions are stored in `localStorage`; refresh tokens rotate on use and are revoked on sign-out.
- Map tiles come from OpenStreetMap; use a tile provider with a usage agreement before production.

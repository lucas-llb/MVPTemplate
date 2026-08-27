# MvpTemplate — Frontend

Next.js 16 (App Router) + React 19 + TypeScript. This is the frontend half of the
[MvpTemplate](../../README.md) full-stack boilerplate — see the root README for
instructions on running the whole stack (PostgreSQL + backend + frontend).

## Running standalone

```bash
npm install
npm run dev
```

Opens on http://localhost:3000. The index page renders a message fetched from the
backend; if the backend is not running it falls back to `Backend unavailable`.

## How the backend is reached

Two independent paths, both pointing at the ASP.NET Core API on port 5000:

| Caller | Path | Configured in |
|--------|------|---------------|
| Server Components (`app/page.tsx`) | direct server-to-server fetch of `$BACKEND_URL/api/hello` | `BACKEND_URL` env var, defaults to `http://localhost:5000` |
| Browser / Client Components | `fetch('/api/hello')` — proxied by Next, so no CORS setup is needed | `rewrites()` in `next.config.ts` |

Server Components cannot use relative URLs, which is why `app/page.tsx` calls the
absolute `BACKEND_URL` instead of going through the rewrite.

## Scripts

| Command | Description |
|---------|-------------|
| `npm run dev` | Dev server |
| `npm run build` | Production build |
| `npm start` | Serve the production build |
| `npm run lint` | ESLint |
| `npm test` | Jest + React Testing Library |

## Layout

```
app/
  layout.tsx     # Root layout and metadata
  page.tsx       # Index route — Server Component, fetches GET /api/hello
  globals.css
__tests__/       # Jest tests
next.config.ts   # /api/* rewrite to the backend
```

# Workforce Roster Web (`Next.js 16`)

Frontend web application for the **Workforce Roster (Nurse Scheduling Problem)** platform.

For full architecture, Docker Desktop setup, API reference, and seeded demo accounts, see the root [README.md](../../README.md).

## Stack
- **Next.js 16.5** (App Router, `output: "standalone"`)
- **React 19** + **TypeScript 5** + **Tailwind CSS 4**
- Server-only backend integration via `'use server'` Server Actions (`src/actions/*.actions.ts`) and server-side Excel streaming (`src/app/api/rosters/[periodId]/export/route.ts`)

## Environment Variables (`.env.local`)
```env
API_BASE_URL=http://localhost:5175
WORKFORCE_API_KEY=your-server-only-api-key
```
> Never expose `WORKFORCE_API_KEY` with a `NEXT_PUBLIC_` prefix.

## Scripts
```bash
npm run dev        # Start local development server (http://localhost:3000)
npm run lint       # Run ESLint
npm run build      # Build standalone production bundle
npm run scan:cve   # Scan installed npm dependencies against OSV.dev
```

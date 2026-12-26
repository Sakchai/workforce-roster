$root = "C:\tools\workforce-roster"
New-Item -ItemType Directory -Force -Path `
  "$root\.agent\skills\nsp-backend", `
  "$root\.agent\skills\nsp-frontend", `
  "$root\.agent\skills\nsp-solver", `
  "$root\backend", `
  "$root\frontend" | Out-Null

# สร้าง Backend (.NET Core Web API)
Set-Location "$root\backend"
dotnet new webapi -n WorkforceRoster.Api --use-controllers
Set-Location "$root\backend\WorkforceRoster.Api"
dotnet add package Npgsql.EntityFrameworkCore.PostgreSQL
dotnet add package Microsoft.EntityFrameworkCore.Design
dotnet add package EFCore.NamingConventions
dotnet add package Google.OrTools

# สร้าง Frontend (Next.js + TypeScript + Tailwind)
Set-Location "$root\frontend"
npx create-next-app@latest workforce-roster-web --typescript --tailwind --eslint --app --src-dir --import-alias "@/*" --yes
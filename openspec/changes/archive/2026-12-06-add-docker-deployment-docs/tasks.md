# Tasks

## 1. Database & Redis Setup Wiki Page

- [x] 1.1 Create `docs/wiki/Database-and-Redis-Setup.md` in English covering PostgreSQL 17.6 and Redis (`HybridCache`) preparation on a dedicated database server separate from the bot host: Docker/native setup, firewall and private-network rules (restricting ports `5432`/`6379` to the bot server IP), TLS/auth (`pg_hba.conf`, `Ssl Mode`, Redis `requirepass`/ACL/TLS), connection string templates (`ConnectionStrings__gitcgnetcorddb`, `ConnectionStrings__redis`), manual schema migrations (recommending `dotnet ef migrations script --idempotent` reviewed and applied via `psql`, with `dotnet ef database update` as a secondary alternative, noting that startup never auto-migrates and the runtime image has no SDK/`dotnet-ef`), and PostgreSQL backup/restore (`pg_dump`/`psql`). Verify all details match `Program.cs`, `AppHost.cs`, `AppDbContextFactory.cs`, and `Dockerfile`.

## 2. Main Docker Deployment Wiki Page

- [x] 2.1 Refactor `docs/wiki/Self-Hosting-and-Deployment.md` to focus on the Bot Server deploying `ghcr.io/pk9r/gitcg-netcord` against the separate PostgreSQL/Redis server: Discord Developer Portal setup (`Discord:Token` and Privileged Gateway Intents for `GatewayIntents.All`), image metadata (`linux/amd64`, non-root `$APP_UID`, ports `8080`/`8081`), bot environment variables and optional OpenBao KV v2 configuration (AppRole `OPENBAO_ROLE_ID`/`OPENBAO_SECRET_ID`/`OPENBAO_APPROLE_MOUNT`, static token `OPENBAO_TOKEN`, `OPENBAO_ADDR`, `OPENBAO_NAMESPACE`, `OPENBAO_MOUNT`, `OPENBAO_PATH`, `VAULT_*` fallbacks, 5-second timeout, fail-fast behavior), omitting incomplete AI features (`OpenAiOptions`, `DuelAssistantOptions`) and unused obsolete options (`CardCodeModuleOptions`), a bot-only `docker-compose.yml` snippet connecting to the remote DB/Redis server, cross-links to `Database-and-Redis-Setup` for DB prep and migrations, security/operational notes (do not expose port `8080`/`8081` publicly because `/api/reports/daily/trigger` has no authentication; `/health` and `/alive` are mapped only in `Development`), and release upgrade steps. Verify against `Program.cs`, `Dockerfile`, `StartupValidationExtensions.cs`, `OpenBaoConfigurationExtensions.cs`, `DailyReportEndpoints.cs`, `CardCodeGatewayHandler.cs`, and `ServiceDefaults/Extensions.cs`.

## 3. Navigation & Cross-Reference Updates

- [x] 3.1 Update `docs/wiki/Home.md`, `docs/wiki/Home-vi.md`, and `docs/wiki/_Sidebar.md` to link to both `[Self-Hosting & Deployment](Self-Hosting-and-Deployment)` and `[Database & Redis Setup](Database-and-Redis-Setup)` (marked as English in `Home-vi.md` and `_Sidebar.md`). Verify Markdown link conventions match existing wiki pages.
- [x] 3.2 Update `README.md` under `## 3. 📄 Documentation` to reference both the Self-Hosting & Deployment guide and the Database & Redis Setup guide, and verify via `git status` that no unintended code, Dockerfile, compose, or CI workflow files were added or modified.

## 4. Validation

- [x] 4.1 Run `openspec validate add-docker-deployment-docs` and `dotnet test GitcgNetCord.slnx --configuration Release` to confirm OpenSpec validity and ensure the repository builds and passes existing xUnit tests without regressions.

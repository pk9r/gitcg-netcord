# Design

## Context

Completes Issue #110 MVP stacked on Phases 1–5 (`feat/match-recorder-phase-5`, PR #122). `MainApp` uses Blazor **InteractiveServer** + **FluentUI 5.2.0** (`Microsoft.FluentUI.AspNetCore.Components`).

## Goals / Non-Goals

**Goals:**
- Wire `GitcgEngine` cleanly into `MainApp` and `MainApp/Dockerfile` while keeping `Core`/`MatchTracker`/`InternalApi` untouched.
- Scope `hoyolab-web-auth` rate limiter strictly to `/auth/hoyolab`.
- Deliver compact, pragmatic Quick-Log Console UI (Action Bar + Tabular State + Dual-Tab Event Log) using verified FluentUI 5.2 components.
- Protect local drafts against SignalR circuit disconnects via a collocated `.razor.js` ES module calling `localStorage` exclusively in `OnAfterRenderAsync` / event handlers.
- Support both Sharing Code (`HoyolabDecoder`) and Deck Image Scanner (`GitcgSkia` #102) on `/matches/new`.

**Non-Goals:**
- Visual tabletop simulator board (explicitly deferred post-MVP).
- Discord bot slash commands for Match Recorder (deferred).
- Video/live-stream CV pipeline (deferred).

## Decisions

### 1. Rate Limiter Scoping via Path-Aware Partitioning
- Inside `AddHoyolabWebAuthRateLimiter()`, return `RateLimitPartition.GetNoLimiter("non-auth")` whenever `!httpContext.Request.Path.StartsWithSegments("/auth/hoyolab")`, and keep the strict 20 req/min/IP fixed window limiter for `/auth/hoyolab`.
- Preserves existing `ForwardedHeadersPipelineTests` without requiring Blazor route-group splitting.

### 2. Collocated JS Module for `localStorage` Autosave
- Place `MatchRecorder.razor.js` alongside `MatchRecorder.razor` (zero global `window.*` functions), wrapped by typed `MatchDraftStorageInterop : IAsyncDisposable`.
- All JS interop calls run strictly inside `OnAfterRenderAsync` or user event handlers, safely ignoring `JSDisconnectedException`.

### 3. Minimal FluentUI 5.2 Surface
- Use core FluentUI 5.2 primitives already verified in `HoyolabLogin.razor` (`FluentCard`, `FluentStack`, `FluentButton`, `FluentTextInput`, `FluentMessageBar`, `FluentSpinner`) combined with clean semantic HTML tables and scoped CSS (`*.razor.css`) so the Compact Quick-Log Console renders crisply without brittle third-party grid dependencies.

### 4. Export Endpoint Security
- `GET /api/matches/{id:guid}/export?format=json|notation` is mapped strictly inside `if (matchRecorderEnabled)` and reads saved public match records read-only (no write side effects).

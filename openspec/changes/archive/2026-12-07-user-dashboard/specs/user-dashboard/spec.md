# user-dashboard Specification

## Purpose

Provides Discord users with a unified `/dashboard` ephemeral interactive hub built with Discord Components V2 that aggregates account, daily snapshot/report, and TCG match-tracking status from local database state and lets users navigate and execute bot features without memorizing individual slash commands.

## ADDED Requirements

### Requirement: Unified Ephemeral Dashboard Entry Point
The system SHALL provide a `/dashboard` slash command available in guilds, bot DMs, and user DMs that responds with an ephemeral Components V2 interactive hub populated from persisted database state without eagerly calling external HoYoLAB APIs. All command descriptions, view titles, labels, notices, and error messages SHALL be rendered completely in English.

#### Scenario: Open dashboard with a linked active account
- **GIVEN** a Discord user with at least one linked HoYoLAB account and an active account configured
- **WHEN** the user executes `/dashboard` in a guild channel, thread, or Direct Message
- **THEN** the system SHALL respond ephemerally with the Overview view displaying the active UID and region, linked account count, daily snapshot status, daily report destination summary, match-tracking status, tracked match count, navigation controls, and quick-action buttons

#### Scenario: Open dashboard with no linked accounts
- **GIVEN** a Discord user with zero linked HoYoLAB accounts
- **WHEN** the user executes `/dashboard`
- **THEN** the system SHALL respond ephemerally with an English onboarding state explaining that no HoYoLAB account is linked and presenting a quick-action button to launch the account-linking modal

#### Scenario: Existing slash commands remain operational
- **GIVEN** `/dashboard` is registered alongside existing bot commands
- **WHEN** a user executes existing slash commands such as `/hoyolab`, `/card`, `/card-snapshot`, `/tcg-track`, `/tcg`, `/deck`, `/tcg-card`, or `/duel`
- **THEN** all existing commands SHALL continue to behave according to their existing specifications without breaking changes

### Requirement: Multi-View Dashboard Navigation
The system SHALL provide a navigation menu on `/dashboard` allowing the invoking user to switch between `Overview`, `Accounts`, `Snapshots & Reports`, `Match Tracking`, and `Lookup & Play` views in place on the ephemeral dashboard message.

#### Scenario: Switch between dashboard views
- **GIVEN** a user has an open `/dashboard` message
- **WHEN** the user selects `Accounts`, `Snapshots & Reports`, `Match Tracking`, or `Lookup & Play` from the navigation menu
- **THEN** the system SHALL update the dashboard message in place to display that view's status details and view-specific interactive controls in English

#### Scenario: Reject or ignore unauthorized account references in component state
- **GIVEN** a dashboard component interaction carries an account or resource identifier
- **WHEN** the resolved record does not belong to the interacting Discord user
- **THEN** the system SHALL reject the action with an English error notice and SHALL NOT modify another user's account, snapshot, or subscription state

### Requirement: Interactive Account Management from Dashboard
The system SHALL allow users in the `Accounts` view (and via Overview onboarding) to inspect linked accounts, switch their active account via a select menu, launch the add-account modal, launch the update-active-account modal, and initiate account removal.

#### Scenario: Switch active HoYoLAB account from select menu
- **GIVEN** a user has multiple linked HoYoLAB accounts and opens the `Accounts` view
- **WHEN** the user selects a different linked UID from the active-account select menu
- **THEN** the system SHALL update the user's active HoYoLAB account in the database and refresh the dashboard view to reflect the newly active UID

#### Scenario: Launch add-account modal when unlinked or adding another account
- **GIVEN** a user is on the `Overview` onboarding view or the `Accounts` view
- **WHEN** the user clicks the button to add/link a HoYoLAB account
- **THEN** the system SHALL open the HoYoLAB credential modal and link the selected account using the existing account-linking workflow

### Requirement: Interactive Snapshot, Daily Report, and Match Tracking Management
The system SHALL allow users with an active HoYoLAB account to toggle daily snapshots, save custom snapshots via modal, delete custom snapshots, toggle match tracking, and manage daily report or match-tracking delivery destinations directly from the `Snapshots & Reports` and `Match Tracking` views (including suggesting approved direct match-tracking channels and community servers where applicable) while enforcing guild, channel, and thread permission restrictions.

#### Scenario: Toggle daily snapshot or match tracking from dashboard
- **GIVEN** a user has an active HoYoLAB account
- **WHEN** the user clicks the toggle button for Daily Snapshot or Match Tracking
- **THEN** the system SHALL update the corresponding setting (seeding the match baseline silently when enabling match tracking), persist the change, and refresh the dashboard view in place

#### Scenario: Guild-only destination controls are scoped to guild context
- **GIVEN** a user opens `/dashboard` inside a Direct Message (DM)
- **WHEN** the user views `Snapshots & Reports` or `Match Tracking`
- **THEN** the system SHALL offer DM subscription actions and SHALL NOT offer server-thread creation or approved server-channel subscription buttons

#### Scenario: Guild destination actions respect channel approval and thread ownership
- **GIVEN** a user opens `/dashboard` inside a guild thread or channel and initiates a daily report or match-tracking subscription
- **WHEN** the target channel is not an approved report/match channel, or the user is neither the thread owner nor an existing subscriber of that thread
- **THEN** the system SHALL deny the subscription with an English notice explaining the channel approval or thread ownership restriction

#### Scenario: Save custom snapshot with invalid or empty name
- **GIVEN** a user opens the Save Custom Snapshot modal from the `Snapshots & Reports` view
- **WHEN** the user submits a blank name or a name exceeding 50 characters
- **THEN** the system SHALL reject the submission with an English validation error without saving a snapshot

#### Scenario: DM blocked during destination subscription
- **GIVEN** a user attempts to subscribe Direct Messages for daily reports or match notifications from `/dashboard` while their Discord privacy settings block DMs from the bot
- **WHEN** Discord rejects DM channel creation or delivery with Forbidden
- **THEN** the system SHALL inform the user in English to enable DMs from server members or subscribe in an approved server channel/thread

#### Scenario: Suggest approved direct match-tracking channels in guild context
- **GIVEN** a user opens the `Match Tracking` view inside a guild with one or more approved direct match-tracking channels
- **WHEN** the view renders
- **THEN** the system SHALL display the suggested approved direct channels and provide a `StringMenu` listing up to 25 approved direct channels (indicating whether each is currently subscribed), and if approved daily report parent channels exist it SHALL note in English that threads under those channels can also be subscribed from inside the thread without auto-creating new threads from the menu

#### Scenario: Disable suggested-channel picker until match tracking is enabled
- **GIVEN** a user opens the `Match Tracking` view inside a guild with approved direct match-tracking channels while match tracking is disabled for the active account
- **WHEN** the view renders or a stale selection from the suggested-channel menu is received
- **THEN** the system SHALL render the suggested-channel `StringMenu` in a disabled state and SHALL reject any stale selection with an English notice asking the user to enable match tracking first

#### Scenario: Toggle approved channel subscription from suggested-channel picker
- **GIVEN** match tracking is enabled for the user's active account and the user selects an approved direct channel from the `Match Tracking` suggested-channel menu
- **WHEN** the selection is processed
- **THEN** the system SHALL verify the channel is still registered as an approved match-tracking channel in the current guild, toggle the subscription for the active account, and refresh the `Match Tracking` view in place with an English status notice

#### Scenario: Suggest community servers in DM or unconfigured guild
- **GIVEN** a user opens the `Match Tracking` view in Direct Messages or in a guild with no approved match-tracking or report channels, and at least one community server has a valid public invite URL and approved tracking or report channels
- **WHEN** the view renders
- **THEN** the system SHALL display community server suggestions in English along with external join link buttons

### Requirement: Ephemeral Follow-Up Execution and Lookup Shortcuts
The system SHALL execute heavy or API-backed feature actions (`Card Stats`, `Match Stats`, `Match History`, `Live Replays`, and quick `Deck Decode`) from `/dashboard` as ephemeral follow-up messages so the dashboard navigation hub remains intact above, and SHALL provide a `Lookup & Play` view with clickable slash command mentions for autocomplete-driven and multiplayer commands.

#### Scenario: Trigger Card Stats or Match Stats from dashboard
- **GIVEN** a user has an active HoYoLAB account and an open `/dashboard` message
- **WHEN** the user clicks `Card Stats`, `Match Stats`, `Match History`, or `Recent Replays`
- **THEN** the system SHALL send an ephemeral follow-up message containing the rendered result without replacing the `/dashboard` message above

#### Scenario: Share follow-up result publicly in a guild channel
- **GIVEN** a user triggered a follow-up result (`Card Stats`, `Match Stats`, `Match History`, `Recent Replays`, or `Deck Decode`) from `/dashboard` inside a Discord guild
- **WHEN** the user clicks the `Share to Channel` button on the follow-up message
- **THEN** the system SHALL post the result publicly to the current channel (subject to bot send permissions) without exposing private account tokens or other accounts

#### Scenario: View Lookup & Play shortcuts
- **GIVEN** a user switches to the `Lookup & Play` view on `/dashboard`
- **WHEN** the view renders
- **THEN** the system SHALL display clickable English slash command mentions for `/deck`, `/tcg-card`, `/duel`, and `/tcg` (alongside an optional quick deck-code decode modal button)

#### Scenario: Share-to-channel is omitted in DM context
- **GIVEN** a user triggers a follow-up result from `/dashboard` inside a Direct Message
- **WHEN** the follow-up message renders
- **THEN** the system SHALL omit the `Share to Channel` button

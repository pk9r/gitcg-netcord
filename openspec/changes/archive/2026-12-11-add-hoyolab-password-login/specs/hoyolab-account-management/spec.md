# Spec Delta

## MODIFIED Requirements

### Requirement: Add Hoyolab Account via Interactive Modal
The system SHALL parse credentials from modal submissions triggered by the "Enter Token Manually" button or the fallback "Add account" / `/hoyolab add` modal when web authentication is not configured, query the Hoyolab API, link the selected game character to the user's Discord profile, and present interactive action buttons prompting the user to enable daily statistics snapshots upon successful character selection. All embed descriptions, field values, button labels, and notices SHALL be rendered completely in English.

#### Scenario: User successfully submits Add Account modal
- **GIVEN** a user opens the manual token modal from "Enter Token Manually" or from `/hoyolab list` / `/hoyolab add` when web authentication is unconfigured
- **WHEN** the user inputs valid Hoyolab user ID `ltuid_v2` and token `ltoken_v2` for an account with two or more Genshin Impact characters and submits the modal
- **THEN** the system SHALL extract the input values from the modal components, authenticate against the Hoyolab API without errors, cache retrieved game records, and display an ephemeral select menu in English prompting character selection, wherein each option corresponding to a character already linked to the user's Discord profile is annotated with `[Already Linked - Select to update token]`

#### Scenario: Character selection attaches daily snapshot onboarding prompt
- **GIVEN** a user selects a game character from the account selection menu
- **WHEN** the account is successfully saved or updated in the database
- **THEN** the system SHALL reply with an English confirmation embed accompanied by interactive buttons `[ Enable Daily Snapshot ]` and `[ No, Maybe Later ]`

#### Scenario: User submits modal with invalid or empty credentials
- **GIVEN** a user is viewing the manual token modal
- **WHEN** the user submits invalid credentials or the Hoyolab API rejects authentication
- **THEN** the system SHALL return an ephemeral error message in English describing the authentication failure without linking any account

#### Scenario: User submits credentials for account with exactly one Genshin character
- **GIVEN** a user submits valid Hoyolab credentials through the manual token modal
- **WHEN** the Hoyolab API returns exactly one Genshin Impact character record
- **THEN** the system SHALL automatically link that character to the user's Discord profile without displaying an intermediate character selection menu, and SHALL respond with an ephemeral confirmation embed in English accompanied by interactive buttons `[ Enable Daily Snapshot ]` and `[ No, Maybe Later ]`

#### Scenario: User submits credentials for account with zero Genshin characters
- **GIVEN** a user submits valid Hoyolab credentials through the manual token modal
- **WHEN** the Hoyolab API returns zero Genshin Impact character records
- **THEN** the system SHALL display an ephemeral message in English indicating that no Genshin Impact character records were found on the Hoyolab account without creating a select menu or linking any account

## ADDED Requirements

### Requirement: Choose Account Linking Method on Add Command
When `HoyolabWebAuth:PublicBaseUrl` is configured, `/hoyolab add` and the "Add account" button on `/hoyolab list` SHALL present an ephemeral English message offering both web-based password login and manual token entry; when unconfigured, they SHALL open the manual token modal directly.

#### Scenario: PublicBaseUrl configured when invoking /hoyolab add or Add account
- **GIVEN** `HoyolabWebAuth:PublicBaseUrl` is configured with a valid HTTP/HTTPS URL
- **WHEN** a user invokes `/hoyolab add` or clicks the "Add account" button on `/hoyolab list`
- **THEN** the system SHALL send an ephemeral message in English containing `[ Login with Password (Web) ]` and `[ Enter Token Manually ]` buttons, noting that Google/Apple/social logins should use manual token entry

#### Scenario: User clicks Login with Password (Web) button
- **GIVEN** the user is viewing the add-account method choice message
- **WHEN** the user clicks `[ Login with Password (Web) ]`
- **THEN** the system SHALL create a single-use Redis web authentication session storing the interaction context and update the ephemeral message with a clickable link button to the one-time web login URL and its expiration time in English

#### Scenario: User clicks Enter Token Manually button
- **GIVEN** the user is viewing the add-account method choice message
- **WHEN** the user clicks `[ Enter Token Manually ]`
- **THEN** the system SHALL open the `ltuid_v2` / `ltoken_v2` credential modal directly

#### Scenario: PublicBaseUrl not configured
- **GIVEN** `HoyolabWebAuth:PublicBaseUrl` is empty or unconfigured
- **WHEN** a user invokes `/hoyolab add` or clicks the "Add account" button on `/hoyolab list`
- **THEN** the system SHALL open the manual `ltuid_v2` / `ltoken_v2` modal directly without showing a web login option

### Requirement: Deliver Discord Onboarding Notification After Web Link
Upon successful account linking on the web page, the system SHALL update the originating Discord ephemeral interaction response (or fall back to a Discord DM if the interaction token has expired) with the account confirmation embed and Daily Snapshot onboarding buttons.

#### Scenario: Originating interaction token is still valid
- **GIVEN** a user completes HoYoLAB web login within the 15-minute Discord interaction token window
- **WHEN** the Genshin Impact character is saved to PostgreSQL
- **THEN** the system SHALL modify the originating Discord interaction response to display the English confirmation embed and `[ Enable Daily Snapshot ]` / `[ No, Maybe Later ]` buttons

#### Scenario: Originating interaction token expired or failed
- **GIVEN** a user completes HoYoLAB web login after the Discord interaction token is no longer valid
- **WHEN** modifying the originating interaction response fails
- **THEN** the system SHALL send a Discord DM to the user containing the same English confirmation embed and `[ Enable Daily Snapshot ]` / `[ No, Maybe Later ]` buttons, and SHALL handle DM-disabled failures gracefully without rolling back the saved account

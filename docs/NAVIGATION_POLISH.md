# Sentinel Relay 0.5.0.22

Choose **Prism / Liquid Crystal** in the window theme picker or apply it across plugins from Sentinel Hub. The blue-violet glass, bright text and cyan controls match the default Sentinel Prism finish. Your current appearance stays selected until you change it.

# Sentinel Relay 0.5.0.21

Activity summaries are off by default for each character. To opt in, save a Discord webhook, select categories in Activity and enable sending. Replacing the webhook turns activity sharing off again. You can change quiet hours, timing and formatting and preview sample output locally.

Daily and seven-day summaries use observed counts from an updated Sentinel Hub. Choose the local hour and weekly day. Keep the client logged in and Relay active after that time on the scheduled day. The first report follows the next scheduled time. Each summary is queued at most once per date. A failed delivery may be skipped.

Other categories use events from updated Goals, Workshop, Train, S Rank, Farms, Spoils and Inventory. Session reports count confirmed marks, logged maps or observed clears in each batch. Collection starts when sharing becomes active. A stop event, inactivity or a 30-minute batching limit closes the batch. Pausing, signing out, changing settings and entering quiet hours or Hub privacy discard unsent batches. Hub summaries reflect the selected calendar period including any earlier activity.

This release includes SentinelCore 0.9.0.0. Hub backups contain appearance controls only. Diagnostics can open a local Rewind report. Existing keyword alerts, remote controls, chat and screenshot permissions remain independent of activity summaries.

---

# Sentinel Relay 0.5.0.19

Sentinel Hub can now show relay setup, pause status and the number of selected inbound channels. The summary excludes names, chat, credentials and channel details. Delivery settings and permissions are unchanged.

---

# Sentinel Relay 0.5.0.18

The Dalamud installer and the packaged plugin now use the same Obsidian shield icon. This update preserves your settings and existing plugin behavior.

---

# Sentinel Relay 0.5.0.17

New installations open in Modern 3 Obsidian. Use Theme to adjust the text size, sidebar or motion, or select Modern 2 or Classic. Existing preferences, per-character filters, protected credentials and relay permissions remain unchanged. This release stays on the stable 0.5 line.

# Navigation polish - 0.5.0.12

Mouse activation now clears rounded focus/hover decoration after pointer exit; keyboard/controller focus keeps its visible cue. Native focus and button callbacks are unchanged.

Uses compatible SentinelCore UI 0.4.1.3, source `0d59460cc592f1589600e11e4e9e04478667b629`. Existing Modern sidebar icons have borderless idle states, persistent rounded selection, soft animated hover highlights and padded translucent tooltip bubbles. Custom minimize/restore controls use drawn down/up chevrons; close uses a more visible X. Native hit areas, keyboard/controller focus, window dragging, saved placement and callbacks remain intact. Headers follow the selected page. Classic and plugin functionality are preserved.

Stable 0.5 maintenance is published separately from the future 0.6 candidate. Character Content-ID profiles, protected credentials, webhooks, channel routing, filters, keywords, screenshots and remote controls are untouched.

Dependency packages are restored from the immutable release and SHA-256 checked before locked restore. Locks record the release SHA-512 values. Automated builds/native UI/persistence checks are recorded in the coordinated Sentinel report. Actual FFXIV visual acceptance remains separate from native renderer checks.

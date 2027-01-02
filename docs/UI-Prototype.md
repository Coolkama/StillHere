# StillHere — UI prototype and approved product direction

**Checkpoint:** 28 December 2026  
**Prototype:** [StillHere-v7.html](../prototypes/ui/StillHere-v7.html)  
**Status:** User-reviewed design direction; standalone demonstration only.  
**Backend resume point:** SH-010 (private Google Drive storage and ownership). See [handover](../HANDOVER.md).

## Purpose and tone

StillHere is a discreet, caring personal check-in and conditional message-release service. It is not limited to any particular circumstance or reason for using it. User-facing copy must not presume why someone is unavailable or frame the app around a specific outcome.

- British English; professional, reassuring, clear and non-technical.
- Keep **check-in** and **I'm here** for deliberate manual confirmation. Meaningful device activity is intended to supplement manual confirmation; mere connectivity is not sufficient.
- Avoid “plan” for release configuration because it may imply a service subscription. Prefer **release schedule**, **release settings** or **release process**, according to context.
- Tagline: **Your choices, your peace of mind.**
- Required wording in the introductory explanation: “StillHere will warn you before any eligible message can be delivered.” This is a product safety commitment: successful warning issuance and completion of the grace period must precede eligible release. Backend implementation and tests must enforce this; it is not a claim of proven production delivery or inbox receipt.

## Approved identity

**Naming update (29 December 2026):** The approved working product name is **In My Absence** (formerly StillHere). See [name decision and preliminary IP searches](Name-and-IP-Search.md). Keep the existing Connection symbol, palette, app icon and tagline; replace the visible wordmark and customer-facing product name when implementing the updated branding. The required warning will then read: “In My Absence will warn you before any eligible message can be delivered.” Prototype v7 and the legacy filenames below are unchanged historical artefacts. Formal IP clearance remains outstanding.

Logo option D, **Connection**: two interconnecting figures, representing human connection without assuming the user's circumstances. Colours: forest green, sage and restrained muted gold. The assets are stored under [prototypes/ui/assets](../prototypes/ui/assets/).

- [Transparent horizontal wordmark PNG](../prototypes/ui/assets/StillHere-Logo.png)
- [1024 × 1024 app-icon PNG](../prototypes/ui/assets/StillHere-App-Icon.png)

The HTML embeds the selected identity; no external images or fonts are required. Formal trademark clearance and native Android adaptive-icon packaging are not yet completed.

## First-run guidance

1. **Welcome:** explain the purpose, check-ins, warnings and controlled release.
2. **Your check-ins:** choose the inactivity period and time zone; explain meaningful device use and manual confirmation.
3. **Your warning & grace:** choose the grace period and warning address; show the example warning-to-release sequence.
4. **Your first message:** optionally start a draft for an individual or a group; manual recipient entry or contact picker.
5. **Personal service:** explain personal Google account ownership, permissions, pairing and a safety test in plain language. Do not expose the technical complexity unless necessary to complete a required step. The prototype cannot actually connect.
6. **Review your release settings:** review decisions, then open the workspace. The real service must not activate until a verified connection and safety checks succeed.

The prototype allows skipping to an example workspace and reopening the guide. Because it is memory-only, it starts the wizard again on reload. A production app should persist onboarding completion safely and correctly distinguish a connected, tested service from an unconnected or incomplete one.

## Workspace

- Overview: current demo check-in status, **I'm here**, default release schedule, message and distinct-recipient counts, recent activity.
- Messages: individual/group cards, search and status filtering, draft/ready state, editor, preview, attachment placeholders and independent release schedules.
- Check-ins: activity history, pause/resume, and a clearly labelled simulation of warning and grace stages; a check-in cancels the simulated pending release.
- Settings: warning threshold, grace period, time zone, warning address, device pairing and personal-service setup overview, demo reset and privacy explanation.

Responsive mobile navigation and desktop sidebar are provided. This HTML is a design/interaction reference, not a decision to replace the planned native C#/.NET Android application.

## Email-style composition and straightforward review — owner direction, 1 January 2027

The standard experience should feel like writing a familiar email, not filling in a technical release form. People can write their entire message in the editor or use the email as a covering note for independently prepared attachments. Keep ordinary authoring approachable while accommodating advanced users.

- Compose with familiar To, Subject, plain-text message body and attachment controls. Provide a comfortable multiline editor, without formatting controls or HTML output. Ordinary paragraphs, typed punctuation and URLs remain supported. Keep release settings accessible but visually separate from composition.
- Owner correction after Preview 18: no rich-text formatting. Keep existing plain drafts unchanged; retain legacy stored link destinations as ordinary text if a Preview 18 draft exists. Old immutable assets are retained solely for verified migration/recovery. No new formatting metadata is written by the editor or HTML generated for delivery.
- Attachments are opaque user-selected files. Preserve their original bytes and safe filename; validate size and aggregate storage rather than tailoring authoring to the file format or interpreting file contents. A user may independently password-protect a file; app-managed file passwords, recovery and distribution are outside scope. Larger ordinary email attachments are the next size goal, not a video-specific upload or link-delivery system.
- **Review is confirmation, not a required full email preview.** On the saved message card or editor, offer an explicit action such as “Confirm message” (suggested prompt: “Are you happy for this message to be sent when your release conditions are met?”). Confirm or return to edit; viewing the entire body/attachment list or rendering a separate email preview is optional, not a forced intermediate screen. This does not send a message immediately or activate the service.
- Initial readiness still requires a valid saved message, recipients, applicable schedule and warning settings. Show the To addresses during normal recipient editing, and retain the distinct shared-group address visibility acknowledgement when recipients are chosen/changed; do not require an extra full message preview merely to obtain that acknowledgement. Substantive edits invalidate any applicable readiness confirmation and changed recipients invalidate the group acknowledgement. Review must refer to the exact saved version, never silently approve unsaved or concurrent changes.
- For periodic review of an unchanged message, allow the owner to confirm they are still happy for it to be sent directly from its card, with optional View/edit. Update only the applicable review record, separate from inactivity, warning, grace, pause/activation and release eligibility. Do not treat confirmation of one message as review of unrelated messages.

This supersedes the initial formatting proposal. The native Preview 19 implementation follows this updated requirement; historical v7 HTML remains unchanged.

## Individual and shared group messages

A single message is an independent unit of content, attachments, release policy and delivery state. Its recipient list may contain a single person or multiple people.

- **Individual:** one visible To recipient.
- **Group:** one shared email addressed to all selected recipients in the visible To field, not separate privately addressed copies or BCC. Every recipient understands who else received the same message and may reply to all.
- A person may receive multiple independently configured individual or group messages. Duplicate addresses within a single message are rejected case-insensitively; do not deduplicate across messages.
- Show the full To list during recipient editing (and in an optional preview). Explicitly confirm that group recipients can see each other's email addresses when establishing group readiness. Changing recipient details invalidates the acknowledgement; no separate full email preview is required for ordinary message review.
- All participants in a group receive the same body and attachments. To share different information privately, create separate messages.
- Demo data model: `recipients: [{ name, email }, ...]`, subject, body, status, attachment metadata, default/custom warning and grace policy. The backend must define durable IDs, validation, authorisation, releases, retries, quotas, and safe failure handling before real use.

## Contact selection

Offer the user both **Choose from contacts** and manual entry.

**Native layout requirement (owner, 1 January 2027):** place a small contact/address-book icon button at the trailing end of each manually editable email-address entry, rather than a separate full-width contact-picker action. It acts on that specific field/recipient row, opens Android's native email/contact chooser, and fills the chosen address (and associated name, if present). Preserve normal manual typing, a suitably sized accessible touch target and a descriptive accessibility label; a cancelled chooser leaves the existing value unchanged. Apply the pattern consistently to address fields where selecting a contact is appropriate and permitted; existing owner-address and group-visibility safety validations remain unchanged. The prototype provides fictional, searchable example contacts and supports selecting one or several email addresses, populating blank rows without overwriting partially entered details, and skipping already selected addresses.

For production Android integration, prefer the platform contact chooser and only retrieve the name and specifically chosen email address(es) for the recipients selected by the user. No indiscriminate import, synchronisation, or broad contacts access unless a separately justified requirement is agreed. Handle missing/multiple email addresses, cancelled picks, permission denial and manual entry gracefully; confirm the visible recipient list before saving. This is a design requirement, not evidence that a particular Android contact API or permission flow has been implemented.

## Periodic message review reminders

**New product requirement — 29 December 2026; not implemented in prototype v7 or the backend.**

Life changes. A message written months or years ago may no longer reflect the owner's wishes, relationships, recipient addresses or attachment contents. Offer an optional, user-configurable periodic review reminder, delivered by the personal backend even when the app is not open.

- In Settings, offer a message review interval (suggested default: six months; for example, every three, six or twelve months; allow an alternative interval or disabling reminders). Clearly distinguish this setting from inactivity thresholds and release schedules.
- Track the last review date for each saved, unreleased message, including drafts and ready messages. Initialise it on creation, and update it on substantive saved changes (body, subject, recipients, attachments or release policy) or explicit confirmation that the current message is still appropriate. Opening/previewing a message, automatic heartbeats or unrelated edits do not count as review.
- Use the existing daily server-side check to identify messages whose review interval has elapsed. Consolidate due messages into one discreet email to the verified owner address only. Do not put message bodies, subjects, recipient details, attachments or access keys in the reminder. Suggested copy: “It's time to review your saved messages. Circumstances can change over time. Please open StillHere to check that your messages, recipients and attachments are still up to date.”
- In the message list, show the last reviewed date and a clear, non-alarming review-due indicator where appropriate. The message card or editor should allow **Confirm still up to date** without an artificial edit or mandatory full email preview; View/edit remains optional. Review applies to the current saved version; confirmation must not silently overwrite unsaved edits or approve unrelated changes.
- Retain independent durable reminder state; do not send the same reminder every day. If still overdue, repeat at the chosen review interval (subject to a final reminder-cadence and retry design), or when another message newly becomes due; consolidate outstanding items. Suppress review reminders for deleted/released messages and when the feature is disabled. If the schedule changes, recalculate review due dates from the last valid review, not from the setting-change date.
- Reminder email sending must respect owner address verification, mail quotas, retry/deduplication and privacy safeguards. An overdue review or failed reminder must never change heartbeat, inactivity, warning, grace, pause or release eligibility state. Sending or receiving a review reminder is not proof of life; any separately authenticated user activity follows its own existing rules. Do not confuse the review reminder with the safety-critical pre-release warning.

Acceptance criteria for future implementation: nothing sent before the configured review date; one consolidated owner-only reminder when multiple messages are due; no repeated daily reminders; an explicit unchanged confirmation or substantive saved edit resets only the affected message's review age; opening or previewing does not; disabling prevents reminder sends; calendar boundaries, changed intervals, repeated daily runs and mail failures behave safely; released/deleted messages are excluded; no message contents or recipient details disclosed; inactivity/release state and eligibility remain unchanged even if a review is ignored. Add backend and native-client tests before marking implemented.

## Running and testing the prototype

Download `prototypes/ui/StillHere-v7.html` and open locally in a modern browser. It requires no build, external dependencies, paid services or network access. All changes are temporary and example-only; attachments retain only filenames and sizes. No actual check-in service, account connection, contact access, file upload, email delivery, or credential storage is implemented.

A reproducible Node model/state test is committed alongside the prototype:

```sh
node prototypes/ui/tests/prototype-model-tests.cjs
```

The 36 assertions cover group/individual message modelling, duplicate prevention, selected contact insertion and search in a stubbed DOM, group acknowledgement and wizard state transitions. They passed on 28 December 2026. Static HTML and JavaScript syntax checks also passed. Automated browser-based layout and full interaction testing was not completed because the execution environment's browser binary was unavailable. Earlier iterations were reviewed by the owner on mobile, with the wizard, wording and logo direction approved. Perform actual mobile/desktop browser checks and native-device testing before production.

## Open product and backend requirements

- Connect the guided flow to the existing user-owned provisioning approach; minimise required technical intervention without bypassing consent.
- Real message CRUD, private storage, attachment safety, group delivery, recurring daily checks, successful warning before grace, cancellation, pause/resume behaviour, UTC/calendar boundary handling, quota/failure handling, and durable release state remain to be implemented and validated.
- Native contact picker, native device activity signals, Android credential storage, safe recovery/rotation, onboarding persistence and an accessible production UI remain open.
- Keep the system at £0 developer-funded infrastructure, with no central StillHere server. No real sensitive information or real recipient details belong in the public repository.


## Updating an existing installation — owner direction, 1 January 2027

When the installed app needs to finish an update, do not leave the existing workspace visible but disabled. Present a dedicated full-screen branded update splash (existing Connection logo, In My Absence wordmark, “Finishing update”, animated indeterminate progress bar and brief current check). Keep it visible through the existing account migration/access checks and any needed synchronisation, with no fabricated percentages or forced onboarding. Reveal the normal workspace when checks finish; on a failed or interrupted update, retain the existing recovery/permission controls and saved data. Normal launches of the same version and first-time onboarding/closure remain distinct.


## Check-in history — owner direction, 2 January 2027

Check-ins should be a chronological history rather than another Overview. Keep the single “I’m here” action and latest-check-in summary on Overview. Show confirmed manual and automatic records newest first, grouped by local date with time, with a distinct unconfirmed pending state if needed. Move automatic check-in status, enable/stop and Usage Access controls into Settings. Retain pending recovery under Preview & support. The old ledger retained only its latest signed receipt and counters, so never manufacture historical timestamps; seed only that receipt and retain new verified acknowledgements locally (latest 1,000, paginated). History is presentation-only, not a new source of release authority.

## Screen lock recommendation — owner direction, 2 January 2027

On the existing optional automatic check-ins step, recommend a screen lock (even Swipe), explain that without a lock screen automatic unlock check-ins may not register, and offer a button opening the device security/screen-lock settings. Do not require a PIN/password/pattern, force the user into device settings, or block the manual choice. Repeat the guidance in Settings → Automatic check-ins. Separate app authentication is not part of this increment. Treat non-unlock activity research as local diagnostics only until validated and authorised. Source prepared; no build requested.

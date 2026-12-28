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

## Individual and shared group messages

A single message is an independent unit of content, attachments, release policy and delivery state. Its recipient list may contain a single person or multiple people.

- **Individual:** one visible To recipient.
- **Group:** one shared email addressed to all selected recipients in the visible To field, not separate privately addressed copies or BCC. Every recipient understands who else received the same message and may reply to all.
- A person may receive multiple independently configured individual or group messages. Duplicate addresses within a single message are rejected case-insensitively; do not deduplicate across messages.
- Show the full To list in preview. Before marking a group message ready, explicitly confirm that all its recipients can see each other's email addresses. Changing recipient details invalidates the confirmation and requires a new confirmation.
- All participants in a group receive the same body and attachments. To share different information privately, create separate messages.
- Demo data model: `recipients: [{ name, email }, ...]`, subject, body, status, attachment metadata, default/custom warning and grace policy. The backend must define durable IDs, validation, authorisation, releases, retries, quotas, and safe failure handling before real use.

## Contact selection

Offer the user both **Choose from contacts** and manual entry. The prototype provides fictional, searchable example contacts and supports selecting one or several email addresses, populating blank rows without overwriting partially entered details, and skipping already selected addresses.

For production Android integration, prefer the platform contact chooser and only retrieve the name and specifically chosen email address(es) for the recipients selected by the user. No indiscriminate import, synchronisation, or broad contacts access unless a separately justified requirement is agreed. Handle missing/multiple email addresses, cancelled picks, permission denial and manual entry gracefully; confirm the visible recipient list before saving. This is a design requirement, not evidence that a particular Android contact API or permission flow has been implemented.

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

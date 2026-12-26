# SH-003 — Scheduled unattended execution

Date: 26 December 2026
Status: Passed (one-off trigger)

## Objective
Verify that Google executes a scheduled function and sends an email without an open browser or manual invocation.

## Test code
```javascript
function scheduledTest() {
    const email = Session.getEffectiveUser().getEmail();
    MailApp.sendEmail({
        to: email,
        subject: 'StillHere - Test 003',
        body: 'This email was sent automatically by Google.\n\nNo device interaction was required.\n\nExecuted at: ' + new Date().toISOString()
    });
}
function installTestTrigger() {
    const trigger = ScriptApp.newTrigger('scheduledTest')
        .timeBased().after(60000).create();
    console.log('Trigger created: ' + trigger.getUniqueId());
}
```

## Observed results (user-reported)
- Installing the trigger required another round of Google permissions.
- Installation executed successfully.
- User closed the browser and waited.
- User confirmed receipt of the automatic email at 23:36.

## Conclusion and limitations
One-off unattended execution and email delivery demonstrated without an open browser. Exact installation time and scheduling latency were not recorded. Device power-off, recurring daily execution, long-term reliability and trigger cleanup have not been tested.

## Design direction
User prefers event-driven heartbeats at any time and a daily server check using calendar-day inactivity rather than hourly thresholds. Retain full timestamps for diagnostics. Time zone and completed-day boundary semantics require explicit agreement and testing.

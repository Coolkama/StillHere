# SH-002 — Persistent heartbeat storage

Date: 26 December 2026
Status: Passed

## Objective
Persist a heartbeat timestamp across independent Apps Script executions and calculate its age.

## Procedure and code
Run recordHeartbeat, then separately run readHeartbeat.

```javascript
function recordHeartbeat() {
    const properties = PropertiesService.getScriptProperties();
    const timestamp = new Date().toISOString();
    properties.setProperty('lastHeartbeat', timestamp);
    console.log('Heartbeat recorded: ' + timestamp);
}

function readHeartbeat() {
    const properties = PropertiesService.getScriptProperties();
    const timestamp = properties.getProperty('lastHeartbeat');
    if (!timestamp) {
        console.log('No heartbeat recorded.');
        return;
    }
    const elapsed = Date.now() - new Date(timestamp).getTime();
    console.log('Last heartbeat: ' + timestamp);
    console.log('Seconds elapsed: ' + Math.floor(elapsed / 1000));
}
```

## Actual results (user-supplied execution log)
```text
23:31:21 Notice Execution started
23:31:22 Info Last heartbeat: 2026-12-26T23:30:59.548Z
23:31:22 Info Seconds elapsed: 22
23:31:22 Notice Execution completed
```

## Conclusion
A timestamp persisted between executions and its age was successfully calculated. ScriptProperties is a viable candidate for small backend state. Long-term retention, concurrent updates, access control and scheduled execution remain untested.

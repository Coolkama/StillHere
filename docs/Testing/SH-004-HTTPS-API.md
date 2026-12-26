# SH-004 — HTTPS API endpoint

Date: 26 December 2026
Status: Passed

## Objective
Verify that a user-owned Apps Script web app responds to HTTPS requests without an authenticated Google browser session.

## Code
```javascript
function doGet(e) {
    const response = {
        success: true,
        service: 'StillHere',
        version: '0.0.1',
        status: 'online',
        timestamp: new Date().toISOString()
    };
    return ContentService.createTextOutput(JSON.stringify(response))
        .setMimeType(ContentService.MimeType.JSON);
}
```

## Deployment
New web app deployment, execute as Me, access Anyone. No new permissions requested, according to user.

## Results
All three user-reported requests returned success=true, service=StillHere, version=0.0.1, status=online.

| Request | UTC timestamp |
|---|---|
| Initial | 2026-12-26T23:48:29.502Z |
| Another tab | 2026-12-26T23:49:36.937Z |
| InPrivate window | 2026-12-26T23:50:22.417Z |

## Conclusion
HTTPS JSON responses and anonymous browser access demonstrated. Changing timestamps show fresh responses. C# connectivity, POST requests, authentication and sensitive operations remain untested. Deployment URL and ID deliberately omitted. Only harmless status data is exposed; do not expose private data or mutation endpoints without authentication.

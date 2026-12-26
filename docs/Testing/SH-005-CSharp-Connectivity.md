# SH-005 — C# connectivity

Date: 26 December 2026
Status: Passed

## Objective
Verify direct HTTPS JSON access using Windows PowerShell 5.1 and standard .NET HttpClient, without a browser session or Google SDK.

## Procedure
PowerShell: `Invoke-RestMethod -Uri $url -Method Get`.

C# console application:
```csharp
using System.Text.Json;
const string url = "<deployment URL>";
using var client = new HttpClient();
var response = await client.GetAsync(url);
response.EnsureSuccessStatusCode();
var json = await response.Content.ReadAsStringAsync();
using var document = JsonDocument.Parse(json);
Console.WriteLine(JsonSerializer.Serialize(document.RootElement,
    new JsonSerializerOptions { WriteIndented = true }));
```

## Actual results (user-reported)
Both clients returned success=true, service=StillHere, version=0.0.1, status=online.
- PowerShell timestamp: 2026-12-26T23:51:10.505Z
- C# timestamp: 2026-12-26T23:54:20.541Z

## Conclusion
Standard HTTP clients can retrieve and parse the deployed endpoint's JSON response. No additional libraries or paid services required. Deployment URL omitted. POST, authentication, Android connectivity, error handling and sensitive operations remain untested.

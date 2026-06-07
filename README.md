User Permission Summary App

A WPF (.NET) application to extract and display a Salesforce user's effective permissions (feature, object, and field level) and export to Excel.

Prerequisites:
- .NET 10.0 SDK or later
- Microsoft Edge WebView2 runtime (for the embedded browser OAuth flow)

Build & Run:
1. Open the solution in Visual Studio (or from command line):

   dotnet build src\UserPermissionSummaryApp\UserPermissionSummaryApp.csproj
   dotnet run --project src\UserPermissionSummaryApp\UserPermissionSummaryApp.csproj

Notes:
- The app uses an embedded WebView2 for interactive login to obtain the session cookie (`sid`).
- No session tokens are persisted to disk.

WebView2 and runtime:
- The app uses `Microsoft.Web.WebView2` and requires the WebView2 Runtime (Edge) to be installed on the machine. Get it from https://developer.microsoft.com/microsoft-edge/webview2/

Usage:
- Enter the Salesforce instance URL (example: https://mycompany.my.salesforce.com) and click `Connect` to open the browser login.
- After signing in, the app will capture the `sid` cookie and use it as the `Authorization` header for REST calls. The `sid` is kept only in memory and not written to disk.
- Enter a username or user Id in the `Username` field and click `Load User` to load effective Feature/Object/Field permissions.
- Use the filter boxes and the show-mode to restrict rows to All/Checked/Unchecked. The highlight checkboxes enable color highlighting (green for true, red for false).
- Export creates an Excel workbook per the specified sheets and color formatting.

Troubleshooting:
- If you see build warnings about package versions, restore will pick the closest available package versions.
- Ensure .NET SDK and WebView2 runtime are installed before running.

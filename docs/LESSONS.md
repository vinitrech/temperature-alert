# Lessons

## Blazor static assets in process tests

- **Lesson:** When launching a built Blazor Web App from a test output directory, static web assets (`app.css`, `_framework/blazor.web.js`) are only served when `ASPNETCORE_ENVIRONMENT=Development` (loading the static web assets manifest) or from published output. Also avoid pinning `Urls` in `appsettings.json` when tests need to override the listen port with `ASPNETCORE_URLS`; apply the default URL as a fallback in `Program.cs` instead.
- **Why it mattered:** The dashboard host process started and served HTML with HTTP 200, but static asset requests returned empty 200 responses until the process test set `ASPNETCORE_ENVIRONMENT=Development`, and the test port was ignored while `Urls` sat in `appsettings.json`.
- **How to apply:** For Blazor process tests run against build output, set `ASPNETCORE_ENVIRONMENT=Development` and a unique `ASPNETCORE_URLS`; test the default URL as an explicit fallback check.

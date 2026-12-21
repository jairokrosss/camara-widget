# Repository guidance for coding agents

CamaraWidget is a local Windows RTSP/ONVIF monitor. Keep camera data private and preserve the following boundaries:

- Never add real camera URLs, usernames, passwords, recordings or screenshots.
- Do not replace DPAPI protection with plaintext storage.
- Keep recording and snapshot paths local to the user's machine.
- Do not add cloud telemetry or remote access without an explicit design and security review.
- Run `dotnet build src/CamaraWidget/CamaraWidget.csproj -c Release` and `dotnet test tests/CamaraWidget.Tests/CamaraWidget.Tests.csproj -c Release` on Windows after code changes.

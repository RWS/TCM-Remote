# TCMRemote

**Business automation PowerShell module for Tridion Sites Content Manager (TCM)**

TCMRemote is a binary PowerShell module on top of the Tridion Sites Content Manager **CoreService REST API v3.0**, authenticated by **Tridion Access Management**. It follows the architecture of [ISHRemote](https://github.com/RWS/ISHRemote), its Tridion Docs counterpart, and includes a **Model Context Protocol (MCP) server** so AI assistants can work with your Content Manager through the same cmdlets.

- Tridion Sites 10.1 and later (10.1.4 recommended), API generated from the Tridion Sites 10.1.4 OpenAPI specification; Tridion Sites 10.0 is not supported
- Windows PowerShell 5.1 and PowerShell 7.4+ on Windows, Linux and macOS
- Interactive browser login (OIDC + PKCE) or unattended Client Credentials
- 85 cmdlets: content creation (components and pages from JSON), items, BluePrinting, versioning, publishing, translation, workflow, taxonomy, users, groups and more
- Built-in MCP server: `Start-TcmRemoteMcpServer`

> **Status:** preview. Releases are published to the [PowerShell Gallery](https://www.powershellgallery.com/packages/TCMRemote/) by the CI workflow; see [CHANGELOG.md](CHANGELOG.md).

---

## Why TCMRemote?

| | Legacy WCF module ([tridion-powershell-modules](https://github.com/pkjaer/tridion-powershell-modules)) | TCMRemote |
|---|---|---|
| **Protocol** | WCF / SOAP CoreService | REST API v3.0 |
| **Authentication** | Windows / basic | Tridion Access Management (OIDC / OAuth2) |
| **Windows PowerShell 5.1** | ✅ | ✅ (net48) |
| **PowerShell 7.x** | ⚠️ limited | ✅ (net8.0 / net10.0) |
| **Linux / macOS** | ❌ | ✅ |
| **Unattended CI/CD** | ⚠️ hard | ✅ Client Credentials |
| **AI assistants (MCP)** | ❌ | ✅ |

---

## Installation

```powershell
# PowerShell 7.4+
Install-PSResource -Name TCMRemote -Repository PSGallery -Scope CurrentUser -Prerelease

# Windows PowerShell 5.1
[Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
Install-Module TCMRemote -Repository PSGallery -Scope CurrentUser -AllowPrerelease -Force
```

Drop `-Prerelease` / `-AllowPrerelease` once a stable version is released.

```powershell
Import-Module TCMRemote
Get-Command -Module TCMRemote, Tridion.TCMRemote
```

### Supported Tridion Sites versions

| Tridion Sites | Support |
|---|---|
| 10.1.4 | Full. The API client is generated from its OpenAPI specification. |
| 10.1.x before 10.1.4 | Supported, except features that need endpoints added in 10.1.4, such as paging with `-PageIndex` / `-PageSize`. The cmdlet help marks these features "Tridion Sites 10.1.4+". |
| 10.0 and earlier | Not supported. The REST API of 10.0 lacks endpoints the module relies on, such as search. Use the [legacy WCF module](https://github.com/pkjaer/tridion-powershell-modules) there. |

### Which binary is loaded

`TCMRemote.psm1` picks the binary that matches your PowerShell:

| PowerShell | Runtime | Module folder |
|---|---|---|
| Windows PowerShell 5.1 | .NET Framework 4.8 | `net48/` |
| PowerShell 7.4 – 7.5 | .NET 8 | `net8.0/` |
| PowerShell 7.6+ | .NET 10 | `net10.0/` |

PowerShell 7.0 – 7.3 loads `net8.0` with a warning; these versions are out of support.

### Linux and macOS

Install [PowerShell 7.4+](https://learn.microsoft.com/powershell/scripting/install/installing-powershell) and use the same `Install-PSResource` command; the module and its MCP server run unchanged. CI tests every build on Ubuntu and macOS.

- **Browser login** opens your default browser (`xdg-open` on Linux, `open` on macOS).
- **Headless machines** (servers, containers, SSH sessions without a desktop) have no browser, so use Client Credentials (`-ClientId` / `-ClientSecret`).

---

## Quick start

### Interactive login (browser)

```powershell
New-TcmSession -BaseUrl "https://tridion.example.com"
# → opens your default browser for single sign-on

Get-TcmCurrentUser
Get-TcmPublications -Title "*Example*"
```

### Unattended / CI-CD (Client Credentials)

```powershell
New-TcmSession -BaseUrl "https://tridion.example.com" `
               -ClientId "my-automation-client" `
               -ClientSecret $env:TCM_CLIENT_SECRET

Get-TcmPublications | Select-Object Title, Id
```

Never put a client secret in a script or in source control; read it from an environment variable or a secret store.

### Some examples

```powershell
# Create a folder from the server's default model
New-TcmItem -ItemType Folder -Title "Campaigns" -ContainerId "tcm:5-2-2"

# Upload an image as a multimedia component
Get-ChildItem .\images\*.png | New-TcmMultimediaComponent -FolderId "tcm:5-12-2" -SchemaId "tcm:5-8-8"

# Publish a page to two targets with high priority
Publish-TcmItem -ItemId "tcm:5-100-64" -PublishTargetId "staging", "live" -Priority High

# Send all components of a folder to translation in one job
Get-TcmItemsInContainer -ContainerId "tcm:5-12-2" | New-TcmTranslationJob -JobType PushJob -Title "Spring campaign" -AutoSend

# Finish my workflow activities
Get-TcmActivityInstance | Complete-TcmActivity -Message "Approved"

# Search with paging
Find-TcmItem -Query "campaign" -PageIndex 0 -PageSize 50

# Create a news article with metadata, then its page from a prototype page in the child publication
Get-TcmSchemaField -ItemId "tcm:4-109-8"     # field names, types and a template to fill in
$news = New-TcmComponent -FolderId "tcm:4-56-2" -SchemaId "tcm:4-109-8" -Title "We launched" `
    -Content @{ headline = "We launched"; articleBody = @(@{ subheading = "Intro"; content = "<p>Big <b>news</b>.</p>" }) } `
    -Metadata @{ standardMeta = @{ introText = "Launch announcement" } }
New-TcmPage -StructureGroupId "tcm:5-70-4" -Title "We launched" -PrototypePageId "tcm:5-242-64" -ComponentId $news.Id -ReplaceExisting

# Find components by field value
Find-TcmItem -SchemaId "tcm:4-109-8" -FieldName headline -FieldValue "launch*" -ContainerId "tcm:0-4-1"
```

Every cmdlet has help with examples: `Get-Help New-TcmTranslationJob -Examples`.

---

## Cmdlet reference

| Area | Cmdlets |
|---|---|
| **Session** | `New-TcmSession`, `Get-TcmSession`, `Test-TcmSession`, `Remove-TcmSession`, `Get-TcmApiClient` |
| **System** | `Get-TcmSystemInfo` (`-Health`, `-Capabilities`) |
| **Content** | `Get-TcmSchemaField`, `New-TcmComponent`, `Get-TcmItemField`, `Set-TcmItemField`, `New-TcmPage`, `Get-TcmPageContent`, `Set-TcmPageContent` |
| **Items** | `Get-TcmItem`, `New-TcmItem`, `Set-TcmItem`, `Remove-TcmItem`, `Test-TcmItem`, `Copy-TcmItem`, `Move-TcmItem`, `Find-TcmItem`, `Get-TcmDefaultModel`, `Get-TcmItemsInContainer` |
| **Relationships** | `Get-TcmItemUses`, `Get-TcmItemUsedBy`, `Get-TcmDependencyGraph` |
| **Versioning** | `Invoke-TcmCheckOut`, `Invoke-TcmCheckIn`, `Undo-TcmCheckOut`, `Get-TcmItemHistory`, `Restore-TcmItemVersion`, `Get-TcmLockedItem` |
| **BluePrint** | `Get-TcmBluePrintHierarchy`, `Invoke-TcmLocalize`, `Invoke-TcmUnlocalize`, `Invoke-TcmPromote`, `Invoke-TcmDemote` |
| **Multimedia** | `New-TcmMultimediaComponent`, `Get-TcmItemBinary` |
| **Publications** | `Get-TcmPublications`, `Get-TcmPublication`, `New-TcmPublication`, `Get-TcmPublicationTarget` |
| **Publishing** | `Publish-TcmItem`, `Unpublish-TcmItem`, `Get-TcmPublishTransaction`, `Remove-TcmPublishTransaction`, `Get-TcmPublishInfo`, `Test-TcmItemPublished`, `Get-TcmPublishUrl` |
| **Translation** | `New-TcmTranslationJob`, `Get-TcmTranslationJob`, `Get-TcmTranslationJobItem`, `Send-TcmTranslationJob`, `Restart-TcmTranslationJob`, `Copy-TcmTranslationJob`, `Remove-TcmTranslationJob`, `Get-TcmTranslationInfo` |
| **Workflow** | `Get-TcmActivityInstance`, `Start-TcmActivity`, `Complete-TcmActivity`, `Restart-TcmActivity`, `Set-TcmActivityAssignee`, `Start-TcmWorkflow`, `Stop-TcmProcess`, `Get-TcmProcessDefinition`, `Get-TcmApprovalStatus` |
| **Taxonomy** | `Get-TcmCategory`, `Get-TcmKeyword`, `Get-TcmClassifiedItem`, `Set-TcmItemClassification` |
| **Users & groups** | `Get-TcmCurrentUser`, `Get-TcmUser`, `New-TcmUser`, `Set-TcmUser`, `Enable-TcmUser`, `Disable-TcmUser`, `Get-TcmGroup`, `New-TcmGroup` |
| **Application data** | `Get-TcmApplicationData`, `Set-TcmApplicationData`, `Remove-TcmApplicationData`, `Get-TcmApplicationSettings`, `Set-TcmApplicationSettings`, `Remove-TcmApplicationSettings` |
| **MCP** | `Start-TcmRemoteMcpServer` (see below) |

All write cmdlets support `-WhatIf` and `-Confirm`. Every cmdlet takes an optional `-TcmSession`; when omitted, the session created by the last `New-TcmSession` is used.

### Coming from the legacy WCF module

| Legacy | TCMRemote |
|---|---|
| `Get-TridionItem`, `Test-TridionItem`, `Remove-TridionItem`, `Save-TridionItem` | `Get-TcmItem`, `Test-TcmItem`, `Remove-TcmItem`, `Set-TcmItem` |
| `New-TridionItem -ItemType -Name -Parent` | `New-TcmItem -ItemType -Title -ContainerId` (aliases `-Name`, `-Parent`) |
| `Get-TridionPublication -Title -PublicationType` | `Get-TcmPublications -Title -PublicationType` |
| `New-TridionPublication -Parent` | `New-TcmPublication -ParentPublicationId` |
| `Get-TridionPublicationTarget -Title` | `Get-TcmPublicationTarget -Title` |
| `Publish-TridionItem -Priority`, `Unpublish-TridionItem` | `Publish-TcmItem -Priority`, `Unpublish-TcmItem` |
| `Get-TridionPublishTransaction`, `Remove-TridionPublishTransaction` | `Get-TcmPublishTransaction`, `Remove-TcmPublishTransaction` |
| `Get-TridionUser`, `New-TridionUser -MemberOf`, `Disable-TridionUser`, `Enable-TridionUser` | `Get-TcmUser`, `New-TcmUser -MemberOf`, `Disable-TcmUser`, `Enable-TcmUser` |
| `New-TridionUser -MakeAdministrator` | `New-TcmUser -MemberOf <System Administrator group id>` |
| `Get-TridionGroup`, `New-TridionGroup -MemberOf -Scope` | `Get-TcmGroup`, `New-TcmGroup -MemberOf -Scope` |
| `Get-TridionApplicationData`, `Set-TridionApplicationData`, `Remove-TridionApplicationData` | `Get-TcmApplicationData`, `Set-TcmApplicationData`, `Remove-TcmApplicationData` |

Content Delivery and Alchemy cmdlets of the legacy module are out of scope.

---

## MCP server

TCMRemote includes a client-side [Model Context Protocol](https://modelcontextprotocol.io) server over stdio. Your MCP client (VS Code, Claude Code, Claude Desktop, …) starts a hidden `pwsh` process; every TCMRemote cmdlet becomes an MCP tool, and the model calls `New-TcmSession` once before the other tools. Requires PowerShell 7.4+.

**VS Code** (`.vscode/mcp.json`) or any client that uses the same format:

```json
{
  "servers": {
    "TcmRemoteMcpServer": {
      "type": "stdio",
      "command": "pwsh",
      "args": ["-NoProfile", "-Command", "& { Import-Module TCMRemote; Start-TcmRemoteMcpServer }"]
    }
  }
}
```

**Claude Desktop** (`%APPDATA%\Claude\claude_desktop_config.json` on Windows, `~/Library/Application Support/Claude/claude_desktop_config.json` on macOS):

```json
{
  "mcpServers": {
    "tcmremote": {
      "command": "pwsh",
      "args": ["-NoProfile", "-Command", "Import-Module TCMRemote; Start-TcmRemoteMcpServer"]
    }
  }
}
```

**Claude Code**:

```shell
claude mcp add tcmremote -- pwsh -NoProfile -Command "Import-Module TCMRemote; Start-TcmRemoteMcpServer"
```

On Windows, nested quotes in these commands are easy to get wrong. A small launcher script avoids that: put the `Import-Module` and `Start-TcmRemoteMcpServer` lines in, for example, `Start-TcmRemoteMcp.ps1`, and register `pwsh -NoProfile -File C:\path\Start-TcmRemoteMcp.ps1`. The script can also create the session up front with `New-TcmSession` and Client Credentials read from a secret store, so the model never sees them.

Then ask, for example:
- *"Connect to https://tridion.example.com and list the publications that are not yet localized from 100 Master."*
- *"Create a news article about our product launch in the News folder of 200 Example Content, with an intro text in the metadata, and a page for it in the News structure group of 400 Example Site, based on the existing news article page."*

For content creation the model follows the steps in the server instructions:
1. It reads the schema with `Get-TcmSchemaField`, which returns field names, types and a template to fill in.
2. It creates the component with `New-TcmComponent -Content <JSON> -Metadata <JSON>`.
3. It creates the page with `New-TcmPage -PrototypePageId ... -ReplaceExisting`, which copies an existing page and puts the new component in place of its example component.

What the model gets back:
- Every tool describes its parameters.
- A single result, such as an item, a schema description or page content, comes back as JSON with all properties. Several results come back as a table.
- Warnings, for example about field names the schema doesn't know, are included in the result.

Options:

- `-CmdletsToRegister` limits the tools, for example to read-only cmdlets.
- `-CmdletsToRegisterFullLoad` adds the full syntax and examples to the descriptions of more tools. The default covers `Get-Help`, `New-TcmSession` and the content tools `Get-TcmSchemaField`, `New-TcmComponent`, `Set-TcmItemField`, `New-TcmPage` and `Find-TcmItem`. Every other tool still gets its parameter schema. More full-load tools use more tokens but help smaller models.
- `-LogFilePath` writes a JSON-lines log. Nothing is ever logged to the console, because stdout carries the protocol.

**Troubleshooting:**
- *TcmSession is null*: `New-TcmSession` did not succeed, so there is no session yet. Ask the model to connect again. If it keeps failing, check that the Content Manager URL opens in your browser; a VPN that is not connected looks like a timeout.
- *The server does not start or times out*: run the same `pwsh` command in a terminal to see errors. Pass `-LogFilePath "$env:TEMP\TcmRemoteMcpServer.log"` to log every request.
- *Old tools after an update*: restart the MCP client. It keeps the server process, and therefore the loaded module, running. While it runs, the module DLLs are locked, so a local `dotnet build` cannot replace them.

**Safety:**
- The MCP server runs with **your** permissions.
- Destructive tools are marked with `destructiveHint`, and the server instructions tell the model to ask for confirmation first.
- Prompts are disabled, because stdin carries the protocol. So review what your client approves, and use an account with the least privileges your task needs.

---

## Authentication

TCMRemote authenticates through **Tridion Access Management**, the OIDC / OAuth2 server of Tridion Sites. The implementation follows the Access Management R&D desktop client.

### Browser flow (default)

1. TCMRemote discovers the Access Management URL from `/api/v1.0/system/capabilities`, unless you pass `-AccessManagementUrl`.
2. An Authorization Code + PKCE request opens your system browser.
3. A loopback listener on `http://127.0.0.1:<random-port>` receives the callback, then the browser shows the Access Management *logged in* page.
4. Access and refresh tokens are cached in memory per client and Access Management URL; `Remove-TcmSession` clears them.

The OIDC client (default `Tridion_Sites_Desktop_Client`, override with `-BrowserClientId`) must allow `http://127.0.0.1` loopback redirect URIs.

### Client Credentials flow

For CI/CD pipelines and scheduled tasks. The client must be registered in Access Management with the `client_credentials` grant.

### Self-signed certificates

`-IgnoreSslErrors` skips TLS certificate validation for that session only. Use it for development servers only.

---

## Building from source

**Prerequisites:**
- .NET SDK 10 (builds `net8.0` and `net10.0`).
- .NET Framework 4.8 Developer Pack for `net48` (Windows only).
- PowerShell 7.4+ (`pwsh`).
- Windows PowerShell 5.1 (`powershell.exe`), used for manifest generation.

```powershell
dotnet build Source/TCMRemote/TCMRemote.sln                          # Debug
dotnet build Source/TCMRemote/TCMRemote.sln --configuration Release  # Release + manifest + local package
Import-Module ./Source/TCMRemote/Tridion.TCMRemote/bin/Debug/TCMRemote/TCMRemote.psd1 -Force
```

Pass `-p:SkipLocalPowerShellModule=true` to skip creating the local test package repository.

### Updating the API client

The typed client in `Tridion.TCMRemote.OpenApiTCM30` is generated by NSwag at build time from `OpenApiTCM30.json`. To move to a newer Tridion Sites version:
1. Download `openapi.json` from `https://<your-cm>/ui/api-docs/openapi.json`.
2. Normalize it:

```powershell
pwsh Source/Tools/Update-OpenApiTCM30.ps1 -SourcePath .\openapi.json -SitesVersion 10.1.4
```

---

## Testing

Tests use [Pester 5](https://pester.dev/).

- **Serverless** tests need no server, for example the MCP server tests:

  ```powershell
  Invoke-Pester -Path Source/TCMRemote/Tridion.TCMRemote/Scripts/Public -Tag Serverless -Output Detailed
  ```

- **Live** tests sit next to each cmdlet (`Cmdlets/**/*.Tests.ps1`) and need a Tridion Sites server. Each file dot-sources `TCMRemote.PesterSetup.ps1`, which creates one session from these environment variables:

  | Environment variable | Purpose |
  |---|---|
  | `TCM_BASE_URL` | Root URL of the Content Manager |
  | `TCM_CLIENT_ID` / `TCM_CLIENT_SECRET` | Client Credentials; when empty, the browser login is used |
  | `TCM_ACCESS_MANAGEMENT_URL` | Optional, skips discovery |

  Put server-specific overrides in `TCMRemote.PesterSetup.Debug.ps1` (git-ignored). Start with `Cmdlets/_TestEnvironment/TestPrerequisite.Tests.ps1`.

- Most live tests only read. `Cmdlets/Content/TcmContent.Tests.ps1` writes: it creates a news component and two pages on the DXA example site, checks them, and removes them again. Its test data (`$tcmItemId_NewsFolder`, `$tcmItemId_NewsArticleSchema`, `$tcmItemId_NewsPrototypePage`, …) is defined in `TCMRemote.PesterSetup.ps1`; override it for a site that is not the DXA example site. To skip writing, exclude its tag: `Invoke-Pester -Path Source/TCMRemote/Tridion.TCMRemote/Cmdlets -ExcludeTag Create`.

---

## Publishing to the PowerShell Gallery

`.github/workflows/continuous-integration.yml` runs four jobs:
- **build**, on every push: builds, lints and runs the serverless tests on Windows.
- **cross-platform**, on every push: imports the module and runs the serverless tests on Linux and macOS.
- **live**, for pushes and pull requests to `develop`: runs the live tests when the `TCM_*` secrets exist, including the content tests that create and remove items.
- **publish**, on pushes to `develop` after the other jobs succeeded: publishes based on the commit message. It runs in the `psgallery` environment; add required reviewers to it under *Settings → Environments → psgallery*, so that every publish waits for approval.

| Commit message contains | Result |
|---|---|
| `[PublishToPSGalleryAsPreview]` | Publishes `1.0.0-previewNNN`, where NNN is the CI run number |
| `[PublishToPSGalleryAsRelease]` | Publishes `1.0.0` |

When the Content Manager is not reachable from GitHub-hosted runners, for example because its endpoints are IP-allowlisted, leave the `TCM_*` secrets unset. The live job then skips the live tests with a warning and still publishes. Run the live tests locally before you push a publish commit:

```powershell
$env:TCM_BASE_URL = 'https://<your-cm>'; $env:TCM_CLIENT_ID = '<client id>'; $env:TCM_CLIENT_SECRET = '<client secret>'
dotnet build Source/TCMRemote/TCMRemote.sln
Invoke-Pester -Path Source/TCMRemote/Tridion.TCMRemote/Cmdlets, Source/TCMRemote/Tridion.TCMRemote/Scripts/Public -Output Detailed  # PowerShell 7
powershell.exe -NoProfile -Command "Import-Module Pester -MinimumVersion 5.0; Invoke-Pester -Path Source/TCMRemote/Tridion.TCMRemote/Cmdlets -Output Detailed"  # Windows PowerShell 5.1, which ships Pester 3.4
```

To run the live tests in CI against a private Content Manager, use a self-hosted runner that can reach it, or GitHub larger runners with static IP addresses. Allowlisting the IP ranges of GitHub-hosted runners is not recommended: they span much of Azure and change often.

A successful publish creates the git tag `v<version>`.

Release flow:
1. Merge the work into `develop`.
2. Run the live tests locally (see above).
3. Push a commit with `[PublishToPSGalleryAsPreview]` and approve the publish job. This publishes `1.0.0-previewNNN`.
4. Install the preview with `Install-PSResource TCMRemote -Prerelease` and test it in Windows PowerShell 5.1, PowerShell 7 and your MCP client. Fix and publish another preview as often as needed.
5. Push a commit with `[PublishToPSGalleryAsRelease]` and approve it. This publishes `1.0.0`.
6. Raise `Major`, `Minor` or `Patch` in `Source/TCMRemote/Directory.Build.props` for the next version; the Gallery does not accept a version twice. Repository secret `NUGET_API_KEY` must hold a PowerShell Gallery API key scoped to `TCMRemote`. The version is set in `Source/TCMRemote/Directory.Build.props`.

---

## Contributing

Pull requests are welcome:
- Follow the [Strongly Encouraged Development Guidelines](https://learn.microsoft.com/powershell/scripting/developer/cmdlet/strongly-encouraged-development-guidelines).
- Write XML doc comments with examples on every cmdlet. They produce `Get-Help` and the MCP tool descriptions.
- Support `-WhatIf` / `-Confirm` on write cmdlets.
- Derive new REST cmdlets from `TcmApiCmdlet`.
- Name parameters in the singular (`-ItemId`, not `-ItemIds`).
- Add Pester tests next to the cmdlet.

---

## License

Apache 2.0, see [LICENSE](LICENSE).

Copyright © 2024–2026 RWS Holdings plc including its subsidiaries and affiliated companies.

## Related projects

| Project | Description |
|---|---|
| [ISHRemote](https://github.com/RWS/ISHRemote) | PowerShell automation and MCP server for Tridion Docs Content Manager |
| [tridion-powershell-modules](https://github.com/pkjaer/tridion-powershell-modules) | Legacy WCF CoreService-based Tridion Sites PowerShell modules |

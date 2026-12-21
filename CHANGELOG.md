# Changelog

All notable changes to TCMRemote are listed here. Releases are published to the [PowerShell Gallery](https://www.powershellgallery.com/packages/TCMRemote/).

## 1.0.0 (preview)

First public release.

### Platform

- Binary module for Windows PowerShell 5.1 (`net48`), PowerShell 7.4–7.5 (`net8.0`) and PowerShell 7.6+ (`net10.0`), on Windows, Linux and macOS.
- REST API client generated from the Tridion Sites 10.1.4 OpenAPI specification (CoreService REST API v3.0). `Source/Tools/Update-OpenApiTCM30.ps1` normalizes newer specifications.
- `System.Management.Automation` is no longer shipped inside the module. On PowerShell 7 the module no longer ships `System.Text.Json` either.

### Authentication

- Tridion Access Management integration follows the Access Management R&D desktop client:
  - Client Credentials no longer requests identity scopes.
  - Refresh tokens are redeemed with their client id.
  - Tokens are cached per client and Access Management URL, so different servers no longer share a token.
  - After a browser login, the Access Management *logged in* page is shown.
- `Remove-TcmSession` clears the cached tokens, so the next `New-TcmSession` signs in again.
- `-IgnoreSslErrors` now works on PowerShell 7 and affects only that session. Previously it changed process-wide `ServicePointManager` settings, which PowerShell 7 ignores.
- Windows PowerShell 5.1: every assembly shipped in `net48/` is now resolved from the module folder whatever version is requested. This fixes `Could not load file or assembly 'System.Buffers, Version=4.0.3.0'` on the first token request.

### MCP server

- A session created by `New-TcmSession` is also stored globally, aligned with ISHRemote. Before this change, a session created through the MCP server, or inside any function or script module, was gone on the next call.
- `Start-TcmRemoteMcpServer` exposes every cmdlet as a Model Context Protocol tool over stdio, for VS Code, Claude Code, Claude Desktop and other MCP clients. Includes server instructions with Tridion Sites concepts and tool annotations that mark read-only and destructive tools.

### New cmdlets

- Translation: `New-TcmTranslationJob`, `Get-TcmTranslationJob`, `Get-TcmTranslationJobItem`, `Send-TcmTranslationJob`, `Restart-TcmTranslationJob`, `Copy-TcmTranslationJob`, `Remove-TcmTranslationJob`, `Get-TcmTranslationInfo`
- BluePrint: `Get-TcmBluePrintHierarchy`, `Invoke-TcmLocalize`, `Invoke-TcmUnlocalize`, `Invoke-TcmPromote`, `Invoke-TcmDemote`
- Workflow: `Start-TcmActivity`, `Complete-TcmActivity`, `Restart-TcmActivity`, `Set-TcmActivityAssignee`, `Start-TcmWorkflow`, `Stop-TcmProcess`, `Get-TcmProcessDefinition`, `Get-TcmApprovalStatus`
- Items and versioning: `Get-TcmDefaultModel`, `Get-TcmDependencyGraph`, `Get-TcmLockedItem`, `Restore-TcmItemVersion`
- Multimedia: `New-TcmMultimediaComponent`, `Get-TcmItemBinary`
- Publishing: `Get-TcmPublishInfo`, `Test-TcmItemPublished`, `Get-TcmPublishUrl`
- Taxonomy: `Get-TcmCategory`, `Get-TcmKeyword`, `Get-TcmClassifiedItem`, `Set-TcmItemClassification`
- Application data: `Get-TcmApplicationData`, `Set-TcmApplicationData`, `Remove-TcmApplicationData`
- System: `Get-TcmSystemInfo`

### Changed cmdlets (parity with the legacy WCF module)

- `New-TcmItem -ItemType -Title -ContainerId` creates an item from the server's default model.
- `Find-TcmItem` is rebuilt with `-ContainerId`, `-ItemType`, and paging through `-PageIndex` / `-PageSize`.
- `Publish-TcmItem` / `Unpublish-TcmItem`:
  - accept several items and targets (ids or purposes);
  - send pipeline input as one request;
  - take `-Priority`, and `Publish-TcmItem` also takes `-DeployAt`.
- `Get-TcmPublications -Title -PublicationType`, `Get-TcmPublicationTarget -Title` and `Get-TcmPublishTransaction -TransactionId` are new.
- `New-TcmUser -MemberOf`, `New-TcmGroup -MemberOf -Scope` and `New-TcmPublication -ParentPublicationId` are new.
- Item, user and transaction id parameters accept pipeline input through an `Id` property.

### Breaking changes

- `Enable-TcmUser` and `Disable-TcmUser` write the user to the pipeline only with `-PassThru`.

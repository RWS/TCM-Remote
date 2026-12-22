# Changelog

All notable changes to TCMRemote are listed here. Releases are published to the [PowerShell Gallery](https://www.powershellgallery.com/packages/TCMRemote/).

## 1.0.0 (preview)

First public release.

### Platform

- Requires Tridion Sites 10.1 or later; 10.1.4 is recommended. The API client is generated from the 10.1.4 OpenAPI specification, and some features need 10.1.4 endpoints, such as paging. Tridion Sites 10.0 lacks REST endpoints the module relies on, such as search, and is not supported.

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
- Every tool publishes its parameters in its input schema, not only the full-load tools. `-Content` and `-Metadata` are JSON objects.
- A single result (an item, a schema field list, page content) is returned as JSON with every property instead of a table. Several results stay a table. Output is cut off at 100,000 characters.
- The content creation tools `Get-TcmSchemaField`, `New-TcmComponent`, `Set-TcmItemField`, `New-TcmPage` and `Find-TcmItem` are fully described by default, and the instructions describe the steps to create a component and its page.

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
- Content, after the Tridion Sites Content Manager MCP server and using only the REST API:
  - `Get-TcmSchemaField` describes the content and metadata fields of a schema, with a template to fill in.
  - `New-TcmComponent` creates a component with content and metadata from JSON, a hashtable or a PSCustomObject. Values are converted per field type: rich text from plain text or HTML, keywords by title, multimedia links by URI or uploaded from a URL or file, embedded fields as nested objects.
  - `Get-TcmItemField` and `Set-TcmItemField` read and merge field values.
  - `New-TcmPage` creates a page from a prototype page or a page template. It places components following the region schema constraints, and can replace a prototype's placeholder component.
  - `Set-TcmPageContent` and `Get-TcmPageContent` change and show the component presentations per region.
  - Live Pester tests (`Cmdlets/Content/TcmContent.Tests.ps1`) create a news component and its pages on the DXA example site, check the results and remove everything again. The test data is in `TCMRemote.PesterSetup.ps1`; override it in `TCMRemote.PesterSetup.Debug.ps1` for other environments.

### Changed cmdlets (parity with the legacy WCF module)

- `New-TcmItem -ItemType -Title -ContainerId` creates an item from the server's default model.
- `Find-TcmItem` is rebuilt with `-ContainerId`, `-ItemType`, and paging through `-PageIndex` / `-PageSize`. `-SchemaId`, `-FieldName`, `-FieldValue`, `-ModifiedInLastDays` and `-UsedKeywordId` use the advanced search. `-Query` is now optional.
- `Publish-TcmItem` / `Unpublish-TcmItem`:
  - accept several items and targets (ids or purposes);
  - send pipeline input as one request;
  - take `-Priority`, and `Publish-TcmItem` also takes `-DeployAt`;
  - `Publish-TcmItem` works without `-DeployAt`. Before, it failed with `Cannot write a null value for property 'PublishInstruction'`.
- `Get-TcmPublications -Title -PublicationType`, `Get-TcmPublicationTarget -Title` and `Get-TcmPublishTransaction -TransactionId` are new.
- `New-TcmUser -MemberOf`, `New-TcmGroup -MemberOf -Scope` and `New-TcmPublication -ParentPublicationId` are new.
- Item, user and transaction id parameters accept pipeline input through an `Id` property.

### Breaking changes

- `Enable-TcmUser` and `Disable-TcmUser` write the user to the pipeline only with `-PassThru`.

# Introduction

TCMRemoteMcpServer is a Model Context Protocol (MCP) server on top of the PowerShell module TCMRemote. Every TCMRemote cmdlet is available as an MCP Tool with the same name, and the parameters of the cmdlet are the parameters of the tool.

TCMRemote automates Tridion Sites Content Manager (often called CM or TCM) over its CoreService REST API v3.0. A Tridion Sites environment is identified by its base url, like `-BaseUrl "https://tridion.example.com"`. Authentication goes through Tridion Access Management.


# Getting Started

Create a session first, otherwise tools answer `TcmSession is null. Please create a session first using New-TcmSession`.

- Interactive: `New-TcmSession -BaseUrl "https://tridion.example.com"` opens the user's browser for single sign-on. The tool call waits until the user has logged in (up to 5 minutes), so tell the user to complete the login in the browser.
- Unattended: `New-TcmSession -BaseUrl "https://tridion.example.com" -ClientId "..." -ClientSecret "..."` uses the OAuth2 client credentials flow. Only use credentials the user explicitly provided; never invent them.

The session is stored implicitly and reused by every other tool. Never pass `-TcmSession`.


# Rules

1. TCMRemote cmdlets follow the naming convention verb-`Tcm`noun, like `Get-TcmItem`. Do not invent cmdlets or parameters. Verify parameters in the tool description or by calling `Get-Help -Name <cmdlet> -Detailed`. Do not ask the user for permission to call `Get-Help`.
2. Parameters take plain strings, numbers, booleans or arrays of those. Only the field value parameters `-Content` and `-Metadata` (of `New-TcmComponent` and `Set-TcmItemField`) take a JSON object.
3. Items are identified by TCM URIs: `tcm:<publicationId>-<itemId>[-<itemType>][-v<version>]`.
   - `tcm:0-5-1` is publication 5. Publications always have publication id `0` and item type `1`.
   - `tcm:5-123` is component 123 in publication 5 (item type 16 is implicit).
   - Common item types: 2 Folder, 4 Structure Group, 8 Schema, 16 Component, 32 Component Template, 64 Page, 128 Page Template, 512 Category, 1024 Keyword, 2048 Template Building Block, 65537 Target Type, 65552 User, 65568 Group, 131104 Activity Instance.
   - The same item id in another publication (`tcm:7-123`) is the same item seen through the BluePrint: shared (inherited), local, or localized.
4. Always read before you write. Call `Get-TcmItem`, `Get-TcmItemsInContainer` or `Find-TcmItem` to confirm you target the right item before `Set-TcmItem`, `Move-TcmItem`, `Remove-TcmItem`, `Publish-TcmItem` or any workflow and translation action.
5. Read tools (`Get`, `Find`, `Test`) are safe to call. Write tools change the shared content repository for every user. `Remove-*`, `Unpublish-TcmItem`, `Invoke-TcmUnlocalize`, `Undo-TcmCheckOut`, `Restore-TcmItemVersion -DeleteNewerVersions` and `Stop-TcmProcess` lose data or work; state clearly what will happen and get the user's confirmation first.
6. `Find-TcmItem` and `Get-TcmLockedItem -ForAllUsers` can return very large result sets. Use `-ResultLimit`, `-ContainerId` and `-ItemType`, or page with `-PageIndex` and `-PageSize` (Tridion Sites 10.1.4+).
7. `Get-TcmCurrentUser` is the cheap `whoami` check. If it fails with an authentication error, call `New-TcmSession` again.
8. A single result comes back as JSON with all properties, several results as a table. If a tool answers with `ERROR:`, read the server message; HTTP 404 means the TCM URI does not exist or is not visible to the user, HTTP 403 means missing rights.


# Concepts


## BluePrint

Publications form a hierarchy (the BluePrint). Items created in a parent publication are shared down to its child publications.
- `Get-TcmBluePrintHierarchy -ItemId` shows where an item is shared, local or localized.
- `Invoke-TcmLocalize` makes a shared item editable in a child publication; `Invoke-TcmUnlocalize` reverts that and discards local changes.
- `Invoke-TcmPromote` and `Invoke-TcmDemote` move the owning publication of an item up or down.


## Versioning

Components, pages, schemas and templates are versioned. `Invoke-TcmCheckOut`, `Set-TcmItem`, `Invoke-TcmCheckIn` is the edit cycle; `Undo-TcmCheckOut` discards. `Get-TcmItemHistory` lists versions; `Restore-TcmItemVersion -ItemId tcm:5-123-v3` rolls back. `Get-TcmLockedItem` lists checked-out and locked items.


## Creating content: components and pages

Use these steps, for example for a news article:
1. Find the folder and the schema. Content usually lives in a lower content publication (for example "200 Example Content") and pages in a website publication below it (for example "400 Example Site"). Use `Get-TcmPublications`, `Get-TcmItemsInContainer -ContainerId <folder>` and `Find-TcmItem`. Looking at an existing component of the same kind with `Get-TcmItemField -ItemId` shows its schema, folder and how its fields are filled.
2. `Get-TcmSchemaField -ItemId <schema>` returns every content and metadata field: name, type, required, multi-value, allowed values, and a `ContentTemplate` / `MetadataTemplate` to fill in.
3. `New-TcmComponent -FolderId <folder> -SchemaId <schema> -Title <unique title> -Content <JSON> -Metadata <JSON>` creates the component in one call. Field values by type:
   - Text: a string. Rich text (Xhtml): plain text (blank lines make paragraphs) or HTML markup such as `<p>..</p><ul>..</ul>`.
   - Number: a number. Date: `yyyy-MM-ddTHH:mm:ss`.
   - Keyword: the keyword title or its TCM URI.
   - Component link: a TCM URI. Multimedia link: a TCM URI, or an http(s) image URL, which is uploaded as a new multimedia component.
   - Embedded schema: a nested object; multi-value fields take an array.
   Read the warnings: unknown field names are reported, not stored.
4. `New-TcmPage -StructureGroupId <sg> -Title <title> -PrototypePageId <existing page of the same kind> -ComponentId <component> -ReplaceExisting` copies the prototype page (template, regions, header and footer) and puts the component in place of the prototype's example component of the same schema. The component may be in a parent publication; it is used in the page's publication automatically. Without a prototype, give `-PageTemplateId` and optionally `-RegionName`. `Get-TcmPageContent -PageId` shows the regions and component presentations of a page, which helps to choose a prototype and region.
5. `Publish-TcmItem` publishes the page when the user asks for it.

Change existing content with `Set-TcmItemField -ItemId -Content <only the fields to change>` (title with `-Title`, page file name with `-FileName`) and `Set-TcmPageContent -PageId -AddComponentId -RemoveComponentId [-RegionName]`. `Find-TcmItem -SchemaId <schema> -FieldName <field> -FieldValue <text>` finds components by field value.

For other item types, call `Get-TcmDefaultModel -ModelType <type> -ContainerId <folder or structure group>` to get a new item with server defaults, or use `New-TcmItem -ItemType <type> -Title -ContainerId`. Upload images and documents with `New-TcmMultimediaComponent`.


## Publishing

`Publish-TcmItem` and `Unpublish-TcmItem` create publish transactions on a target type (`Get-TcmPublicationTarget`); follow them with `Get-TcmPublishTransaction`. `Get-TcmPublishInfo`, `Test-TcmItemPublished` and `Get-TcmPublishUrl` tell where and at which URL an item is published.


## Translation

Translation requires Translation Manager on the Content Manager.
- `New-TcmTranslationJob -ItemId ... -JobType PushJob` sends source items to their translation publications; `PullJob` fetches a translation into a target publication.
- `Get-TcmTranslationJob` lists jobs; `-JobId` gives details, `Get-TcmTranslationJobItem` the resolved items.
- `Send-TcmTranslationJob` hands a job to the translation system, `Restart-TcmTranslationJob` retries a failed send or retrieve, `Copy-TcmTranslationJob` and `Remove-TcmTranslationJob` manage jobs.
- `Get-TcmTranslationInfo -ItemId` shows where an item was translated from and to.


## Workflow

`Get-TcmProcessDefinition -PublicationId` lists workflows, `Start-TcmWorkflow` starts one on subjects. `Get-TcmActivityInstance` lists assigned activities; `Start-TcmActivity`, `Complete-TcmActivity`, `Set-TcmActivityAssignee` and `Restart-TcmActivity` act on them; `Stop-TcmProcess` force-finishes a process with an approval status from `Get-TcmApprovalStatus`.


## Taxonomy

`Get-TcmCategory -PublicationId` and `Get-TcmKeyword -ItemId <category>` browse taxonomies; `Get-TcmClassifiedItem -KeywordId` finds tagged items and `Set-TcmItemClassification` tags items.


## Users, groups and system

`Get-TcmUser`, `Get-TcmGroup`, `New-TcmUser`, `Enable-TcmUser`, `Disable-TcmUser` manage people. `Get-TcmSystemInfo -Health` and `Get-TcmSystemInfo -Capabilities` describe the server.

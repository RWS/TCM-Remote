<#
.SYNOPSIS
Normalizes a Tridion Sites Content Manager REST API (v3.0) Swagger 2.0 document into
Source/TCMRemote/Tridion.TCMRemote.OpenApiTCM30/OpenApiTCM30.json so NSwag can regenerate
the typed client.

.DESCRIPTION
Tridion Sites publishes the CoreService REST v3.0 contract in two places:
  * https://<cm-host>/api/swagger/docs/v3.0         (basePath /api, paths /v3.0/...)
  * https://<cm-host>/ui/api-docs/openapi.json      (Experience Space BFF copy:
                                                     basePath /ui, paths /api/v3.0/...)
TCMRemote talks to <BaseUrl>/api with a bearer token, so the generated client must keep
basePath /api and paths /v3.0/... regardless of which copy you download.

This script:
  1. Rewrites basePath to /api and strips a leading /api from every path.
  2. Replaces the host with an anonymized placeholder.
  3. Removes the '$type' property that newer NSwag-produced documents (Sites 10.1.4+)
     redeclare inside each derived schema's allOf block. '$type' is the discriminator and
     must only live on the root schema, otherwise NSwag generates a hiding property that
     breaks polymorphic (de)serialization of IdentifiableObject and friends.
  4. Re-adds the Access Management OAuth2 security definition (bearer via client credentials).

Requires PowerShell 7.2+ (System.Text.Json.Nodes).

.PARAMETER SourcePath
Path to the downloaded Swagger 2.0 JSON document.

.PARAMETER DestinationPath
Target file, defaults to the OpenApiTCM30.json used by the NSwag OpenApiReference.

.PARAMETER SitesVersion
Tridion Sites product version the document was taken from, stored as info.x-tridion-sites-version.

.EXAMPLE
./Source/Tools/Update-OpenApiTCM30.ps1 -SourcePath ~/Downloads/openapi.json -SitesVersion 10.1.4
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)]
    [string]$SourcePath,
    [string]$DestinationPath = (Join-Path $PSScriptRoot '..\TCMRemote\Tridion.TCMRemote.OpenApiTCM30\OpenApiTCM30.json'),
    [string]$SitesVersion = 'unknown'
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

$json = [System.IO.File]::ReadAllText((Resolve-Path $SourcePath).Path)
$doc = [System.Text.Json.Nodes.JsonNode]::Parse($json)

if ([string]$doc['swagger'] -ne '2.0') {
    throw "Only Swagger 2.0 documents are supported, found swagger[$($doc['swagger'])] openapi[$($doc['openapi'])]"
}

# 1. basePath and paths
$doc['basePath'] = '/api'
$doc['host'] = 'tridion.example.com'
$oldPaths = $doc['paths'].AsObject()
$newPaths = [System.Text.Json.Nodes.JsonObject]::new()
$pathNames = @($oldPaths | ForEach-Object { $_.Key })
foreach ($name in $pathNames) {
    $node = $oldPaths[$name]
    [void]$oldPaths.Remove($name)
    $newName = if ($name.StartsWith('/api/')) { $name.Substring(4) } else { $name }
    $newPaths[$newName] = $node
}
$doc['paths'] = $newPaths

# 3. strip '$type' from derived schemas
$removed = 0
foreach ($entry in @($doc['definitions'].AsObject())) {
    $schema = $entry.Value
    $allOf = $schema['allOf']
    if ($null -eq $allOf) { continue }
    foreach ($part in $allOf.AsArray()) {
        $props = $part['properties']
        if ($null -ne $props -and $props.AsObject().ContainsKey('$type')) {
            [void]$props.AsObject().Remove('$type')
            $removed++
        }
    }
}

# 4. security definition and info
$security = [System.Text.Json.Nodes.JsonNode]::Parse('{"TAM":{"type":"oauth2","description":"Tridion Access Management","flow":"application","tokenUrl":"https://tridion.example.com/access-management/connect/token","scopes":{}}}')
$doc['securityDefinitions'] = $security
$doc['security'] = [System.Text.Json.Nodes.JsonNode]::Parse('[{"TAM":[]}]')
$doc['info']['title'] = 'Tridion CoreService Rest API'
$doc['info']['version'] = 'V3.0'
$doc['info']['x-tridion-sites-version'] = $SitesVersion

$options = [System.Text.Json.JsonSerializerOptions]::new()
$options.WriteIndented = $true
$options.Encoder = [System.Text.Encodings.Web.JavaScriptEncoder]::UnsafeRelaxedJsonEscaping
[System.IO.File]::WriteAllText([System.IO.Path]::GetFullPath($DestinationPath), $doc.ToJsonString($options), [System.Text.UTF8Encoding]::new($false))

Write-Host "Wrote [$DestinationPath] paths[$($newPaths.Count)] derived-`$type-removed[$removed] sitesVersion[$SitesVersion]"

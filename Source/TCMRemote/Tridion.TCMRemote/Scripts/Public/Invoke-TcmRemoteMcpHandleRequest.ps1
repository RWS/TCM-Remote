<#
.SYNOPSIS
Handles one MCP JSON-RPC 2.0 request and returns the JSON response line.
.DESCRIPTION
Supports initialize, ping, tools/list and tools/call. Unknown methods return JSON-RPC error -32601.
tools/call invokes the cmdlet named in params.name with params.arguments splatted as parameters.
All PowerShell streams of the cmdlet are captured, so nothing reaches stdout outside the JSON-RPC
response: errors (TCMRemote cmdlets report most failures as non-terminating errors) set isError,
warnings are appended to the text result. A single structured result (a Tridion item, or the objects of
Get-TcmSchemaField, Get-TcmItemField and Get-TcmPageContent) is returned as JSON with every property,
several results as a table.
.PARAMETER Request
The parsed JSON-RPC request object.
.PARAMETER ToolsListJson
JSON array produced by Register-TcmRemoteMcpTool.
.PARAMETER InstructionsJson
JSON string produced by Register-TcmRemoteMcpInstructions.
.EXAMPLE
Invoke-TcmRemoteMcpHandleRequest -Request ('{"jsonrpc":"2.0","id":1,"method":"ping"}' | ConvertFrom-Json) -ToolsListJson '[]' -InstructionsJson '""'
#>
function Invoke-TcmRemoteMcpHandleRequest {
    [CmdletBinding()]
    param(
        [Parameter(Mandatory)]
        [object]$Request,
        [string]$ToolsListJson = '[]',
        [string]$InstructionsJson = '""'
    )

    $idJson = ConvertTo-Json -InputObject $Request.id -Compress
    $method = [string]$Request.method

    switch ($method) {
        'initialize' {
            $supportedVersions = @('2025-06-18', '2025-03-26', '2024-11-05')
            $requestedVersion = $null
            if ($Request.PSObject.Properties['params'] -and $Request.params -and $Request.params.PSObject.Properties['protocolVersion']) {
                $requestedVersion = [string]$Request.params.protocolVersion
            }
            $protocolVersion = if ($requestedVersion -in $supportedVersions) { $requestedVersion } else { $supportedVersions[0] }
            $module = Get-Module -Name TCMRemote | Select-Object -First 1
            $serverVersion = if ($module) { [string]$module.Version } else { '0.0.0' }
            $serverInfoJson = ConvertTo-Json -InputObject ([ordered]@{ name = 'TCMRemote MCP Server'; version = $serverVersion }) -Compress
            return '{"jsonrpc":"2.0","id":' + $idJson + ',"result":{"protocolVersion":"' + $protocolVersion + '","capabilities":{"tools":{"listChanged":false}},"instructions":' + $InstructionsJson + ',"serverInfo":' + $serverInfoJson + '}}'
        }
        'ping' {
            return '{"jsonrpc":"2.0","id":' + $idJson + ',"result":{}}'
        }
        'tools/list' {
            Write-TcmRemoteLog -LogEntry @{ Level = 'Info'; RequestId = $Request.id; Method = $method }
            return '{"jsonrpc":"2.0","id":' + $idJson + ',"result":{"tools":' + $ToolsListJson + '}}'
        }
        'tools/call' {
            $toolName = [string]$Request.params.name
            $registeredTools = @()
            if ($ToolsListJson) { $registeredTools = @(($ToolsListJson | ConvertFrom-Json) | ForEach-Object { $_.name }) }
            if ($registeredTools -notcontains $toolName) {
                return '{"jsonrpc":"2.0","id":' + $idJson + ',"error":{"code":-32602,"message":' + (ConvertTo-Json -InputObject "Unknown tool: $toolName" -Compress) + '}}'
            }

            $targetArgs = @{}
            if ($Request.params.PSObject.Properties['arguments'] -and $null -ne $Request.params.arguments) {
                $targetArgs = $Request.params.arguments | ConvertTo-Json -Depth 20 | ConvertFrom-Json -Depth 20 -AsHashtable
            }
            # never pass a session object over JSON, never prompt (stdin carries JSON-RPC)
            $targetArgs.Remove('TcmSession')
            $commandInfo = Get-Command -Name $toolName -ErrorAction SilentlyContinue
            if ($commandInfo -and $commandInfo.Parameters -and $commandInfo.Parameters.ContainsKey('Confirm')) {
                $targetArgs['Confirm'] = $false
            }

            $textLines = [System.Collections.Generic.List[string]]::new()
            $errorLines = [System.Collections.Generic.List[string]]::new()
            # a PowerShell array, not List[object]: .Add() would unwrap PSObjects and lose their type names (e.g. MAML help views)
            $outputObjects = @()
            try {
                $allStreams = & $toolName @targetArgs *>&1
                foreach ($record in $allStreams) {
                    switch ($record) {
                        { $_ -is [System.Management.Automation.ErrorRecord] }       { $errorLines.Add("ERROR: $($_.Exception.Message)"); break }
                        { $_ -is [System.Management.Automation.WarningRecord] }     { $textLines.Add("WARNING: $($_.Message)"); break }
                        { $_ -is [System.Management.Automation.VerboseRecord] }     { break }
                        { $_ -is [System.Management.Automation.DebugRecord] }       { break }
                        { $_ -is [System.Management.Automation.InformationRecord] } { $textLines.Add([string]$_.MessageData); break }
                        default { $outputObjects += , $_ }
                    }
                }
            }
            catch {
                $errorLines.Add("ERROR: $($_.Exception.Message)")
            }

            $text = ''
            if ($outputObjects.Count -gt 0) {
                $text = ConvertTo-TcmRemoteMcpOutputText -OutputObject $outputObjects
            }
            $allLines = @($errorLines) + @($textLines)
            if ($text) { $allLines += $text }
            $isError = $errorLines.Count -gt 0
            if ($isError) {
                $allLines += "Tip: verify parameter names and values with tool Get-Help -Name $toolName -Detailed, and that New-TcmSession succeeded."
            }
            if (-not $allLines) { $allLines = @("$toolName completed without output.") }

            Write-TcmRemoteLog -LogEntry @{ Level = if ($isError) { 'Error' } else { 'Info' }; RequestId = $Request.id; Method = $method; ToolName = $toolName; Arguments = $targetArgs; IsError = $isError; Errors = @($errorLines) }

            $response = [ordered]@{
                jsonrpc = '2.0'
                id      = $Request.id
                result  = [ordered]@{
                    content = @(
                        [ordered]@{ type = 'text'; text = ($allLines -join "`n") }
                    )
                    isError = $isError
                }
            }
            return ($response | ConvertTo-Json -Depth 10 -Compress)
        }
        default {
            return '{"jsonrpc":"2.0","id":' + $idJson + ',"error":{"code":-32601,"message":"Method not found"}}'
        }
    }
}

<#
.SYNOPSIS
Renders tool output for the model: one structured object as JSON, anything else as formatted text.
.DESCRIPTION
A table hides most properties of a Tridion item, so a single item or PSCustomObject is serialized in full.
Tridion REST model objects use Newtonsoft.Json (their $type discriminators included, null values left out),
PSCustomObjects use ConvertTo-Json. Help views, strings and several objects keep the PowerShell formatting.
Text over MaxLength characters is cut off with a note.
#>
function ConvertTo-TcmRemoteMcpOutputText {
    [CmdletBinding()]
    param(
        [Parameter(Mandatory)][AllowEmptyCollection()][object[]]$OutputObject,
        [int]$MaxLength = 100000
    )
    $text = $null
    if ($OutputObject.Count -eq 1) {
        $single = $OutputObject[0]
        $baseObject = if ($single -is [psobject]) { $single.PSObject.BaseObject } else { $single }
        try {
            if ($null -ne $baseObject -and ($baseObject.GetType().Namespace -eq 'Tridion.TCMRemote.OpenApiTCM30' -or $baseObject -is [Newtonsoft.Json.Linq.JToken])) {
                $settings = [Newtonsoft.Json.JsonSerializerSettings]::new()
                $settings.NullValueHandling = [Newtonsoft.Json.NullValueHandling]::Ignore
                $text = [Newtonsoft.Json.JsonConvert]::SerializeObject($baseObject, [Newtonsoft.Json.Formatting]::Indented, $settings)
            }
            elseif ($baseObject -is [System.Management.Automation.PSCustomObject] -and $single.PSObject.TypeNames[0] -eq 'System.Management.Automation.PSCustomObject') {
                $text = ConvertTo-Json -InputObject $single -Depth 12
            }
        }
        catch {
            Write-TcmRemoteLog -LogEntry @{ Level = 'Warn'; Message = "JSON rendering failed, falling back to text: $($_.Exception.Message)" }
            $text = $null
        }
    }
    if ($null -eq $text) {
        $text = ($OutputObject | Out-String -Width 250).Trim()
    }
    if ($text.Length -gt $MaxLength) {
        $text = $text.Substring(0, $MaxLength) + "`n... output cut off at $MaxLength characters; ask for fewer items or properties."
    }
    return $text
}
<#
.SYNOPSIS
Builds the MCP tools/list JSON array describing TCMRemote cmdlets as MCP tools.
.DESCRIPTION
Every cmdlet becomes an MCP tool with the same name. The tool description comes from the cmdlet help.
- FunctionNameFullLoad: description is extended with the parameter set syntax and examples, and every
  parameter is described in the inputSchema. Costs more tokens, gives the model the most guidance.
- FunctionNamePartialLoad: description and parameter names, types and first help sentence. The model can ask Get-Help for details.
Parameters that cannot be expressed in JSON (like -TcmSession or IdentifiableObject input) are left out,
common parameters and -WhatIf/-Confirm too.
.PARAMETER FunctionNameFullLoad
Cmdlet names to register with full help, syntax, examples and parameter schema.
.PARAMETER FunctionNamePartialLoad
Cmdlet names to register with description only.
.PARAMETER DoNotCompress
Return indented JSON, handy for troubleshooting.
.EXAMPLE
Register-TcmRemoteMcpTool -FunctionNameFullLoad 'Get-Help','New-TcmSession' -FunctionNamePartialLoad 'Get-TcmItem' -DoNotCompress
#>
function Register-TcmRemoteMcpTool {
    [CmdletBinding()]
    param(
        [AllowEmptyCollection()]
        [AllowNull()]
        [string[]]$FunctionNameFullLoad,
        [AllowEmptyCollection()]
        [AllowNull()]
        [string[]]$FunctionNamePartialLoad,
        [Switch]$DoNotCompress
    )

    Write-TcmRemoteLog -LogEntry @{ Level = 'Info'; Message = "Register-TcmRemoteMcpTool full[$($FunctionNameFullLoad -join ',')] partial[$($FunctionNamePartialLoad -join ',')]" }

    $functionNames = [System.Collections.Generic.List[string]]::new()
    foreach ($fn in @($FunctionNameFullLoad) + @($FunctionNamePartialLoad)) {
        if ($fn -and -not $functionNames.Contains($fn)) { $functionNames.Add($fn) }
    }

    $excludedParameters = @(
        'Verbose', 'Debug', 'ErrorAction', 'WarningAction', 'InformationAction', 'ProgressAction',
        'ErrorVariable', 'WarningVariable', 'InformationVariable', 'OutVariable', 'OutBuffer', 'PipelineVariable',
        'WhatIf', 'Confirm', 'TcmSession'
    )

    $results = [ordered]@{}
    foreach ($fn in $functionNames) {
        $fullLoad = $FunctionNameFullLoad -contains $fn

        $commandInfo = Get-Command -Name $fn -ErrorAction SilentlyContinue
        if ($null -eq $commandInfo) {
            Write-TcmRemoteLog -LogEntry @{ Level = 'Warn'; Message = "Register-TcmRemoteMcpTool function[$fn] not found." }
            Write-Warning "Register-TcmRemoteMcpTool function[$fn] not found."
            continue
        }
        if ($commandInfo -is [System.Management.Automation.AliasInfo]) {
            $commandInfo = $commandInfo.ResolvedCommand
        }

        if ($commandInfo -is [System.Management.Automation.CmdletInfo]) {
            $help = Get-Help -Name $commandInfo.Name -Category Cmdlet -Full -ErrorAction SilentlyContinue
        }
        else {
            $help = Get-Help -Name $commandInfo.Name -Full -ErrorAction SilentlyContinue
        }
        if ($null -eq $help -or $help -is [string]) {
            Write-TcmRemoteLog -LogEntry @{ Level = 'Warn'; Message = "Register-TcmRemoteMcpTool function[$($commandInfo.Name)] has no help, skipped." }
            Write-Warning "Register-TcmRemoteMcpTool function[$($commandInfo.Name)] has no help, skipped."
            continue
        }

        $description = ConvertTo-TcmRemoteMcpHelpText -HelpText $help.Description
        if (-not $description -and $help.Synopsis) { $description = ([string]$help.Synopsis).Trim() }
        if (-not $description) {
            Write-TcmRemoteLog -LogEntry @{ Level = 'Warn'; Message = "Register-TcmRemoteMcpTool function[$($commandInfo.Name)] has no help description, skipped." }
            Write-Warning "Register-TcmRemoteMcpTool function[$($commandInfo.Name)] has no help description, skipped."
            continue
        }

        $inputSchema = [ordered]@{
            type       = 'object'
            properties = [ordered]@{}
        }

        if ($fullLoad) {
            $syntax = ($help.Syntax | Out-String -Width 250).Trim()
            if ($syntax) {
                $description += "`n`nParameter sets (square brackets mark optional parameters):`n$syntax"
            }
            $examples = ($help.Examples | Out-String -Width 250).Trim()
            if ($examples) {
                $description += "`n`nExamples:`n$examples"
            }
        }

        # Every tool publishes its parameters, so the model can call partial-load tools without Get-Help first.
        $parameterHelpByName = @{}
        $parameterHelpObjects = @()
        if ($help.PSObject.Properties['parameters'] -and $help.parameters -and $help.parameters.PSObject.Properties['parameter']) {
            $parameterHelpObjects = @($help.parameters.parameter)
        }
        foreach ($parameterHelpObject in $parameterHelpObjects) {
            if ($null -eq $parameterHelpObject -or -not $parameterHelpObject.PSObject.Properties['name']) { continue }
            $parameterDescription = if ($parameterHelpObject.PSObject.Properties['Description']) { $parameterHelpObject.Description } else { $null }
            $parameterHelpByName[[string]$parameterHelpObject.name] = ConvertTo-TcmRemoteMcpHelpText -HelpText $parameterDescription
        }
        $parameters = $commandInfo.ParameterSets.Parameters |
            Where-Object { $excludedParameters -notcontains $_.Name } |
            Sort-Object -Property Name -Unique
        foreach ($parameter in $parameters) {
            $propertySchema = ConvertTo-TcmRemoteMcpJsonSchemaType -Type $parameter.ParameterType
            if ($null -eq $propertySchema) { continue } # not expressible in JSON, e.g. IdentifiableObject

            $parameterHelp = $parameterHelpByName[$parameter.Name]
            if (-not $parameterHelp) { $parameterHelp = 'No description available.' }
            elseif (-not $fullLoad) {
                # partial load: first sentence only, to keep tools/list small
                $sentenceEnd = $parameterHelp.IndexOf('. ')
                if ($sentenceEnd -gt 0) { $parameterHelp = $parameterHelp.Substring(0, $sentenceEnd + 1) }
            }
            if ($propertySchema['type'] -eq 'object') { $parameterHelp += ' Pass a JSON object.' }
            $propertySchema['description'] = $parameterHelp
            $inputSchema.properties[$parameter.Name] = $propertySchema
            # Mandatory differs per parameter set, so 'required' stays empty; the syntax tells the model.
        }
        $results[$commandInfo.Name] = [ordered]@{
            name        = $commandInfo.Name
            description = $description
            annotations = Get-TcmRemoteMcpToolAnnotation -CommandName $commandInfo.Name
            inputSchema = $inputSchema
        }
    }

    [array]$outputArray = @($results.Values)
    Write-TcmRemoteLog -LogEntry @{ Level = 'Info'; Message = "Register-TcmRemoteMcpTool generated tools"; ToolCount = $outputArray.Count }
    if ($outputArray.Count -eq 0) { return '[]' }
    ConvertTo-Json -InputObject $outputArray -Depth 10 -Compress:(-not $DoNotCompress)
}

<#
.SYNOPSIS
Flattens Get-Help description objects to plain text.
#>
function ConvertTo-TcmRemoteMcpHelpText {
    [CmdletBinding()]
    param([AllowNull()][object]$HelpText)
    if ($null -eq $HelpText) { return '' }
    $parts = foreach ($item in @($HelpText)) {
        if ($null -eq $item) { continue }
        if ($item.PSObject.Properties['Text']) { [string]$item.Text } else { [string]$item }
    }
    return (($parts | Where-Object { $_ }) -join "`n").Trim()
}

<#
.SYNOPSIS
Maps a .NET parameter type to a JSON schema fragment, or $null when it cannot be passed as JSON.
#>
function ConvertTo-TcmRemoteMcpJsonSchemaType {
    [CmdletBinding()]
    param([Parameter(Mandatory)][Type]$Type)

    $underlying = [Nullable]::GetUnderlyingType($Type)
    if ($underlying) { $Type = $underlying }

    if ($Type.IsArray) {
        $itemSchema = ConvertTo-TcmRemoteMcpJsonSchemaType -Type $Type.GetElementType()
        if ($null -eq $itemSchema) { return $null }
        return [ordered]@{ type = 'array'; items = $itemSchema }
    }
    if ($Type.IsEnum) {
        return [ordered]@{ type = 'string'; enum = @([Enum]::GetNames($Type)) }
    }
    switch ($Type.FullName) {
        'System.String'                                   { return [ordered]@{ type = 'string' } }
        'System.Management.Automation.SwitchParameter'    { return [ordered]@{ type = 'boolean' } }
        'System.Boolean'                                  { return [ordered]@{ type = 'boolean' } }
        { $_ -in 'System.Int16', 'System.Int32', 'System.Int64', 'System.UInt16', 'System.UInt32', 'System.UInt64', 'System.Byte' } { return [ordered]@{ type = 'integer' } }
        { $_ -in 'System.Double', 'System.Single', 'System.Decimal' } { return [ordered]@{ type = 'number' } }
        { $_ -in 'System.DateTime', 'System.DateTimeOffset' } { return [ordered]@{ type = 'string'; format = 'date-time' } }
        'System.Uri'                                      { return [ordered]@{ type = 'string'; format = 'uri' } }
        'System.Guid'                                     { return [ordered]@{ type = 'string'; format = 'uuid' } }
        { $_ -in 'System.Object', 'System.Management.Automation.PSObject', 'System.Collections.Hashtable', 'System.Collections.IDictionary' } { return [ordered]@{ type = 'object' } }
    }
    return $null
}

<#
.SYNOPSIS
Returns MCP tool annotations (readOnlyHint, destructiveHint, idempotentHint, openWorldHint) derived from the cmdlet verb.
#>
function Get-TcmRemoteMcpToolAnnotation {
    [CmdletBinding()]
    param([Parameter(Mandatory)][string]$CommandName)

    $verb = ($CommandName -split '-', 2)[0]
    switch ($verb) {
        { $_ -in 'Get', 'Find', 'Test', 'Search', 'Compare' } {
            return [ordered]@{ readOnlyHint = $true; destructiveHint = $false; idempotentHint = $true; openWorldHint = $false }
        }
        { $_ -in 'Remove', 'Disable', 'Unpublish', 'Undo', 'Set' } {
            # overwrites or deletes repository state
            return [ordered]@{ readOnlyHint = $false; destructiveHint = $true; idempotentHint = $false; openWorldHint = $false }
        }
        'Publish' {
            # changes what visitors of the published websites see
            return [ordered]@{ readOnlyHint = $false; destructiveHint = $false; idempotentHint = $false; openWorldHint = $true }
        }
        default {
            # New, Copy, Move, Enable, Invoke (check-in/out): additive or reversible writes
            return [ordered]@{ readOnlyHint = $false; destructiveHint = $false; idempotentHint = $false; openWorldHint = $false }
        }
    }
}

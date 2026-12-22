<#
.SYNOPSIS
Returns the TCMRemote MCP server instructions as a compressed JSON string.
.DESCRIPTION
Reads Doc/McpInstructions-TCMRemote.md, which is copied next to this script during the
build, and returns the full Markdown content as a JSON string for the MCP initialize response.
The source file in Doc/ is the single source of truth for Tridion Sites domain knowledge shared
between humans, agents and the MCP runtime.
.EXAMPLE
Register-TcmRemoteMcpInstructions
#>
function Register-TcmRemoteMcpInstructions {
    [Diagnostics.CodeAnalysis.SuppressMessageAttribute('PSUseSingularNouns', '', Justification = 'MCP protocol term, aligned with ISHRemote')]
    [CmdletBinding()]
    param()
    $instructionsFilePath = Join-Path $PSScriptRoot 'McpInstructions-TCMRemote.md'
    if (-not (Test-Path -Path $instructionsFilePath -PathType Leaf)) {
        Write-TcmRemoteLog -LogEntry @{ Level = 'Warn'; Message = "Instructions file [$instructionsFilePath] not found" }
        return ('TCMRemote MCP server: every tool is a TCMRemote cmdlet. Call New-TcmSession first.' | ConvertTo-Json -Compress)
    }
    $instructions = Get-Content -Path $instructionsFilePath -Raw -Encoding utf8
    Write-Output ($instructions | ConvertTo-Json -Compress)
}

<#
.SYNOPSIS
Appends a structured JSON line to the TCMRemote MCP server log file.
.DESCRIPTION
Simple log function writing to the LogFilePath passed to Start-TcmRemoteMcpServer.
When no log file path was set, the entry is discarded. The MCP server owns stdout for
JSON-RPC traffic, so diagnostics must never be written to the console.
.PARAMETER LogEntry
Hashtable or object to log; a Timestamp property is added.
.EXAMPLE
Write-TcmRemoteLog -LogEntry @{ Level = 'Info'; Message = 'Hello' }
#>
function Write-TcmRemoteLog {
    [CmdletBinding()]
    param(
        [Parameter(Mandatory = $true)]
        [object]$LogEntry
    )
    if (-not $script:logFilePath) { return }
    try {
        $logObject = [ordered]@{ Timestamp = (Get-Date -Format 'o') }
        if ($LogEntry -is [System.Collections.IDictionary]) {
            foreach ($key in $LogEntry.Keys) { $logObject[[string]$key] = $LogEntry[$key] }
        }
        else {
            foreach ($property in $LogEntry.PSObject.Properties) { $logObject[$property.Name] = $property.Value }
        }
        ([pscustomobject]$logObject) | ConvertTo-Json -Depth 10 -Compress -WarningAction SilentlyContinue | Add-Content -Path $script:logFilePath -Encoding utf8
    }
    catch {
        # logging must never break the MCP server
        Write-Debug "Write-TcmRemoteLog failed: $_"
    }
}

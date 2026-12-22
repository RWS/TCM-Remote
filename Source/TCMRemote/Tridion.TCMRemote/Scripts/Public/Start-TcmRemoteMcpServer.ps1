<#
.SYNOPSIS
Starts a Model Context Protocol (MCP) server over stdio that exposes TCMRemote cmdlets as MCP tools.
.DESCRIPTION
The MCP server is a hidden PowerShell 7 (pwsh) process started by your MCP client (VS Code, Claude Code,
Claude Desktop, ...). It reads JSON-RPC 2.0 requests line by line from standard input and writes responses
to standard output. Every TCMRemote cmdlet becomes an MCP tool; after the model calls New-TcmSession the
session is reused implicitly by every other tool, exactly like in an interactive PowerShell session.

Requires PowerShell 7.4 or later.
.PARAMETER CmdletsToRegister
Cmdlet names to register with description only (partial load). Defaults to every TCMRemote cmdlet except
Get-TcmApiClient, which returns a .NET object that cannot travel over MCP.
.PARAMETER CmdletsToRegisterFullLoad
Cmdlet names to register with full help: syntax, examples and parameter schema. Defaults to
Get-Help, New-TcmSession and the content creation cmdlets (Get-TcmSchemaField, New-TcmComponent,
Set-TcmItemField, New-TcmPage, Find-TcmItem), so the model can always discover the rest itself.
.PARAMETER LogFilePath
Path of a JSON-lines log file. Empty means no logging. Never logs to the console, stdout belongs to JSON-RPC.
.PARAMETER ActivateWhileLoop
Set to $false to only initialize, used by tests.
.EXAMPLE
Start-TcmRemoteMcpServer
Starts the MCP server with every TCMRemote cmdlet as a tool, no log file.
.EXAMPLE
Start-TcmRemoteMcpServer -CmdletsToRegisterFullLoad ((Get-Command -Module TCMRemote, Tridion.TCMRemote -CommandType Cmdlet).Name + 'Get-Help') -LogFilePath "$env:TEMP\TcmRemoteMcpServer.log"
Registers all cmdlets with full help, which costs more tokens but helps smaller models, and logs to a file.
#>
function Start-TcmRemoteMcpServer {
    [Diagnostics.CodeAnalysis.SuppressMessageAttribute('PSAvoidUsingWriteHost', '', Justification = 'stdout is the MCP JSON-RPC channel and must be written raw')]
    [Diagnostics.CodeAnalysis.SuppressMessageAttribute('PSUseShouldProcessForStateChangingFunctions', '', Justification = 'Starts a long-running stdio server, nothing to confirm')]
    [CmdletBinding()]
    param(
        [string[]]$CmdletsToRegister,
        [string[]]$CmdletsToRegisterFullLoad = @('Get-Help', 'New-TcmSession', 'Get-TcmSchemaField', 'New-TcmComponent', 'Set-TcmItemField', 'New-TcmPage', 'Find-TcmItem'),
        [string]$LogFilePath = $null,
        [bool]$ActivateWhileLoop = $true
    )
    if ($PSVersionTable.PSEdition -eq 'Desktop') {
        throw 'Start-TcmRemoteMcpServer requires PowerShell 7.4 or later (pwsh), not Windows PowerShell 5.1.'
    }
    $script:logFilePath = $LogFilePath

    if (-not $CmdletsToRegister) {
        $CmdletsToRegister = @(Get-Command -Module TCMRemote, Tridion.TCMRemote -CommandType Cmdlet |
            Where-Object { $_.Name -ne 'Get-TcmApiClient' } |
            ForEach-Object { $_.Name })
    }

    # The process is dedicated to MCP: never prompt (stdin carries JSON-RPC), never render progress (stdout carries JSON-RPC)
    $global:ConfirmPreference = 'None'
    $global:ProgressPreference = 'SilentlyContinue'

    $toolsListJson = Register-TcmRemoteMcpTool -FunctionNameFullLoad $CmdletsToRegisterFullLoad -FunctionNamePartialLoad $CmdletsToRegister -WarningAction SilentlyContinue
    $instructionsJson = Register-TcmRemoteMcpInstructions

    # UTF-8 without BOM on stdin/stdout with AutoFlush, otherwise Windows' default code page garbles the client's JSON
    $utf8NoBom = [System.Text.UTF8Encoding]::new($false)
    [Console]::InputEncoding = $utf8NoBom
    [Console]::OutputEncoding = $utf8NoBom
    $stdoutWriter = [System.IO.StreamWriter]::new([Console]::OpenStandardOutput(), $utf8NoBom)
    $stdoutWriter.AutoFlush = $true
    [Console]::SetOut($stdoutWriter)

    Write-TcmRemoteLog -LogEntry @{ Level = 'Info'; Message = 'Starting TCMRemote MCP Server'; PSVersion = [string]$PSVersionTable.PSVersion }
    while ($ActivateWhileLoop) {
        $inputLine = [Console]::In.ReadLine()
        if ($null -eq $inputLine) {
            Write-TcmRemoteLog -LogEntry @{ Level = 'Info'; Message = 'stdin closed (EOF), exiting TCMRemote MCP Server' }
            break
        }
        if ([string]::IsNullOrWhiteSpace($inputLine)) { continue }
        try {
            $request = $inputLine | ConvertFrom-Json -ErrorAction Stop
        }
        catch {
            Write-TcmRemoteLog -LogEntry @{ Level = 'Error'; Message = "Parse error: $_"; Request = $inputLine }
            [Console]::WriteLine('{"jsonrpc":"2.0","id":null,"error":{"code":-32700,"message":"Parse error"}}')
            continue
        }
        if (-not $request.PSObject.Properties['id'] -or $null -eq $request.id) {
            # notification (e.g. notifications/initialized): no response allowed
            continue
        }
        try {
            Write-TcmRemoteLog -LogEntry @{ Level = 'Info'; Message = 'Processing request'; RequestId = $request.id; Method = $request.method }
            $jsonResponse = Invoke-TcmRemoteMcpHandleRequest -Request $request -ToolsListJson $toolsListJson -InstructionsJson $instructionsJson
        }
        catch {
            Write-TcmRemoteLog -LogEntry @{ Level = 'Error'; Message = "Internal error: $_"; RequestId = $request.id }
            $jsonResponse = '{"jsonrpc":"2.0","id":' + (ConvertTo-Json -InputObject $request.id -Compress) + ',"error":{"code":-32603,"message":' + (ConvertTo-Json -InputObject "Internal error: $($_.Exception.Message)" -Compress) + '}}'
        }
        [Console]::WriteLine($jsonResponse)
    }
}

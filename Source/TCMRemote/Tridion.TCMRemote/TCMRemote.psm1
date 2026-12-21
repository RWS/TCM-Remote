#
# Script module for module 'TCMRemote'
# Routes to the correct framework binary (net48, net8.0, net10.0) based on the PowerShell host.
#

# Required for Expand-TCMParameter.ps1 because $global:options might not exist yet
Set-StrictMode -Off

# Set up some helper variables to make it easier to work with the module
$PSModule     = $ExecutionContext.SessionState.Module
$PSModuleRoot = $PSModule.ModuleBase

# ---------------------------------------------------------------------------
# Binary module selection
# ---------------------------------------------------------------------------
#   PSEdition 'Desktop'      => Windows PowerShell 5.1        => net48
#   PSVersion 7.4 .. 7.5     => PowerShell on .NET 8 / .NET 9 => net8.0
#   PSVersion 7.6 and later  => PowerShell on .NET 10+       => net10.0
# ---------------------------------------------------------------------------
if (($PSVersionTable.Keys -contains 'PSEdition') -and ($PSVersionTable.PSEdition -eq 'Desktop'))
{
    $binaryModuleRoot = Join-Path -Path $PSModuleRoot -ChildPath 'net48'
}
elseif ([System.Environment]::Version.Major -ge 10)
{
    # Decided on the hosting runtime rather than the pwsh version, so previews and custom hosts route correctly
    $binaryModuleRoot = Join-Path -Path $PSModuleRoot -ChildPath 'net10.0'
}
else
{
    if ($PSVersionTable.PSVersion -lt [Version]'7.4') {
        Write-Warning ("[TCMRemote] PowerShell [$($PSVersionTable.PSVersion)] is out of support, PowerShell 7.4 or later is required. Continuing with the net8.0 binaries.")
    }
    $binaryModuleRoot = Join-Path -Path $PSModuleRoot -ChildPath 'net8.0'
}

Write-Debug ("[TCMRemote] Loading binary from [$binaryModuleRoot]  " +
             "PSEdition[$($PSVersionTable.PSEdition)]  PSVersion[$($PSVersionTable.PSVersion)]")

$binaryModulePath = Join-Path -Path $binaryModuleRoot -ChildPath 'Tridion.TCMRemote.dll'
$binaryModule     = $null
$binaryModule     = Import-Module -Name $binaryModulePath -PassThru

# ---------------------------------------------------------------------------
# Load helper scripts
# ---------------------------------------------------------------------------
$privateCmdlet = @(Get-ChildItem -Path "$PSScriptRoot\Scripts\Private\*.ps1" `
                    -ErrorAction SilentlyContinue -Exclude '*.Tests.ps1')
$publicCmdlet  = @(Get-ChildItem -Path "$PSScriptRoot\Scripts\Public\*.ps1"  `
                    -ErrorAction SilentlyContinue -Exclude '*.Tests.ps1')

foreach ($import in @($privateCmdlet + $publicCmdlet))
{
    try
    {
        Write-Debug ("[TCMRemote] Importing [$($import.FullName)]")
        . $import.FullName
    }
    catch
    {
        Write-Error -Message "Failed to import function $($import.FullName): $_"
    }
}

# MCP server log file path, set by Start-TcmRemoteMcpServer; empty means no logging (initialized for StrictMode)
$script:logFilePath = $null

Set-StrictMode -Version Latest

# ---------------------------------------------------------------------------
# Cleanup on module removal
# ---------------------------------------------------------------------------
$PSModule.OnRemove = {
    if ($null -ne $binaryModule) {
        Remove-Module -ModuleInfo $binaryModule -ErrorAction SilentlyContinue
    }
}

# Debugging MCP is painful, this script backs the TcmRemoteMcpServerDEBUG entry of .vscode/mcp.json.
# It copies the script files you are editing over the Debug build output, so script changes need no rebuild,
# then starts the MCP server from the Debug build with a log file in the repository root (git-ignored).
# Build first: dotnet build Source/TCMRemote/TCMRemote.sln
$moduleFolder = Join-Path $PSScriptRoot '..\Source\TCMRemote\Tridion.TCMRemote\bin\Debug\TCMRemote'
Copy-Item -Path (Join-Path $PSScriptRoot '..\Source\TCMRemote\Tridion.TCMRemote\Scripts\*') -Destination (Join-Path $moduleFolder 'Scripts') -Recurse -Force -Exclude '*.Tests.ps1'
Import-Module (Join-Path $moduleFolder 'TCMRemote.psd1') -Force

Start-TcmRemoteMcpServer -LogFilePath (Join-Path $PSScriptRoot '..\TcmRemoteMcpServer.log')

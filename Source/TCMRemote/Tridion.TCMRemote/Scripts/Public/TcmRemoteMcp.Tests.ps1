#
# Serverless tests for the TCMRemote MCP server functions. No Tridion Sites server or TcmSession needed,
# so this file does not dot-source TCMRemote.PesterSetup.ps1 (which creates a session).
#   Invoke-Pester -Path .\Scripts\Public\TcmRemoteMcp.Tests.ps1 -Output Detailed
#
BeforeAll {
    Import-Module Pester -MinimumVersion 5.0 -ErrorAction Stop
    $moduleRoot = Join-Path (Split-Path -Parent $PSCommandPath) "..\.."
    $configuration = if ($env:GITHUB_ACTIONS -eq "true") { "Release" } else { "Debug" }
    Import-Module (Join-Path $moduleRoot "bin\$configuration\TCMRemote") -DisableNameChecking -Force

    function ConvertTo-TestRequest([string]$Json) { $Json | ConvertFrom-Json }
}

Describe "TCMRemote MCP server" -Tags "Serverless", "MCP" -Skip:($PSVersionTable.PSEdition -eq 'Desktop') {

    Context "Register-TcmRemoteMcpTool" {
        BeforeAll {
            $toolsJson = Register-TcmRemoteMcpTool -FunctionNameFullLoad @('Get-Help', 'New-TcmSession', 'Get-TcmLockedItem') -FunctionNamePartialLoad @('Get-TcmItem', 'Remove-TcmTranslationJob') -WarningAction SilentlyContinue
            $tools = $toolsJson | ConvertFrom-Json
        }
        It "Returns valid JSON with every requested tool" {
            $tools.name | Should -Contain 'Get-Help'
            $tools.name | Should -Contain 'New-TcmSession'
            $tools.name | Should -Contain 'Get-TcmItem'
            $tools.name | Should -Contain 'Remove-TcmTranslationJob'
        }
        It "Every tool has a description and an object inputSchema" {
            foreach ($tool in $tools) {
                $tool.description | Should -Not -BeNullOrEmpty
                $tool.inputSchema.type | Should -Be 'object'
            }
        }
        It "Full load describes parameters but never TcmSession, common parameters or WhatIf/Confirm" {
            $newSession = $tools | Where-Object name -eq 'New-TcmSession'
            $properties = $newSession.inputSchema.properties.PSObject.Properties.Name
            $properties | Should -Contain 'BaseUrl'
            $properties | Should -Not -Contain 'TcmSession'
            $properties | Should -Not -Contain 'Verbose'
            $properties | Should -Not -Contain 'ErrorAction'
            $properties | Should -Not -Contain 'WhatIf'
            $properties | Should -Not -Contain 'Confirm'
        }
        It "Maps enum array parameters to a string enum array" {
            $locked = $tools | Where-Object name -eq 'Get-TcmLockedItem'
            $lockFilter = $locked.inputSchema.properties.LockFilter
            $lockFilter.type | Should -Be 'array'
            $lockFilter.items.enum | Should -Not -BeNullOrEmpty
        }
        It "Marks destructive tools with annotations" {
            $remove = $tools | Where-Object name -eq 'Remove-TcmTranslationJob'
            $remove.annotations.destructiveHint | Should -BeTrue
            $get = $tools | Where-Object name -eq 'Get-TcmItem'
            $get.annotations.readOnlyHint | Should -BeTrue
        }
        It "Partial load still describes the parameters" {
            $get = $tools | Where-Object name -eq 'Get-TcmItem'
            $get.inputSchema.properties.ItemId.type | Should -Be 'string'
            $get.inputSchema.properties.ItemId.description | Should -Not -BeNullOrEmpty
            $get.inputSchema.properties.PSObject.Properties.Name | Should -Not -Contain 'TcmSession'
        }
        It "Maps field value parameters to a JSON object" {
            $contentTools = Register-TcmRemoteMcpTool -FunctionNameFullLoad @('New-TcmComponent') -FunctionNamePartialLoad @('Set-TcmItemField') -WarningAction SilentlyContinue | ConvertFrom-Json
            foreach ($tool in $contentTools) {
                $tool.inputSchema.properties.Content.type | Should -Be 'object'
                $tool.inputSchema.properties.Metadata.type | Should -Be 'object'
            }
        }
    }

    Context "ConvertTo-TcmRemoteMcpOutputText" {
        It "Renders one Tridion item as JSON with its type discriminator" {
            $component = [Tridion.TCMRemote.OpenApiTCM30.Component]@{ Id = 'tcm:4-1'; Title = 'News' }
            $json = & (Get-Module TCMRemote) { param($o) ConvertTo-TcmRemoteMcpOutputText -OutputObject @($o) } $component | ConvertFrom-Json
            $json.'$type' | Should -Be 'Component'
            $json.Title | Should -Be 'News'
        }
        It "Renders one PSCustomObject as JSON with nested values" {
            $object = [pscustomobject]@{ Name = 'headline'; Fields = @([pscustomobject]@{ Name = 'content'; Type = 'Xhtml' }) }
            $json = & (Get-Module TCMRemote) { param($o) ConvertTo-TcmRemoteMcpOutputText -OutputObject @($o) } $object | ConvertFrom-Json
            $json.Fields[0].Type | Should -Be 'Xhtml'
        }
        It "Keeps help and several objects as text, and cuts off long output" {
            $text = & (Get-Module TCMRemote) { ConvertTo-TcmRemoteMcpOutputText -OutputObject @(Get-Help New-TcmComponent) }
            $text | Should -Match 'SYNOPSIS'
            $long = & (Get-Module TCMRemote) { ConvertTo-TcmRemoteMcpOutputText -OutputObject @('a' * 200) -MaxLength 100 }
            $long | Should -Match 'cut off at 100'
        }
    }

    Context "Register-TcmRemoteMcpInstructions" {
        It "Returns a JSON string containing the server instructions" {
            $instructions = Register-TcmRemoteMcpInstructions | ConvertFrom-Json
            $instructions | Should -BeOfType [string]
            $instructions | Should -Match 'New-TcmSession'
        }
    }

    Context "Invoke-TcmRemoteMcpHandleRequest" {
        BeforeAll {
            $toolsJson = Register-TcmRemoteMcpTool -FunctionNameFullLoad @('Get-Help') -FunctionNamePartialLoad @('Get-TcmItem') -WarningAction SilentlyContinue
            $instructionsJson = Register-TcmRemoteMcpInstructions
        }
        It "initialize echoes a supported protocol version and returns server info" {
            $response = Invoke-TcmRemoteMcpHandleRequest -Request (ConvertTo-TestRequest '{"jsonrpc":"2.0","id":1,"method":"initialize","params":{"protocolVersion":"2025-03-26"}}') -ToolsListJson $toolsJson -InstructionsJson $instructionsJson | ConvertFrom-Json
            $response.id | Should -Be 1
            $response.result.protocolVersion | Should -Be '2025-03-26'
            $response.result.serverInfo.name | Should -Be 'TCMRemote MCP Server'
            $response.result.instructions | Should -Not -BeNullOrEmpty
        }
        It "initialize falls back to the newest version for an unknown protocol version" {
            $response = Invoke-TcmRemoteMcpHandleRequest -Request (ConvertTo-TestRequest '{"jsonrpc":"2.0","id":2,"method":"initialize","params":{"protocolVersion":"1999-01-01"}}') | ConvertFrom-Json
            $response.result.protocolVersion | Should -Be '2025-06-18'
        }
        It "ping returns an empty result" {
            $responseJson = Invoke-TcmRemoteMcpHandleRequest -Request (ConvertTo-TestRequest '{"jsonrpc":"2.0","id":"abc","method":"ping"}')
            $responseJson | Should -Be '{"jsonrpc":"2.0","id":"abc","result":{}}'
        }
        It "tools/list returns the registered tools" {
            $response = Invoke-TcmRemoteMcpHandleRequest -Request (ConvertTo-TestRequest '{"jsonrpc":"2.0","id":3,"method":"tools/list"}') -ToolsListJson $toolsJson | ConvertFrom-Json
            $response.result.tools.name | Should -Contain 'Get-TcmItem'
        }
        It "tools/call refuses a tool that is not registered" {
            $response = Invoke-TcmRemoteMcpHandleRequest -Request (ConvertTo-TestRequest '{"jsonrpc":"2.0","id":4,"method":"tools/call","params":{"name":"Remove-Item","arguments":{"Path":"C:\\nothing"}}}') -ToolsListJson $toolsJson | ConvertFrom-Json
            $response.error.code | Should -Be -32602
        }
        It "tools/call reports cmdlet errors as isError content" {
            Remove-Variable -Name TcmSession -Scope Global -ErrorAction SilentlyContinue
            $response = Invoke-TcmRemoteMcpHandleRequest -Request (ConvertTo-TestRequest '{"jsonrpc":"2.0","id":5,"method":"tools/call","params":{"name":"Get-TcmItem","arguments":{"ItemId":"tcm:1-2"}}}') -ToolsListJson $toolsJson | ConvertFrom-Json
            $response.result.isError | Should -BeTrue
            $response.result.content[0].type | Should -Be 'text'
            $response.result.content[0].text | Should -Match 'New-TcmSession'
        }
        It "tools/call renders Get-Help as formatted text, not as an object dump" {
            $response = Invoke-TcmRemoteMcpHandleRequest -Request (ConvertTo-TestRequest '{"jsonrpc":"2.0","id":6,"method":"tools/call","params":{"name":"Get-Help","arguments":{"Name":"Get-TcmItem"}}}') -ToolsListJson $toolsJson | ConvertFrom-Json
            $response.result.isError | Should -BeFalse
            $response.result.content[0].text | Should -Match 'SYNOPSIS'
            $response.result.content[0].text | Should -Not -Match 'System\.Management\.Automation\.PSObject'
        }
        It "A session created by the New-TcmSession tool is used by later tool calls" {
            # Client Credentials acquires its token lazily, so with -AccessManagementUrl no server is contacted
            $sessionTools = Register-TcmRemoteMcpTool -FunctionNamePartialLoad @('New-TcmSession', 'Get-TcmSession', 'Remove-TcmSession') -WarningAction SilentlyContinue
            $newSession = '{"jsonrpc":"2.0","id":10,"method":"tools/call","params":{"name":"New-TcmSession","arguments":{"BaseUrl":"https://tridion.example.com","AccessManagementUrl":"https://tridion.example.com/access-management","ClientId":"pester-client","ClientSecret":"not-a-real-secret"}}}'
            $created = Invoke-TcmRemoteMcpHandleRequest -Request (ConvertTo-TestRequest $newSession) -ToolsListJson $sessionTools | ConvertFrom-Json
            $created.result.isError | Should -BeFalse
            $created.result.content[0].text | Should -Not -Match 'not-a-real-secret'

            $getSession = Invoke-TcmRemoteMcpHandleRequest -Request (ConvertTo-TestRequest '{"jsonrpc":"2.0","id":11,"method":"tools/call","params":{"name":"Get-TcmSession","arguments":{}}}') -ToolsListJson $sessionTools | ConvertFrom-Json
            $getSession.result.content[0].text | Should -Match 'tridion\.example\.com'

            $null = Invoke-TcmRemoteMcpHandleRequest -Request (ConvertTo-TestRequest '{"jsonrpc":"2.0","id":12,"method":"tools/call","params":{"name":"Remove-TcmSession","arguments":{}}}') -ToolsListJson $sessionTools
            $afterRemove = Invoke-TcmRemoteMcpHandleRequest -Request (ConvertTo-TestRequest '{"jsonrpc":"2.0","id":13,"method":"tools/call","params":{"name":"Get-TcmSession","arguments":{}}}') -ToolsListJson $sessionTools | ConvertFrom-Json
            $afterRemove.result.content[0].text | Should -Not -Match 'tridion\.example\.com'
        }
        It "Unknown methods return Method not found" {
            $response = Invoke-TcmRemoteMcpHandleRequest -Request (ConvertTo-TestRequest '{"jsonrpc":"2.0","id":7,"method":"resources/list"}') | ConvertFrom-Json
            $response.error.code | Should -Be -32601
        }
    }

    Context "Start-TcmRemoteMcpServer over stdio" {
        It "Answers initialize, tools/list and a parse error, and ignores notifications" {
            $moduleFolder = (Get-Module TCMRemote).ModuleBase
            $requests = @(
                '{"jsonrpc":"2.0","id":1,"method":"initialize","params":{"protocolVersion":"2025-06-18"}}'
                '{"jsonrpc":"2.0","method":"notifications/initialized"}'
                '{"jsonrpc":"2.0","id":2,"method":"tools/list"}'
                'this is not json'
            ) -join "`n"
            $output = $requests | pwsh -NoProfile -NonInteractive -Command "Import-Module '$moduleFolder' -DisableNameChecking; Start-TcmRemoteMcpServer -CmdletsToRegister Get-TcmItem"
            $responses = @($output | Where-Object { $_ } | ForEach-Object { $_ | ConvertFrom-Json })
            $responses.Count | Should -Be 3
            $responses[0].result.protocolVersion | Should -Be '2025-06-18'
            $responses[1].result.tools.name | Should -Contain 'Get-TcmItem'
            $responses[2].error.code | Should -Be -32700
        }
    }
}

BeforeAll {
    $cmdletName = "TcmContent"
    Write-Host ("`r`nLoading TCMRemote.PesterSetup.ps1 on PSVersion[" + $PSVersionTable.PSVersion + "] over BeforeAll-block for MyCommand[" + $cmdletName + "]...")
    . (Join-Path (Split-Path -Parent $PSCommandPath) "\..\..\TCMRemote.PesterSetup.ps1")
    Write-Host ("Running " + $cmdletName + " Test Data and Variables initialization")

    # Every item created here is removed again in AfterAll, pages first.
    $script:createdItemIds = [System.Collections.Generic.List[string]]::new()
    $script:testTitle = "TCMRemote Pester $timestamp"
    function ConvertTo-ContextId([string]$Id, [string]$ContextId) {
        $publicationId = ($ContextId -split '[:-]')[1]
        $Id -replace '^tcm:\d+-', "tcm:$publicationId-"
    }
}

Describe "Content creation" -Tags "Create" {

    Context "Get-TcmSchemaField" {
        It "Describes content and metadata fields with fill-in templates" {
            $schema = Get-TcmSchemaField -ItemId $tcmItemId_NewsArticleSchema
            $schema.SchemaId | Should -Be $tcmItemId_NewsArticleSchema
            $schema.ContentFields.Name | Should -Contain 'headline'
            ($schema.ContentFields | Where-Object Name -eq 'articleBody').MultiValue | Should -BeTrue
            $schema.ContentTemplate.articleBody | Should -Not -BeNullOrEmpty
            $schema.MetadataFields | Should -Not -BeNullOrEmpty
            $schema.MetadataTemplate | Should -Not -BeNullOrEmpty
        }
        It "Resolves the schema of a component" {
            (Get-TcmSchemaField -ItemId $tcmItemId_NewsArticleComponent).SchemaId | Should -Be $tcmItemId_NewsArticleSchema
        }
    }

    Context "Get-TcmItemField" {
        It "Returns content as plain objects with links" {
            $fields = Get-TcmItemField -ItemId $tcmItemId_NewsArticleComponent
            $fields.Schema.IdRef | Should -Be $tcmItemId_NewsArticleSchema
            $fields.Content.headline | Should -Not -BeNullOrEmpty
            $fields.Content.articleBody[0].PSObject.Properties.Name | Should -Not -Contain '$type'
        }
        It "Returns only the requested fields" {
            $fields = Get-TcmItemField -ItemId $tcmItemId_NewsArticleComponent -FieldName headline
            $fields.Content.PSObject.Properties.Name | Should -Be @('headline')
        }
    }

    Context "New-TcmComponent and Set-TcmItemField" {
        BeforeAll {
            $script:componentWarnings = $null
            $script:component = New-TcmComponent -FolderId $tcmItemId_NewsFolder -SchemaId $tcmItemId_NewsArticleSchema -Title $testTitle `
                -Content @{
                    headline    = $testTitle
                    articleBody = @(
                        @{ subheading = 'One'; content = "First & <first>`n`nSecond" },
                        @{ content = '<p>Rich <b>text</b></p>'; media = $tcmItemId_ImageComponent; caption = 'Caption' }
                    )
                } `
                -Metadata '{"standardMeta":{"introText":"Intro","unknownField":"x"}}' `
                -WarningVariable componentWarnings -WarningAction SilentlyContinue
            if ($script:component) { $script:createdItemIds.Add($script:component.Id) }
        }
        It "Creates the component" {
            $component.Id | Should -Match '^tcm:\d+-\d+$'
            $component.Title | Should -Be $testTitle
        }
        It "Warns about unknown fields instead of failing" {
            ($componentWarnings -join ' ') | Should -Match 'unknownField'
        }
        It "Converts plain text and HTML to rich text, and links media" {
            $fields = Get-TcmItemField -ItemId $component.Id
            $fields.Content.articleBody[0].content | Should -Match '&amp;'
            $fields.Content.articleBody[0].content | Should -Match '<p xmlns="http://www.w3.org/1999/xhtml">'
            $fields.Content.articleBody[1].content | Should -Match '<b>text</b>'
            $fields.Content.articleBody[1].media.IdRef | Should -Be $tcmItemId_ImageComponent
            $fields.Metadata.standardMeta.introText | Should -Be 'Intro'
        }
        It "Reports a validation error when a mandatory field is missing" {
            $errors = $null
            New-TcmComponent -FolderId $tcmItemId_NewsFolder -SchemaId $tcmItemId_NewsArticleSchema -Title "$testTitle invalid" -Content @{ articleBody = @(@{ content = 'x' }) } -ErrorVariable errors -ErrorAction SilentlyContinue | Out-Null
            $errors.Count | Should -BeGreaterThan 0
        }
        It "Merges changed fields and keeps the others" {
            Set-TcmItemField -ItemId $component.Id -Content @{ headline = "$testTitle edited"; articleBody = @(@{ subheading = 'One edited' }) } | Out-Null
            $fields = Get-TcmItemField -ItemId $component.Id
            $fields.Content.headline | Should -Be "$testTitle edited"
            $fields.Content.articleBody[0].subheading | Should -Be 'One edited'
            $fields.Content.articleBody[0].content | Should -Match 'First'
            @($fields.Content.articleBody).Count | Should -Be 2
        }
        It "Removes a field set to null" {
            Set-TcmItemField -ItemId $component.Id -Metadata '{"standardMeta":{"introText":null}}' | Out-Null
            (Get-TcmItemField -ItemId $component.Id).Metadata.standardMeta.PSObject.Properties.Name | Should -Not -Contain 'introText'
        }
        It "Changes nothing with -WhatIf" {
            Set-TcmItemField -ItemId $component.Id -Title "$testTitle whatif" -WhatIf
            (Get-TcmItem -ItemId $component.Id).Title | Should -Be $testTitle
        }
    }

    Context "New-TcmPage, Get-TcmPageContent and Set-TcmPageContent" {
        BeforeAll {
            $script:pageComponentId = ConvertTo-ContextId -Id $component.Id -ContextId $tcmItemId_NewsStructureGroup
        }
        It "Copies a prototype page and replaces its example component" {
            $page = New-TcmPage -StructureGroupId $tcmItemId_NewsStructureGroup -Title $testTitle -PrototypePageId $tcmItemId_NewsPrototypePage -ComponentId $component.Id -ReplaceExisting -WarningAction SilentlyContinue
            if ($page) { $script:createdItemIds.Insert(0, $page.Id); $script:prototypeCopy = $page }
            $content = Get-TcmPageContent -PageId $page.Id
            $content.Regions[0].ComponentPresentations.Count | Should -Be 1
            $content.Regions[0].ComponentPresentations[0].ComponentId | Should -Be $pageComponentId
            $content.Regions[0].ComponentPresentations[0].ComponentTemplateId | Should -Be $tcmItemId_ArticleTemplate
            $content.FileName | Should -Be ($testTitle.ToLowerInvariant() -replace '[^a-z0-9]+', '-')
        }
        It "Creates a page from a page template and places the component in a region" {
            $page = New-TcmPage -StructureGroupId $tcmItemId_NewsStructureGroup -Title "$testTitle template" -PageTemplateId $tcmItemId_NewsPageTemplate -ComponentId $component.Id -RegionName Article -WarningAction SilentlyContinue
            if ($page) { $script:createdItemIds.Insert(0, $page.Id) }
            $region = (Get-TcmPageContent -PageId $page.Id).Regions | Where-Object RegionName -eq 'Article'
            $region.ComponentPresentations[0].ComponentTemplateId | Should -Be $tcmItemId_ArticleTemplate
        }
        It "Deletes the new page again when placing fails" {
            $before = @(Get-TcmItemsInContainer -ContainerId $tcmItemId_NewsStructureGroup).Count
            $errors = $null
            New-TcmPage -StructureGroupId $tcmItemId_NewsStructureGroup -Title "$testTitle bad region" -PrototypePageId $tcmItemId_NewsPrototypePage -ComponentId $component.Id -RegionName NoSuchRegion -ErrorVariable errors -ErrorAction SilentlyContinue -WarningAction SilentlyContinue | Out-Null
            $errors.Count | Should -BeGreaterThan 0
            @(Get-TcmItemsInContainer -ContainerId $tcmItemId_NewsStructureGroup).Count | Should -Be $before
        }
        It "Removes and adds component presentations" {
            Set-TcmPageContent -PageId $prototypeCopy.Id -RemoveComponentId $component.Id | Out-Null
            @((Get-TcmPageContent -PageId $prototypeCopy.Id).Regions[0].ComponentPresentations).Count | Should -Be 0
            Set-TcmPageContent -PageId $prototypeCopy.Id -AddComponentId $component.Id -RegionName Article | Out-Null
            @((Get-TcmPageContent -PageId $prototypeCopy.Id).Regions[0].ComponentPresentations).Count | Should -Be 1
        }
    }

    Context "Find-TcmItem advanced search" {
        It "Finds components by schema" {
            @(Find-TcmItem -SchemaId $tcmItemId_NewsArticleSchema -ContainerId $tcmPublicationId_ExampleContent).Count | Should -BeGreaterThan 0
        }
        It "Finds components by field value" {
            $headline = (Get-TcmItemField -ItemId $tcmItemId_NewsArticleComponent -FieldName headline).Content.headline
            $firstWord = ($headline -split '\s+')[0]
            $results = Find-TcmItem -SchemaId $tcmItemId_NewsArticleSchema -FieldName headline -FieldValue "$firstWord*" -ContainerId $tcmPublicationId_ExampleContent
            $results.Id | Should -Contain $tcmItemId_NewsArticleComponent
        }
        It "Requires -SchemaId with -FieldName" {
            $errors = $null
            Find-TcmItem -FieldName headline -FieldValue x -ErrorVariable errors -ErrorAction SilentlyContinue
            $errors.Count | Should -BeGreaterThan 0
        }
    }
}

AfterAll {
    Write-Host ("Running " + $cmdletName + " Test Data and Variables cleanup")
    foreach ($id in $script:createdItemIds) {
        try { Remove-TcmItem -ItemId $id -Confirm:$false -ErrorAction Stop }
        catch { Write-Warning "Cleanup could not remove $id : $($_.Exception.Message)" }
    }
}

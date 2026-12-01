param(
    [Parameter(Mandatory)]
    [ValidateSet('win-x64', 'linux-x64', 'osx-arm64')]
    [string]$Runtime,

    [Parameter(Mandatory)]
    [string]$OutputDirectory,

    [ValidatePattern('^\d+\.\d+\.\d+$')]
    [string]$Version
)

$ErrorActionPreference = 'Stop'
$repoRoot = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '../..')).Path
$outputPath = (New-Item -ItemType Directory -Force -Path $OutputDirectory).FullName
$publishRoot = Join-Path $outputPath ("publish-" + [Guid]::NewGuid().ToString('N'))
$windowsPackage = $Runtime -eq 'win-x64'
$suffix = if ($Version) { "$Version-$Runtime" } else { $Runtime }
$extension = if ($windowsPackage) { 'zip' } else { 'tar.gz' }

$tools = @(
    @{
        Name = 'AggregateRooms'
        Project = 'tools/AggregateRooms/AggregateRooms.csproj'
        Output = 'aggregate_rooms'
        PublishOptions = @('-p:PublishSingleFile=true', '-p:IncludeNativeLibrariesForSelfExtract=true')
    },
    @{
        Name = 'Z2R'
        Project = 'CommandLine/CommandLine.csproj'
        Output = 'command_line'
        PublishOptions = @()
    }
)

foreach ($tool in $tools) {
    $publishPath = Join-Path $publishRoot $tool.Name
    $projectPath = Join-Path $repoRoot $tool.Project
    $publishOptions = $tool.PublishOptions
    dotnet publish $projectPath -c Release -r $Runtime --self-contained true -o $publishPath @publishOptions
    if ($LASTEXITCODE -ne 0) { throw "$($tool.Name) publish failed with exit code $LASTEXITCODE." }

    $executable = if ($windowsPackage) { "$($tool.Name).exe" } else { $tool.Name }
    foreach ($requiredFile in @($executable, 'README.txt')) {
        if (!(Test-Path -LiteralPath (Join-Path $publishPath $requiredFile) -PathType Leaf)) {
            throw "Missing $requiredFile in the $($tool.Name) publish output."
        }
    }

    Get-ChildItem -LiteralPath $publishPath -Recurse -File -Filter '*.pdb' | ForEach-Object {
        Remove-Item -LiteralPath $_.FullName
    }

    $archive = Join-Path $outputPath "$($tool.Name)-$suffix.$extension"
    if ($windowsPackage) {
        Compress-Archive -Path (Join-Path $publishPath '*') -DestinationPath $archive -Force
    }
    else {
        # Tar keeps the executable permission on the published apphost.
        tar -czf $archive -C $publishPath .
        if ($LASTEXITCODE -ne 0) { throw "Could not archive $($tool.Name)." }
    }

    if ($env:GITHUB_OUTPUT) { "$($tool.Output)=$archive" >> $env:GITHUB_OUTPUT }
    Write-Output $archive
}

$ErrorActionPreference = 'Stop'

$projectPath = Join-Path $PSScriptRoot 'MusicPillWidget.csproj'
$dotnet = Get-Command dotnet -ErrorAction SilentlyContinue
if ($null -eq $dotnet) {
    throw 'The .NET SDK is required. Install it from https://dotnet.microsoft.com/download.'
}

& $dotnet.Source build $projectPath --configuration Release

if ($LASTEXITCODE -ne 0) {
    exit $LASTEXITCODE
}

$output = Join-Path $PSScriptRoot 'bin\Release\net48\MusicPillWidget.exe'
Write-Host "Built $output"

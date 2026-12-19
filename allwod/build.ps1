param([switch]$TestOnly)
$ErrorActionPreference = 'Stop'
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
dotnet run --project (Join-Path $PSScriptRoot 'tests\ModelChecks.csproj') -c Release
if ($LASTEXITCODE -ne 0) { throw 'Data checks failed.' }
if (!$TestOnly) {
    dotnet publish (Join-Path $PSScriptRoot 'src\AllWod.csproj') -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:PublishTrimmed=false -o (Join-Path $PSScriptRoot 'publish')
    if ($LASTEXITCODE -ne 0) { throw 'Publish failed.' }
}

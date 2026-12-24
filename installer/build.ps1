param([string]$Compiler = "$PSScriptRoot\..\artifacts\nsis\Bin\makensis.exe", [switch]$LocalData)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
$stage = Join-Path $root "artifacts\setup-$([guid]::NewGuid().ToString('N'))"
$output = if ($LocalData) { Join-Path $root 'publish\installers' } else { Join-Path $root 'publish\release' }
New-Item -ItemType Directory -Force -Path $output,$stage | Out-Null
foreach ($app in 'Desk','Editor') {
    dotnet publish "$root\Railway$app\Railway$app.csproj" -c Release -r win-x64 --self-contained true -o "$stage\$app" -p:NuGetAudit=false -p:DebugType=None
    if ($LASTEXITCODE) { throw "Publish failed: $app" }
}

if (!$LocalData) {
    if (Test-Path "$stage\*\data\*.db") { throw 'Use a clean source checkout without local databases' }
    $zip = "$stage\output_gtfs.zip"
    $cache = "$root\scratch\compare\gtfs-20261223.zip"
    if (Test-Path $cache) { Copy-Item $cache $zip }
    else { Invoke-WebRequest -UseBasicParsing 'https://github.com/wensimehrp/chinese-railway-gtfs/releases/download/gtfs-20261223-080106/output_gtfs.zip' -OutFile $zip }
    $p = Start-Process "$stage\Editor\RailwayEditor.exe" -ArgumentList "--build-snapshot `"$zip`"" -Wait -PassThru
    if ($p.ExitCode) { throw 'GTFS snapshot failed' }
    $p = Start-Process "$stage\Editor\RailwayEditor.exe" -ArgumentList '--export-example' -Wait -PassThru
    if ($p.ExitCode) { throw 'Sample export failed' }
    New-Item -ItemType Directory -Force "$stage\Desk\data" | Out-Null
    Copy-Item "$stage\Editor\data\*.db" "$stage\Desk\data"
    $portable = "$stage\RailwayAtlas"
    New-Item -ItemType Directory $portable | Out-Null
    foreach ($app in 'Desk','Editor') { Copy-Item "$stage\$app\*" $portable -Recurse -Force }
    foreach ($ext in 'zip','tar.gz') {
        python -c "import shutil,sys; shutil.make_archive(sys.argv[1], sys.argv[2], sys.argv[3], 'RailwayAtlas')" "$output\RailwayAtlas-Portable-x64" $(if ($ext -eq 'zip') {'zip'} else {'gztar'}) $stage
        if ($LASTEXITCODE) { throw "Archive failed: $ext" }
    }
}
# Both applications resolve packages, drafts and preview relative to the same folder.
$groups = @{Shared=@(); Desk=@(); Editor=@()}
foreach ($app in 'Desk','Editor') {
    $base = "$stage\$app\"
    foreach ($file in Get-ChildItem $base -Recurse -File) {
        $rel = $file.FullName.Substring($base.Length)
        if ($rel -like 'data\*' -and $rel -notin 'data\bay-night.db','data\20261224-gtfs.db' -and (!$LocalData -or $rel -notin 'data\20261224.db','data\20261228.db')) {continue}
        $other = if ($app -eq 'Desk') {'Editor'} else {'Desk'}
        $peer = "$stage\$other\$rel"
        if (Test-Path -LiteralPath $peer) {
            if ($app -eq 'Editor') {continue}
            if ((Get-FileHash $file.FullName).Hash -ne (Get-FileHash $peer).Hash) {throw "Conflicting file: $rel"}
            $groups.Shared += $rel
        } else { $groups[$app] += $rel }
    }
}
if ($LocalData -and ($groups.Shared -like 'data\*').Count -ne 2) {throw 'Missing local snapshots'}
foreach ($group in $groups.Keys) {
    $source = if ($group -eq 'Shared') {'Desk'} else {$group}
    $install = @(); $remove = @()
    foreach ($dir in $groups[$group] | Group-Object {Split-Path $_}) {
        $install += 'SetOutPath "$INSTDIR\{0}"' -f $dir.Name
        if ($dir.Name -eq 'data') {$install += 'SetOverwrite off'}
        foreach ($rel in $dir.Group) {
            $install += 'File "{0}\{1}\{2}"' -f $stage,$source,$rel
            if ($dir.Name -ne 'data') {$remove += 'Delete "$INSTDIR\{0}"' -f $rel}
        }
        if ($dir.Name -eq 'data') {$install += 'SetOverwrite on'}
        elseif ($dir.Name) {$remove += 'RMDir "$INSTDIR\{0}"' -f $dir.Name}
    }
    [IO.File]::WriteAllLines("$stage\$group.nsh", [string[]]$install, [Text.UTF8Encoding]::new($true))
    [IO.File]::WriteAllLines("$stage\Remove$group.nsh", [string[]]$remove, [Text.UTF8Encoding]::new($true))
}
foreach ($app in 'Desk','Editor') {
    & $Compiler /V2 /INPUTCHARSET UTF8 "/DSTAGE=$stage" "/DOUT=$output" "/DAPP=$app" "$PSScriptRoot\setup.nsi"
    if ($LASTEXITCODE) {throw "Installer failed: $app"}
}

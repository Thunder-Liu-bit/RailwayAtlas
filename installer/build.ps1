param([string]$Compiler = "$PSScriptRoot\..\artifacts\nsis\Bin\makensis.exe")
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
$stage = Join-Path $root "artifacts\setup-$([guid]::NewGuid().ToString('N'))"
$output = Join-Path $root 'publish\release'
if (Test-Path "$output\Railway*") { throw 'Use an empty publish/release directory' }
$latest = Import-PowerShellDataFile "$PSScriptRoot\latest.psd1"
New-Item -ItemType Directory -Force -Path $output,$stage | Out-Null
foreach ($app in 'Desk','Editor') {
    dotnet publish "$root\Railway$app\Railway$app.csproj" -c Release -r win-x64 --self-contained true -o "$stage\$app" -p:NuGetAudit=false -p:DebugType=None
    if ($LASTEXITCODE) { throw "Publish failed: $app" }
}

& {
    if (Test-Path "$stage\*\data\*.db") { throw 'Use a clean source checkout without local databases' }
    $zip = "$stage\output_gtfs.zip"
    $cache = "$root\scratch\compare\$($latest.Tag).zip"
    if (Test-Path $cache) { Copy-Item $cache $zip }
    else { Invoke-WebRequest -UseBasicParsing "https://github.com/wensimehrp/chinese-railway-gtfs/releases/download/$($latest.Tag)/output_gtfs.zip" -OutFile $zip }
    $p = Start-Process "$stage\Editor\RailwayEditor.exe" -ArgumentList "--build-snapshot `"$zip`" $($latest.Date) $($latest.Tag) $($latest.Sha256)" -Wait -PassThru
    if ($p.ExitCode) { throw 'GTFS snapshot failed' }
    $fixed = "$stage\Editor\data\RailwayData-20261224.db"
    python -c "import gzip,pathlib,sys; pathlib.Path(sys.argv[2]).write_bytes(gzip.open(sys.argv[1]).read())" "$PSScriptRoot\archive-20261224.db.gz" $fixed
    if ($LASTEXITCODE -or (Get-FileHash $fixed).Hash -ne 'AC74478DCBF5AEDC77FCF501DC5AFBD2E74BDB6F1F2E9E4C9F6FFDAE7F535B26') {throw 'Archive snapshot mismatch'}
    Copy-Item "$stage\Editor\data\RailwayData-*.db" $output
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
        if ($rel -like 'data\*' -and $rel -notin 'data\RailwayData-20261224.db',"data\RailwayData-$($latest.Date).db") {throw "Unexpected $rel"}
        $other = if ($app -eq 'Desk') {'Editor'} else {'Desk'}
        $peer = "$stage\$other\$rel"
        if (Test-Path -LiteralPath $peer) {
            if ($app -eq 'Editor') {continue}
            if ((Get-FileHash $file.FullName).Hash -ne (Get-FileHash $peer).Hash) {throw "Conflicting file: $rel"}
            $groups.Shared += $rel
        } else { $groups[$app] += $rel }
    }
}
if (($groups.Shared -like 'data\*').Count -ne 2) {throw 'Missing timetable snapshots'}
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

param(
    [string]$Compiler = "$PSScriptRoot\..\artifacts\nsis\Bin\makensis.exe",
    [string]$OutputDir = "$PSScriptRoot\..\publish\release",
    [string]$GtfsZip
)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
$project = "$root\RailwayEditor\RailwayEditor.csproj"
$version = ([xml](Get-Content $project -Raw -Encoding UTF8)).Project.PropertyGroup.Version
$latest = Import-PowerShellDataFile "$PSScriptRoot\latest.psd1"
if ($version -notmatch '^\d+\.\d+\.\d+$' -or $latest.Date -notmatch '^\d{8}$' -or $latest.Date -eq '20261224') {
    throw 'Check the Editor version and the rolling snapshot date'
}
if (Test-Path -LiteralPath $OutputDir) {
    if (!(Test-Path -LiteralPath $OutputDir -PathType Container) -or (Get-ChildItem -LiteralPath $OutputDir -Force)) {
        throw "Use an empty output directory: $OutputDir"
    }
}
$output = (New-Item -ItemType Directory -Force -Path $OutputDir).FullName
$stage = (New-Item -ItemType Directory -Path "$root\artifacts\setup-$([guid]::NewGuid().ToString('N'))").FullName
$editor = "$stage\RailwayEditor"

# Turn exactly one verified source ZIP into the rolling snapshot. Never rebuild the archive.
if (!$GtfsZip) {
    $GtfsZip = "$root\scratch\compare\$($latest.Tag).zip"
    if (!(Test-Path -LiteralPath $GtfsZip)) {
        $GtfsZip = "$stage\output_gtfs.zip"
        Invoke-WebRequest -UseBasicParsing "https://github.com/wensimehrp/chinese-railway-gtfs/releases/download/$($latest.Tag)/output_gtfs.zip" -OutFile $GtfsZip
    }
}
$zip = (Get-Item -LiteralPath $GtfsZip).FullName
if ((Get-FileHash -LiteralPath $zip).Hash -ne $latest.Sha256) { throw 'Upstream GTFS checksum mismatch' }
dotnet publish $project -c Release -r win-x64 --self-contained true -o $editor -p:NuGetAudit=false -p:DebugType=None
if ($LASTEXITCODE) { throw 'Editor publish failed' }
if (Get-ChildItem $editor -Recurse -Force -Include '*.db*','RailwayDesk*','data','backups','workspace','*.settings.json') {
    throw 'Unexpected application or private data in Editor publish output'
}
$p = Start-Process "$editor\RailwayEditor.exe" -ArgumentList "--build-snapshot `"$zip`" $($latest.Date) $($latest.Tag) $($latest.Sha256)" -WindowStyle Hidden -Wait -PassThru
if ($p.ExitCode) { throw 'GTFS snapshot failed' }
python "$PSScriptRoot\verify_snapshot.py" $zip "$editor\data\RailwayData-$($latest.Date).db" $latest.Date
if ($LASTEXITCODE) { throw 'GTFS comparison failed' }
$fixed = "$editor\data\RailwayData-20261224.db"
python -c "import gzip,pathlib,sys; pathlib.Path(sys.argv[2]).write_bytes(gzip.open(sys.argv[1]).read())" "$PSScriptRoot\archive-20261224.db.gz" $fixed
if ($LASTEXITCODE -or (Get-FileHash $fixed).Hash -ne 'AC74478DCBF5AEDC77FCF501DC5AFBD2E74BDB6F1F2E9E4C9F6FFDAE7F535B26') {
    throw 'Archive snapshot mismatch'
}
$expected = 'RailwayData-20261224.db',"RailwayData-$($latest.Date).db"
if (Compare-Object $expected (Get-ChildItem "$editor\data" -Force).Name) { throw 'Unexpected timetable files' }
Copy-Item "$editor\data\*.db" $output
foreach ($format in 'zip','gztar') {
    python -c "import shutil,sys; shutil.make_archive(sys.argv[1], sys.argv[2], sys.argv[3], 'RailwayEditor')" "$output\RailwayEditor-Portable-x64" $format $stage
    if ($LASTEXITCODE) { throw "Archive failed: $format" }
}

# Generate an explicit uninstall list. Do not overwrite or remove installed data.
$install = @()
$remove = @()
foreach ($dir in Get-ChildItem $editor -Recurse -File -Force | Group-Object DirectoryName) {
    $rel = $dir.Name.Substring($editor.Length)
    $install += 'SetOutPath "$INSTDIR{0}"' -f $rel
    if ($rel -eq '\data') { $install += 'SetOverwrite off' }
    foreach ($file in $dir.Group) {
        $install += 'File "{0}"' -f $file.FullName
        if ($rel -ne '\data') { $remove += 'Delete "$INSTDIR{0}\{1}"' -f $rel,$file.Name }
    }
    if ($rel -eq '\data') { $install += 'SetOverwrite on' }
    elseif ($rel) { $remove += 'RMDir "$INSTDIR{0}"' -f $rel }
}
[IO.File]::WriteAllLines("$stage\Editor.nsh", [string[]]$install, [Text.UTF8Encoding]::new($true))
[IO.File]::WriteAllLines("$stage\RemoveEditor.nsh", [string[]]$remove, [Text.UTF8Encoding]::new($true))
& $Compiler /V2 /INPUTCHARSET UTF8 "/DSTAGE=$stage" "/DOUT=$output" "/DVERSION=$version" "$PSScriptRoot\setup.nsi"
if ($LASTEXITCODE) { throw 'Installer failed' }

$expected += 'RailwayEditor-Setup-x64.exe','RailwayEditor-Portable-x64.zip','RailwayEditor-Portable-x64.tar.gz'
$files = Get-ChildItem -LiteralPath $output -Force | Sort-Object Name
if (Compare-Object $expected $files.Name) { throw 'Unexpected release files' }
$files | ForEach-Object { (Get-FileHash $_.FullName).Hash.ToLowerInvariant() + '  ' + $_.Name } |
    Set-Content "$output\SHA256SUMS.txt" -Encoding ascii
Write-Output "RailwayEditor $version ready in $output"

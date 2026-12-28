$ErrorActionPreference='Stop'
Set-Location "$PSScriptRoot/.."
if (!$env:GODOT) { throw 'Set GODOT to the Godot 4.8 .NET console executable.' }
function Invoke-Checked($program,[string[]]$arguments) {
    & $program @arguments
    if ($LASTEXITCODE) { throw "$program failed with code $LASTEXITCODE" }
}
if (Test-Path build/windows) { throw 'Use a fresh build directory.' }
$out = (New-Item -ItemType Directory build/windows -Force).FullName
Invoke-Checked dotnet @('build','godot/AdventureRogueLikeGodot.csproj')
Invoke-Checked $env:GODOT @('--headless','--path','godot','--import')
$exe = "$out/AdventureRogueLike.exe"
Invoke-Checked $env:GODOT @('--headless','--path','godot','--export-release','Windows Desktop',$exe)
foreach ($file in @($exe,"$out/AdventureRogueLike.pck")) {
    if (!(Test-Path $file) -or (Get-Item $file).Length -eq 0) { throw "Missing $file" }
}
if (!(Get-ChildItem $out -Recurse -Filter spells.json)) { throw 'Missing game data' }
Copy-Item godot/CREDITS.md,godot/assets/Fonts/OFL*.txt $out
foreach ($file in 'LICENSE.txt','COPYRIGHT.txt') {
    Invoke-Checked curl.exe @('-fsSL','--retry','3',"https://raw.githubusercontent.com/godotengine/godot/4.8-stable/$file",'-o',"$out/Godot-$file")
}
$log = "$PWD/build/smoke.log"
$game = Start-Process $exe -ArgumentList "--headless --quit-after 20 --log-file ""$log"" -- --test-fight=Mage:Yeti" -PassThru -WindowStyle Hidden
if (!$game.WaitForExit(90000)) { $game.Kill(); throw 'Game startup timed out' }
Get-Content $log
if ($game.ExitCode -ne 0 -or (Select-String -Path $log -Pattern 'SCRIPT ERROR|Unhandled exception|Failed to load|System\.\w+Exception')) { throw 'Game startup failed' }
[IO.Compression.ZipFile]::CreateFromDirectory($out,"$PWD/build/AdventureRogueLikeForm.zip")
Get-FileHash build/AdventureRogueLikeForm.zip

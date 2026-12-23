# Lefordítja a MANTIS-t a Windowsban lévő .NET Framework fordítóval a dist mappába. A dist\data (jelentések, beállítások) megmarad.
param([switch]$CoreOnly)
$ErrorActionPreference = 'Stop'; $fw = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319'
Push-Location $PSScriptRoot      # relatív útvonalak: a mappa nevében lévő vesszőt a csc félreértené
try {
    $t = 'dist\_uj'; if (Test-Path $t) { Remove-Item $t -Recurse -Force }; New-Item -ItemType Directory -Force $t | Out-Null; $std = '/nologo', '/optimize+', '/nowarn:1685,618,649,169', '/utf8output'
    & "$fw\csc.exe" @std /target:library /out:$t\Mantis.Core.dll /r:System.Web.Extensions.dll src\AssemblyInfo.cs '/recurse:src\core\*.cs'; if ($LASTEXITCODE) { throw 'Mantis.Core: fordítási hiba' }
    & "$fw\csc.exe" @std /target:exe /out:$t\mantis-cli.exe /r:$t\Mantis.Core.dll src\AssemblyInfo.cs src\cli\Program.cs; if ($LASTEXITCODE) { throw 'mantis-cli: fordítási hiba' }
    if (-not $CoreOnly) {
        if (-not (Test-Path assets\Mantis.ico)) { & .\build\Make-MantisIcon.ps1 }
        $refs = 'PresentationCore', 'PresentationFramework', 'WindowsBase', 'System.Xaml', 'System.Drawing', 'System.Windows.Forms', 'System.Core', 'System.Web.Extensions', 'System.Security', 'System.IO.Compression', 'System.IO.Compression.FileSystem', 'System.Data' | ForEach-Object { "/r:$_.dll" }
        & "$fw\csc.exe" @std /target:winexe /out:$t\MANTIS.exe "/lib:$fw\WPF" @refs /r:$t\Mantis.Core.dll /win32icon:assets\Mantis.ico '/resource:lang\lang.tsv,lang.tsv' src\AssemblyInfo.cs '/recurse:src\app\*.cs' '/recurse:src\lumen\*.cs'; if ($LASTEXITCODE) { throw 'MANTIS.exe: fordítási hiba' }
        robocopy assets dist\assets /MIR /NFL /NDL /NJH /NJS /NP | Out-Null
    }
    robocopy analyzers dist\analyzers /MIR /NFL /NDL /NJH /NJS /NP | Out-Null
    robocopy rules dist\rules /MIR /NFL /NDL /NJH /NJS /NP | Out-Null
    foreach ($e in 'MANTIS.exe', 'mantis-cli.exe') { '<?xml version="1.0"?><configuration><startup><supportedRuntime version="v4.0" sku=".NETFramework,Version=v4.8"/></startup><runtime><gcServer enabled="false"/><generatePublisherEvidence enabled="false"/></runtime></configuration>' | Out-File "dist\$e.config" -Encoding utf8 }
    # csere: a futó MANTIS fájljai nem törölhetők, de átnevezhetők; a félretett régieket a következő fordítás törli
    $fut = $false; Get-ChildItem dist -Filter '*.regi' | Remove-Item -Force -ErrorAction SilentlyContinue
    foreach ($n in Get-ChildItem $t -File) { $d = "dist\$($n.Name)"; if (Test-Path $d) { try { Remove-Item $d -Force -ErrorAction Stop } catch { Rename-Item $d "$($n.Name).$(Get-Random).regi"; $fut = $true } }; Move-Item $n.FullName $d }
    Remove-Item $t; if ($fut) { 'A MANTIS éppen fut: zárd be és indítsd újra, hogy az új változatot lásd.' }
    $global:LASTEXITCODE = 0; 'Kész: dist\MANTIS.exe'
} finally { Pop-Location }

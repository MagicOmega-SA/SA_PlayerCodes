$ErrorActionPreference = 'Stop'

$dotnet = (Get-Command dotnet.exe -CommandType Application).Source
$sdkVersion = & $dotnet --version
if ($LASTEXITCODE -ne 0) { throw 'Could not locate the active .NET SDK.' }

$compiler = Join-Path (Split-Path -Parent $dotnet) "sdk\$sdkVersion\Roslyn\bincore\csc.dll"
$framework = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$references = 'mscorlib.dll', 'System.dll', 'System.Core.dll' | ForEach-Object {
    '/reference:' + (Join-Path $framework $_)
}
$uiReferences = 'System.Drawing.dll', 'System.Windows.Forms.dll' | ForEach-Object {
    '/reference:' + (Join-Path $framework $_)
}
$options = '/nologo', '/noconfig', '/nostdlib+', '/platform:anycpu', '/optimize+', '/warnaserror+', '/deterministic+'
$dist = Join-Path $PSScriptRoot 'dist'
$workspace = Split-Path -Parent $PSScriptRoot
$package = Join-Path $workspace '插件\SA_PlayerCodes'
[void][IO.Directory]::CreateDirectory($dist)

Push-Location -LiteralPath $PSScriptRoot
try {
    $deliverables = @()
    foreach ($name in 'SA_PlayerCodes', 'SA_PlayerCodes.nolog') {
        $defines = @()
        if ($name -eq 'SA_PlayerCodes') { $defines += '/define:SA_LOG' }

        $library = Join-Path $dist "$name.dll"
        $hostName = Join-Path $dist "$name.Host.exe"
        $gui = Join-Path $dist "$name.GUI.exe"
        & $dotnet $compiler @options @references /target:library "/out:$library" PlayerLogParser.cs PlayerCodeMonitor.cs PlayerLists.cs HostedRoom.cs
        if ($LASTEXITCODE -ne 0) { throw "Could not build $name.dll." }

        & $dotnet $compiler @options @references @defines /target:exe "/reference:$library" "/out:$hostName" Program.cs
        if ($LASTEXITCODE -ne 0) { throw "Could not build $name.exe." }
        Move-Item -LiteralPath $hostName -Destination (Join-Path $dist "$name.exe") -Force

        & $dotnet $compiler @options @references @uiReferences /target:winexe /main:SA_PlayerCodes.GraphicalProgram "/reference:$library" "/out:$gui" GraphicalProgram.cs MonitorWindow.cs Program.cs
        if ($LASTEXITCODE -ne 0) { throw "Could not build $name.GUI.exe." }
        $deliverables += "$name.dll", "$name.exe", "$name.GUI.exe"
    }
    [void][IO.Directory]::CreateDirectory($package)
    foreach ($file in $deliverables) {
        Copy-Item -LiteralPath (Join-Path $dist $file) -Destination $package -Force
    }
}
finally {
    Pop-Location
}

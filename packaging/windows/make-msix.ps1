# Builds the Microsoft Store package: dist\Threeward-<version>.msix, plus the unpacked folder
# dist\msix\ that "Add-AppxPackage -Register dist\msix\AppxManifest.xml" installs for a local test
# (that needs Windows' Developer Mode on). Run it from anywhere in Windows PowerShell:
#     powershell -File packaging\windows\make-msix.ps1 [-Publisher "CN=..."]
# For the Store, pass the Publisher Partner Center shows; the Store signs the package itself.
param([string]$Publisher = "CN=Threeward Local Test")
$ErrorActionPreference = "Stop"
$repo = (Resolve-Path "$PSScriptRoot\..\..").Path
$version = ([xml](Get-Content "$repo\src\Directory.Build.props")).Project.PropertyGroup.Version
$kit = Get-ChildItem "${env:ProgramFiles(x86)}\Windows Kits\10\bin" -Recurse -Filter makeappx.exe |
       Where-Object FullName -match '\\x64\\' | Sort-Object FullName | Select-Object -Last 1
if (-not $kit) { throw "makeappx.exe not found - install the Windows SDK." }

$stage = "$repo\dist\msix"
if (Test-Path $stage) { Remove-Item $stage -Recurse -Force }
New-Item -ItemType Directory "$stage\Assets" | Out-Null

dotnet publish "$repo\src\PassVault.App\PassVault.App.csproj" -c Release -r win-x64 --self-contained true -o $stage `
    -p:PublishSingleFile=true -p:EnableCompressionInSingleFile=true -p:SatelliteResourceLanguages=en -p:DebugType=none -nologo -v q
if ($LASTEXITCODE) { throw "publish failed" }

(Get-Content "$PSScriptRoot\AppxManifest.xml" -Raw).Replace("@VERSION@", $version).Replace("@PUBLISHER@", $Publisher) |
    Set-Content "$stage\AppxManifest.xml" -Encoding UTF8

# The Store's logo sizes, drawn from the 256px icon.
Add-Type -AssemblyName System.Drawing
$source = [System.Drawing.Image]::FromFile("$repo\brand\passvault-256.png")
foreach ($logo in @(@{Name = "Square44x44Logo"; Size = 44}, @{Name = "Square150x150Logo"; Size = 150}, @{Name = "StoreLogo"; Size = 50})) {
    $bitmap = New-Object System.Drawing.Bitmap $logo.Size, $logo.Size
    $g = [System.Drawing.Graphics]::FromImage($bitmap)
    $g.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
    $g.DrawImage($source, 0, 0, $logo.Size, $logo.Size)
    $bitmap.Save("$stage\Assets\$($logo.Name).png", [System.Drawing.Imaging.ImageFormat]::Png)
    $g.Dispose(); $bitmap.Dispose()
}
$source.Dispose()

$msix = "$repo\dist\Threeward-$version.msix"
& $kit.FullName pack /o /d $stage /p $msix | Select-Object -Last 1
if ($LASTEXITCODE) { throw "makeappx failed" }
"$msix  ($([math]::Round((Get-Item $msix).Length / 1MB)) MB)"

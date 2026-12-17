# Build on your PC and copy to the Pi.
# Usage: .\deploy\publish.ps1 -PiHost pi@raspberrypi.local [-Rid linux-arm64]
param(
    [Parameter(Mandatory)] [string] $PiHost,
    [string] $Rid = "linux-arm64",
    [string] $RemoteDir = "~/piproxy"
)

$ErrorActionPreference = "Stop"
$root = Split-Path $PSScriptRoot -Parent
$out = Join-Path $root "publish"

dotnet publish "$root/src/PiProxy/PiProxy.csproj" -c Release -r $Rid -o $out

ssh $PiHost "mkdir -p $RemoteDir"
scp -r "$out" "$root/deploy" "${PiHost}:$RemoteDir/"

Write-Host "`nOn the Pi run:`n  cd $RemoteDir; chmod +x deploy/install.sh; sudo ./deploy/install.sh ./publish"

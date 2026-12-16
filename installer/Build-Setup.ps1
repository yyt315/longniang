param(
    [Parameter(Mandatory=$true)][string]$WixDir,
    [Parameter(Mandatory=$true)][string]$Msi,
    [Parameter(Mandatory=$true)][string]$Setup,
    [Parameter(Mandatory=$true)][string]$Icon,
    [Parameter(Mandatory=$true)][string]$WorkDir,
    [Parameter(Mandatory=$true)][string]$Version,
    [string]$NetFx48Path
)
$ErrorActionPreference='Stop'
Set-StrictMode -Version Latest
$expected='0A3A390C47E639D0F7FC65B21195FEE6B7F65B066F80F70C60FAB191D14B7E40'
if(!$NetFx48Path){
    $NetFx48Path=Join-Path $WorkDir 'NDP48-x86-x64-AllOS-ENU.exe'
    if(!(Test-Path -LiteralPath $NetFx48Path -PathType Leaf)){
        $partial=$NetFx48Path+'.'+[Guid]::NewGuid().ToString('N')+'.tmp'
        try{
            Invoke-WebRequest -UseBasicParsing -Uri 'https://go.microsoft.com/fwlink/?LinkId=2088631' -OutFile $partial -TimeoutSec 250
            if((Get-FileHash -LiteralPath $partial -Algorithm SHA256).Hash -cne $expected){throw 'Microsoft .NET Framework installer SHA-256 mismatch.'}
            Move-Item -LiteralPath $partial -Destination $NetFx48Path
        }finally{if(Test-Path -LiteralPath $partial){Remove-Item -LiteralPath $partial}}
    }
}
$NetFx48Path=(Resolve-Path -LiteralPath $NetFx48Path).ProviderPath
if((Get-FileHash -LiteralPath $NetFx48Path -Algorithm SHA256).Hash -cne $expected){throw 'Microsoft .NET Framework installer SHA-256 mismatch.'}
$wixobj=Join-Path $WorkDir 'Setup.wixobj'
$candle=@('-nologo','-arch','x86','-ext','WixBalExtension','-ext','WixUtilExtension',"-dVersion=$Version","-dAppMsi=$Msi","-dNetFx48=$NetFx48Path","-dIcon=$Icon","-dLicense=$PSScriptRoot\Install.rtf","-dSetupLoc=$PSScriptRoot\Setup.zh-CN.wxl")
& (Join-Path $WixDir 'candle.exe') @candle -out $wixobj (Join-Path $PSScriptRoot 'Setup.wxs') | Out-Host
if($LASTEXITCODE){throw "Setup compile failed: $LASTEXITCODE"}
& (Join-Path $WixDir 'light.exe') -nologo -ext WixBalExtension -ext WixUtilExtension -spdb -out $Setup $wixobj | Out-Host
if($LASTEXITCODE){throw "Setup link failed: $LASTEXITCODE"}
Get-Item -LiteralPath $Setup

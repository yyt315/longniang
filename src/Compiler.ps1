$ErrorActionPreference='Stop'
$fx="$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
$refs=@('/nologo','/utf8output','/optimize+','/platform:x64','/codepage:65001',"/r:$fx\WPF\PresentationCore.dll","/r:$fx\WPF\PresentationFramework.dll","/r:$fx\WPF\WindowsBase.dll",'/r:System.Xaml.dll','/r:Microsoft.CSharp.dll','/r:System.Web.Extensions.dll','/r:System.Web.dll','/r:System.Net.Http.dll','/r:System.Security.dll','/r:System.Windows.Forms.dll','/r:System.Drawing.dll','/r:System.IO.Compression.dll','/r:System.IO.Compression.FileSystem.dll')

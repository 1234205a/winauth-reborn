param(
    [string]$OutDir = '',
    [switch]$CleanSymbols
)

$ErrorActionPreference = 'Stop'

$src  = $PSScriptRoot
if ([string]::IsNullOrWhiteSpace($OutDir)) {
    $dist = Join-Path $src 'dist\WinAuth'
} else {
    $dist = $OutDir
}

$msbuild = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\MSBuild.exe'
$csc     = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe'

if (-not (Test-Path $msbuild)) {
    throw "MSBuild 4.0 not found at $msbuild"
}
if (-not (Test-Path $csc)) {
    throw "csc.exe not found at $csc"
}

$pkgRoot = Join-Path $src 'Net4.5\packages'
New-Item -ItemType Directory -Force $pkgRoot | Out-Null

# 自动恢复所需的 NuGet 依赖包
$nugetPkgs = @(
    @{ Id = 'BouncyCastle'; Ver = '1.7.0'; Check = 'lib\Net40-Client\BouncyCastle.Crypto.dll' },
    @{ Id = 'HtmlRenderer.Core'; Ver = '1.5.0.5'; Check = 'lib\net45\HtmlRenderer.dll' },
    @{ Id = 'HtmlRenderer.WinForms'; Ver = '1.5.0.6'; Check = 'lib\net45\HtmlRenderer.WinForms.dll' },
    @{ Id = 'SharpZipLib'; Ver = '0.86.0'; Check = 'lib\20\ICSharpCode.SharpZipLib.dll' },
    @{ Id = 'Newtonsoft.Json'; Ver = '7.0.1'; Check = 'lib\net45\Newtonsoft.Json.dll' },
    @{ Id = 'NLog'; Ver = '4.2.3'; Check = 'lib\net45\NLog.dll' },
    @{ Id = 'ZXing.Net'; Ver = '0.14.0.1'; Check = 'lib\net40\zxing.dll' },
    @{ Id = 'Microsoft.NETFramework.ReferenceAssemblies.net45'; Ver = '1.0.3'; Check = 'build\.NETFramework\v4.5\mscorlib.dll' }
)

foreach ($pkg in $nugetPkgs) {
    $pkgDir = Join-Path $pkgRoot ("{0}.{1}" -f $pkg.Id, $pkg.Ver)
    $checkPath = Join-Path $pkgDir $pkg.Check
    if (-not (Test-Path $checkPath)) {
        Write-Host ("下载 NuGet 包: {0} {1} ..." -f $pkg.Id, $pkg.Ver)
        $zip = Join-Path $pkgRoot ("{0}.{1}.zip" -f $pkg.Id, $pkg.Ver)
        Invoke-WebRequest ("https://www.nuget.org/api/v2/package/{0}/{1}" -f $pkg.Id, $pkg.Ver) -OutFile $zip -UseBasicParsing
        Expand-Archive $zip $pkgDir -Force
        Remove-Item $zip -Force
    }
}

$ref45 = Join-Path $pkgRoot 'Microsoft.NETFramework.ReferenceAssemblies.net45.1.0.3\build\.NETFramework\v4.5'

Write-Host '=== 1. 使用 MSBuild 4.0 编译 WinAuth Reborn (Release|AnyCPU) ==='
& $msbuild (Join-Path $src 'WinAuth\WinAuth.csproj') `
    /t:Build `
    /p:Configuration=Release `
    /p:Platform=AnyCPU `
    /p:ResGenExecuteAsTool=false `
    /p:GenerateResourceMSBuildRuntime=CurrentRuntime `
    /p:GenerateResourceMSBuildArchitecture=CurrentArchitecture `
    /p:SignAssembly=false `
    /p:FrameworkPathOverride="$ref45" `
    /v:minimal `
    /nologo

if ($LASTEXITCODE -ne 0) {
    throw "MSBuild 编译失败，退出码: $LASTEXITCODE"
}

$binDir = Join-Path $src 'Net4.5\bin\Release'
$objDir = Join-Path $src 'Net4.5\obj\Release'
$exePath = Join-Path $binDir 'WinAuth.exe'
if (-not (Test-Path $exePath)) {
    throw "未找到编译产物: $exePath"
}

Write-Host "=== 2. 复制发布产物到 $dist ==="
if (Test-Path $dist) {
    Remove-Item $dist -Recurse -Force
}
New-Item -ItemType Directory -Force $dist | Out-Null
Copy-Item (Join-Path $binDir '*') $dist -Recurse -Force

if ($CleanSymbols) {
    Get-ChildItem $dist -File | Where-Object { $_.Extension -in '.pdb', '.xml' } | Remove-Item -Force
}

Write-Host '=== 3. 使用 csc.exe 构建多语言卫星程序集 ==='
$asmVer = [System.Reflection.AssemblyName]::GetAssemblyName($exePath).Version.ToString()
$fileVer = [System.Diagnostics.FileVersionInfo]::GetVersionInfo($exePath).FileVersion
Write-Host "WinAuth.exe AssemblyVersion=$asmVer FileVersion=$fileVer"

$cultures = @('zh-CN', 'de')
$tmpDir = Join-Path $src 'obj-sat'
New-Item -ItemType Directory -Force $tmpDir | Out-Null

foreach ($culture in $cultures) {
    $resFile = Join-Path $objDir "WinAuth.Resources.strings.$culture.resources"
    if (-not (Test-Path $resFile)) {
        Write-Warning "未找到资源文件: $resFile，跳过"
        continue
    }
    $outCultureDir = Join-Path $dist $culture
    New-Item -ItemType Directory -Force $outCultureDir | Out-Null
    $csStub = Join-Path $tmpDir "AssemblyInfo.$culture.cs"
    $csContent = @"
using System.Reflection;
[assembly: AssemblyTitle("WinAuth Reborn")]
[assembly: AssemblyProduct("WinAuth Reborn")]
[assembly: AssemblyVersion("$asmVer")]
[assembly: AssemblyFileVersion("$fileVer")]
[assembly: AssemblyCulture("$culture")]
"@
    Set-Content -Path $csStub -Value $csContent -Encoding UTF8
    $outDll = Join-Path $outCultureDir 'WinAuth.resources.dll'
    & $csc /nologo /target:library /optimize+ `
        /nostdlib+ /noconfig `
        /reference:"$ref45\mscorlib.dll" `
        /out:"$outDll" `
        /resource:"$resFile",WinAuth.Resources.strings.$culture.resources `
        "$csStub"
    if ($LASTEXITCODE -ne 0) {
        throw "卫星程序集 $culture 编译失败，退出码: $LASTEXITCODE"
    }
    Write-Host "已生成: $outDll"
}

Write-Host '=== 4. 构建完成 ==='
Write-Host ("WinAuth.exe 大小: {0:N0} 字节" -f (Get-Item (Join-Path $dist 'WinAuth.exe')).Length)

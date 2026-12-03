param(
    [string]$ExePath = (Join-Path $PSScriptRoot '..\Output\Modern\Release\x64\NanaZipModern.exe')
)

$ErrorActionPreference = 'Stop'

if (-not (Test-Path -LiteralPath $ExePath)) {
    throw "未找到可执行文件: $ExePath"
}

$resolvedExe = (Resolve-Path -LiteralPath $ExePath).Path
$openCommand = "`"$resolvedExe`" `"%1`""
$dirCommand = "`"$resolvedExe`" `"%V`""
$iconValue = "`"$resolvedExe`",0"

$extensions = @(
    '.7z', '.zip', '.rar', '.tar', '.gz', '.tgz',
    '.bz2', '.tbz2', '.xz', '.txz', '.zst', '.tzst',
    '.lz4', '.lz5', '.br', '.iso', '.wim', '.esd',
    '.cab', '.arj', '.lzh', '.jar', '.apk', '.xpi',
    '.deb', '.rpm', '.dmg', '.vhd', '.vhdx', '.cpio', '.001'
)

function Ensure-Key {
    param([string]$Path)
    if (-not (Test-Path -LiteralPath $Path)) {
        New-Item -Path $Path -Force | Out-Null
    }
}

# 1. Applications\NanaZipModern.exe (Open With list + SupportedTypes)
$appKey = 'HKCU:\Software\Classes\Applications\NanaZipModern.exe'
Ensure-Key $appKey
Set-ItemProperty -LiteralPath $appKey -Name 'FriendlyAppName' -Value 'NanaZip Modern' -Type String
Ensure-Key "$appKey\DefaultIcon"
Set-Item -LiteralPath "$appKey\DefaultIcon" -Value $iconValue
Ensure-Key "$appKey\shell\open"
Set-ItemProperty -LiteralPath "$appKey\shell\open" -Name 'FriendlyAppName' -Value 'NanaZip Modern' -Type String
Ensure-Key "$appKey\shell\open\command"
Set-Item -LiteralPath "$appKey\shell\open\command" -Value $openCommand

$supportedTypesKey = "$appKey\SupportedTypes"
Ensure-Key $supportedTypesKey
foreach ($ext in $extensions) {
    New-ItemProperty -LiteralPath $supportedTypesKey -Name $ext -Value '' -PropertyType String -Force | Out-Null
}

# 2. ProgID: NanaZipModern.Archive
$progIdKey = 'HKCU:\Software\Classes\NanaZipModern.Archive'
Ensure-Key $progIdKey
Set-Item -LiteralPath $progIdKey -Value 'NanaZip Modern Archive'
Set-ItemProperty -LiteralPath $progIdKey -Name 'FriendlyTypeName' -Value 'NanaZip Modern 压缩包' -Type String
Ensure-Key "$progIdKey\DefaultIcon"
Set-Item -LiteralPath "$progIdKey\DefaultIcon" -Value $iconValue
Ensure-Key "$progIdKey\Application"
Set-ItemProperty -LiteralPath "$progIdKey\Application" -Name 'ApplicationName' -Value 'NanaZip Modern' -Type String
Set-ItemProperty -LiteralPath "$progIdKey\Application" -Name 'ApplicationDescription' -Value '现代线性风格文件归档与压缩工作台' -Type String
Set-ItemProperty -LiteralPath "$progIdKey\Application" -Name 'ApplicationIcon' -Value "$resolvedExe,0" -Type String
Ensure-Key "$progIdKey\shell\open"
Set-ItemProperty -LiteralPath "$progIdKey\shell\open" -Name 'FriendlyAppName' -Value 'NanaZip Modern' -Type String
Ensure-Key "$progIdKey\shell\open\command"
Set-Item -LiteralPath "$progIdKey\shell\open\command" -Value $openCommand

# 3. Default Apps Capabilities + RegisteredApplications
$capKey = 'HKCU:\Software\NanaZipModern\Capabilities'
$assocKey = "$capKey\FileAssociations"
Ensure-Key $capKey
Set-ItemProperty -LiteralPath $capKey -Name 'ApplicationName' -Value 'NanaZip Modern' -Type String
Set-ItemProperty -LiteralPath $capKey -Name 'ApplicationDescription' -Value '现代线性风格文件归档与压缩工作台' -Type String
Ensure-Key $assocKey
foreach ($ext in $extensions) {
    Set-ItemProperty -LiteralPath $assocKey -Name $ext -Value 'NanaZipModern.Archive' -Type String
}

$regAppsKey = 'HKCU:\Software\RegisteredApplications'
Ensure-Key $regAppsKey
Set-ItemProperty -LiteralPath $regAppsKey -Name 'NanaZipModern' -Value 'Software\NanaZipModern\Capabilities' -Type String

# 4. Per-extension OpenWithProgids + SystemFileAssociations classic menu
foreach ($ext in $extensions) {
    $openWithKey = "HKCU:\Software\Classes\$ext\OpenWithProgids"
    Ensure-Key $openWithKey
    New-ItemProperty -LiteralPath $openWithKey -Name 'NanaZipModern.Archive' -Value '' -PropertyType String -Force | Out-Null

    $sysAssocShell = "HKCU:\Software\Classes\SystemFileAssociations\$ext\shell\NanaZipModernOpen"
    Ensure-Key $sysAssocShell
    Set-Item -LiteralPath $sysAssocShell -Value '用 NanaZip Modern 打开'
    Set-ItemProperty -LiteralPath $sysAssocShell -Name 'Icon' -Value "$resolvedExe,0" -Type String
    Ensure-Key "$sysAssocShell\command"
    Set-Item -LiteralPath "$sysAssocShell\command" -Value $openCommand
}

# 5. Directory & Directory\Background classic context menus
foreach ($dirShell in @(
    'HKCU:\Software\Classes\Directory\shell\NanaZipModernOpen',
    'HKCU:\Software\Classes\Directory\Background\shell\NanaZipModernOpen'
)) {
    Ensure-Key $dirShell
    Set-Item -LiteralPath $dirShell -Value '在 NanaZip Modern 中打开'
    Set-ItemProperty -LiteralPath $dirShell -Name 'Icon' -Value "$resolvedExe,0" -Type String
    Ensure-Key "$dirShell\command"
    Set-Item -LiteralPath "$dirShell\command" -Value $dirCommand
}

# 6. Notify Windows Shell to refresh Open With & association caches
Add-Type -Namespace Win32 -Name ShellNotify -MemberDefinition @'
[System.Runtime.InteropServices.DllImport("shell32.dll")]
public static extern void SHChangeNotify(uint wEventId, uint uFlags, System.IntPtr dwItem1, System.IntPtr dwItem2);
'@
[Win32.ShellNotify]::SHChangeNotify(0x08000000, 0x0000, [IntPtr]::Zero, [IntPtr]::Zero)

Write-Output "Registered NanaZip Modern for $($extensions.Count) archive extensions -> $resolvedExe"

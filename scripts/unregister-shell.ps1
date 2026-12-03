$ErrorActionPreference = 'Stop'

$extensions = @(
    '.7z', '.zip', '.rar', '.tar', '.gz', '.tgz',
    '.bz2', '.tbz2', '.xz', '.txz', '.zst', '.tzst',
    '.lz4', '.lz5', '.br', '.iso', '.wim', '.esd',
    '.cab', '.arj', '.lzh', '.jar', '.apk', '.xpi',
    '.deb', '.rpm', '.dmg', '.vhd', '.vhdx', '.cpio', '.001'
)

foreach ($path in @(
    'HKCU:\Software\Classes\Applications\NanaZipModern.exe',
    'HKCU:\Software\Classes\NanaZipModern.Archive',
    'HKCU:\Software\NanaZipModern',
    'HKCU:\Software\Classes\Directory\shell\NanaZipModernOpen',
    'HKCU:\Software\Classes\Directory\Background\shell\NanaZipModernOpen'
)) {
    if (Test-Path -LiteralPath $path) {
        Remove-Item -LiteralPath $path -Recurse -Force
    }
}

$regAppsKey = 'HKCU:\Software\RegisteredApplications'
if (Test-Path -LiteralPath $regAppsKey) {
    Remove-ItemProperty -LiteralPath $regAppsKey -Name 'NanaZipModern' -ErrorAction SilentlyContinue
}

foreach ($ext in $extensions) {
    $openWithKey = "HKCU:\Software\Classes\$ext\OpenWithProgids"
    if (Test-Path -LiteralPath $openWithKey) {
        Remove-ItemProperty -LiteralPath $openWithKey -Name 'NanaZipModern.Archive' -ErrorAction SilentlyContinue
    }

    $sysAssocShell = "HKCU:\Software\Classes\SystemFileAssociations\$ext\shell\NanaZipModernOpen"
    if (Test-Path -LiteralPath $sysAssocShell) {
        Remove-Item -LiteralPath $sysAssocShell -Recurse -Force
    }
}

Add-Type -Namespace Win32 -Name ShellNotify -MemberDefinition @'
[System.Runtime.InteropServices.DllImport("shell32.dll")]
public static extern void SHChangeNotify(uint wEventId, uint uFlags, System.IntPtr dwItem1, System.IntPtr dwItem2);
'@
[Win32.ShellNotify]::SHChangeNotify(0x08000000, 0x0000, [IntPtr]::Zero, [IntPtr]::Zero)

Write-Output 'Unregistered NanaZip Modern shell entries from HKCU.'

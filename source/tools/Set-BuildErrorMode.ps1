# Child build tools inherit this mode. Surface CLI failures in the console.
if ($env:OS -eq 'Windows_NT') {
    if (-not ('Deadfire.Build.ErrorMode' -as [type])) {
        Add-Type -TypeDefinition @'
using System.Runtime.InteropServices;
namespace Deadfire.Build {
    public static class ErrorMode {
        [DllImport("kernel32.dll")] public static extern uint GetErrorMode();
        [DllImport("kernel32.dll")] public static extern uint SetErrorMode(uint mode);
    }
}
'@
    }
    [void][Deadfire.Build.ErrorMode]::SetErrorMode([Deadfire.Build.ErrorMode]::GetErrorMode() -bor 3)
}

# Checks that launcher\ZeroHookNative.cs holds the same C# as ZeroHook.ps1. ZeroHook.exe has these helpers built in, and the
# built-in ones win over the script's own: when only one of the two files was changed (or committed), the exe would run
# older helpers than the script expects.
#   powershell -NoProfile -ExecutionPolicy Bypass -File launcher\Test-NativeParity.ps1
# The rule, so that nothing here has to be edited for a new helper:
#   - In ZeroHook.ps1, every here-string with a "namespace ZeroHook" line in it is a helper.
#   - In ZeroHookNative.cs, every "// --- <number>. <name> ... ---" line starts a section.
#   - Both are compared from their first "namespace" line to their end. The first type in it says which belong together.
#   - What stands between the lines "// [exe only]" and "// [/exe only]" is left out: only the exe has it.
#   - The last line of ZeroHookNative.cs is "// --- End ---". New sections go above it.
# Exit code: 0 = the same, 1 = different or missing on one side, 2 = couldn't be checked.
param(
    [string]$Script = (Join-Path (Split-Path -Parent $PSScriptRoot) 'ZeroHook.ps1'),
    [string]$Native = (Join-Path $PSScriptRoot 'ZeroHookNative.cs')
)
$ErrorActionPreference = 'Stop'

function Write-Problem {
    param([string]$Text, [string]$File = 'launcher/ZeroHookNative.cs', [int]$Line = 1)
    Write-Host "  $Text"
    if ($env:GITHUB_ACTIONS) { Write-Host "::error file=$File,line=$Line::$Text" }
}

# The C# of a block from its first namespace on, the type it is known by, and the line that it starts on
function Get-NativeBlock {
    param([string]$Text, [int]$FirstLine)
    $m = [regex]::Match($Text, '(?m)^namespace ZeroHook\b')
    if (-not $m.Success) { return $null }
    $body = $Text.Substring($m.Index).TrimEnd("`n")
    $type = [regex]::Match($body, '(?m)^\s*(?:namespace (?<ns>[\w.]+)|public (?:static |sealed |abstract )*(?:class|struct|enum|interface) (?<name>\w+))(?s:.*?)(?=^\s*public (?:static |sealed |abstract )*(?:class|struct|enum|interface) (?<first>\w+))')
    $name = if ($type.Success) { "$($type.Groups['ns'].Value).$($type.Groups['first'].Value)" } else { '' }
    return [PSCustomObject]@{ Type = $name; Body = $body; Line = $FirstLine + ($Text.Substring(0, $m.Index) -split "`n").Count - 1 }
}

try {
    $ps1 = [System.IO.File]::ReadAllText($Script).Replace("`r`n", "`n")
    $cs = [System.IO.File]::ReadAllText($Native).Replace("`r`n", "`n")

    $errors = $null
    $ast = [System.Management.Automation.Language.Parser]::ParseInput($ps1, [ref]$null, [ref]$errors)
    if (@($errors).Count) { throw "ZeroHook.ps1 has a syntax error in line $($errors[0].Extent.StartLineNumber): $($errors[0].Message)" }
    $inScript = @{}
    foreach ($s in $ast.FindAll({ param($n)
                ($n -is [System.Management.Automation.Language.StringConstantExpressionAst] -or $n -is [System.Management.Automation.Language.ExpandableStringExpressionAst]) -and
                "$($n.StringConstantType)" -like '*HereString' -and ($n.Extent.Text.Contains("`nnamespace ZeroHook") -or $n.Extent.Text.Contains('[DllImport(')) }, $true)) {
        $text = $s.Extent.Text
        if (-not $text.Contains("`nnamespace ZeroHook")) { throw "ZeroHook.ps1, line $($s.Extent.StartLineNumber): this C# is not in a ZeroHook namespace, so it can't be compared" }
        $b = Get-NativeBlock -Text $text.Substring(0, $text.Length - 2).TrimEnd("`n") -FirstLine $s.Extent.StartLineNumber
        if (-not $b.Type) { throw "ZeroHook.ps1, line $($s.Extent.StartLineNumber): this C# has no public type" }
        if ($inScript.ContainsKey($b.Type)) { throw "ZeroHook.ps1 has two C# blocks that start with $($b.Type)" }
        $inScript[$b.Type] = $b
    }

    # Nothing may stand below the end line: it would never be compared
    $end = [regex]::Match($cs, '(?m)^// --- End ---$')
    if (-not $end.Success) { throw 'ZeroHookNative.cs has no "// --- End ---" line' }
    if ($cs.Substring($end.Index + $end.Length).Trim()) { throw 'ZeroHookNative.cs has code below its "// --- End ---" line' }
    $cs = $cs.Substring(0, $end.Index)
    $inNative = @{}
    $heads = @([regex]::Matches($cs, '(?m)^// --- \d+\. (?<name>\w+).*$'))
    for ($i = 0; $i -lt $heads.Count; $i++) {
        $from = $heads[$i].Index
        $to = if ($i + 1 -lt $heads.Count) { $heads[$i + 1].Index } else { $cs.Length }
        $part = [regex]::Replace($cs.Substring($from, $to - $from), '(?ms)^[ \t]*// \[exe only\]\n.*?^[ \t]*// \[/exe only\]\n', '')
        # What stands above a section's first namespace line would never be compared: only comments may
        $ahead = [regex]::Match($part, '(?ms)\A[^\n]*\n(.*?)^namespace ZeroHook\b').Groups[1].Value
        if (@($ahead -split "`n" | Where-Object { $_.Trim() -and $_ -notmatch '^\s*//' }).Count) { throw "ZeroHookNative.cs: section $($heads[$i].Groups['name'].Value) has code above its first namespace line" }
        $b = Get-NativeBlock -Text $part -FirstLine ($cs.Substring(0, $from) -split "`n").Count
        if (-not $b -or -not $b.Type) { throw "ZeroHookNative.cs: section $($heads[$i].Groups['name'].Value) has no public type" }
        if ($inNative.ContainsKey($b.Type)) { throw "ZeroHookNative.cs has two sections that start with $($b.Type)" }
        $b | Add-Member -NotePropertyName Name -NotePropertyValue $heads[$i].Groups['name'].Value
        $inNative[$b.Type] = $b
    }
    if (-not $inScript.Count -or -not $inNative.Count) { throw "no C# found (ZeroHook.ps1: $($inScript.Count) blocks, ZeroHookNative.cs: $($inNative.Count) sections)" }
    # Code before the first section, or a type outside of every section, would never be compared
    $before = $cs.Substring(0, $heads[0].Index)
    if ($before -match '(?m)^\s*(namespace|public) ') { throw 'ZeroHookNative.cs has code before its first section' }
} catch {
    Write-Problem -Text "NOT CHECKED: $($_.Exception.Message)"
    exit 2
}

$bad = 0
foreach ($type in @($inScript.Keys | Sort-Object)) {
    $a = $inScript[$type]
    $b = $inNative[$type]
    if (-not $b) { $bad++; Write-Problem -Text "MISSING: $type is in ZeroHook.ps1 (line $($a.Line)), but in no section of ZeroHookNative.cs"; continue }
    if ($a.Body -ceq $b.Body) { Write-Host "  same: $type ($($b.Name), $($a.Body.Length) characters)"; continue }
    $bad++
    $x = $a.Body -split "`n"; $y = $b.Body -split "`n"
    $at = 0
    while ($at -lt $x.Count -and $at -lt $y.Count -and $x[$at] -ceq $y[$at]) { $at++ }
    Write-Problem -Text "DIFFERENT: $type ($($b.Name)), first in ZeroHook.ps1 line $($a.Line + $at) and ZeroHookNative.cs line $($b.Line + $at)" -Line ($b.Line + $at)
    Write-Host "    ZeroHook.ps1:       $(if ($at -lt $x.Count) { $x[$at].Trim() } else { '(its end)' })"
    Write-Host "    ZeroHookNative.cs:  $(if ($at -lt $y.Count) { $y[$at].Trim() } else { '(its end)' })"
}
foreach ($type in @($inNative.Keys | Sort-Object)) {
    if (-not $inScript.ContainsKey($type)) { $bad++; Write-Problem -Text "MISSING: $type (section $($inNative[$type].Name)) is in ZeroHookNative.cs, but not in ZeroHook.ps1" -Line $inNative[$type].Line }
}
if ($bad) { Write-Host "$bad of the C# helpers differ between ZeroHook.ps1 and ZeroHookNative.cs. Copy the newer text over the older one and commit both files."; exit 1 }
Write-Host "All $($inScript.Count) C# helpers are the same in ZeroHook.ps1 and ZeroHookNative.cs."
exit 0

# PowerShell 7 ships Roslyn. Normalize the syntax tree without modifying string literals.
$ErrorActionPreference = 'Stop'
Set-Location (Split-Path $PSScriptRoot)
Add-Type -Path "$PSHOME\Microsoft.CodeAnalysis.dll"
Add-Type -Path "$PSHOME\Microsoft.CodeAnalysis.CSharp.dll"
Get-ChildItem src,tests -Recurse -Filter *.cs | ForEach-Object {
    $text = Get-Content -LiteralPath $_.FullName -Raw
    $root = [Microsoft.CodeAnalysis.CSharp.CSharpSyntaxTree]::ParseText($text).GetRoot()
    if ($root.ContainsDiagnostics) { throw $root.GetDiagnostics() }
    $formatted = [Microsoft.CodeAnalysis.SyntaxNodeExtensions]::NormalizeWhitespace[Microsoft.CodeAnalysis.SyntaxNode]($root, '    ', [Environment]::NewLine, $false)
    Set-Content -LiteralPath $_.FullName -Value $formatted.ToFullString() -Encoding utf8
}

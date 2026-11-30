# Lever.cs'yi derleyip Assets/Sprites/Manivela/ klasorune Manivela_Kapali/Acik/Taban/Kol.png uretir.
$here = Split-Path -Parent $MyInvocation.MyCommand.Path
$out = [System.IO.Path]::GetFullPath((Join-Path $here "..\..\Assets\Sprites\Manivela"))
Add-Type -TypeDefinition (Get-Content -Raw (Join-Path $here "Lever.cs")) -Language CSharp -ReferencedAssemblies System.Drawing
[LeverArt]::Run($out)

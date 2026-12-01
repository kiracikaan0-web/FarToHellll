# Coffin.cs'yi derleyip Assets/Sprites/Tabut/Tabut.png uretir.
$here = Split-Path -Parent $MyInvocation.MyCommand.Path
$out = [System.IO.Path]::GetFullPath((Join-Path $here "..\..\Assets\Sprites\Tabut"))
Add-Type -TypeDefinition (Get-Content -Raw (Join-Path $here "Coffin.cs")) -Language CSharp -ReferencedAssemblies System.Drawing
[CoffinArt]::Run($out)

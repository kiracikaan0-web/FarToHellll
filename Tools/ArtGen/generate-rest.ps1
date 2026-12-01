# RestPose.cs'yi derleyip Assets/Sprites/SkeletonRest/SkeletonRest_Sheet.png uretir (kamp atesinde dinlenme).
$here = Split-Path -Parent $MyInvocation.MyCommand.Path
$out = [System.IO.Path]::GetFullPath((Join-Path $here "..\..\Assets\Sprites\SkeletonRest"))
Add-Type -TypeDefinition (Get-Content -Raw (Join-Path $here "RestPose.cs")) -Language CSharp -ReferencedAssemblies System.Drawing
[RestPoseArt]::Run($out)

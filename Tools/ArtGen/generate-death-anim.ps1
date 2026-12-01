# RestPose.cs'deki olum animasyonunu uretir: Assets/Sprites/SkeletonDeath/SkeletonDeath_Sheet.png
# (karakterin idle cizimi parcalara bolunur, kemikler teker teker dokulur, en son kafatasi duser)
$here = Split-Path -Parent $MyInvocation.MyCommand.Path
$out = [System.IO.Path]::GetFullPath((Join-Path $here "..\..\Assets\Sprites\SkeletonDeath"))
Add-Type -TypeDefinition (Get-Content -Raw (Join-Path $here "RestPose.cs")) -Language CSharp -ReferencedAssemblies System.Drawing
[RestPoseArt]::RunDeath($out)

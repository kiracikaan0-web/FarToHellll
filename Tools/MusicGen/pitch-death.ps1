# Oyundaki olum sesinin perdesini ORIJINAL kayittan yeniden hesaplar (ust uste tizlesmez).
#   kaynak: Assets/Resources/SFX/Death/PlayerDeath_Orijinal.wav (kullanicinin kaydi)
#   cikti : Assets/Resources/SFX/Feel/PlayerDeath.wav (oyunda calan)
# Ornek: -semitones 2 (biraz tiz), 4 (daha tiz), 0 (orijinal), -2 (daha kalin)
param([double]$semitones = 2)
$here = Split-Path -Parent $MyInvocation.MyCommand.Path
$sfx = [System.IO.Path]::GetFullPath((Join-Path $here "..\..\Assets\Resources\SFX"))
Add-Type -TypeDefinition (Get-Content -Raw (Join-Path $here "PitchShift.cs")) -Language CSharp
[PitchShift]::Run((Join-Path $sfx "Death\PlayerDeath_Orijinal.wav"), (Join-Path $sfx "Feel\PlayerDeath.wav"), $semitones)

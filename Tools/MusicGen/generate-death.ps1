# DeathSound.cs'yi derleyip YEDEK olum seslerini uretir (oyunda calmaz):
#  - Assets/Resources/SFX/Death/PlayerDeath_Ciglik.wav : sentez erkek cigligi
#  - Assets/Resources/SFX/Death/PlayerDeath_Koro.wav   : koro/darbe versiyonu
# Oyunda calan olum sesi kullanicinin kendi kaydi: Assets/Resources/SFX/Feel/PlayerDeath.wav (bu script ona DOKUNMAZ).
# Yedeklerden birini oyunda kullanmak icin onu Feel klasorune PlayerDeath.wav adiyla kopyala.
$here = Split-Path -Parent $MyInvocation.MyCommand.Path
$root = [System.IO.Path]::GetFullPath((Join-Path $here "..\..\Assets\Resources\SFX"))
Add-Type -TypeDefinition (Get-Content -Raw (Join-Path $here "DeathSound.cs")) -Language CSharp
[DeathSound]::RunScream((Join-Path $root "Death\PlayerDeath_Ciglik.wav"))
[DeathSound]::Run((Join-Path $root "Death\PlayerDeath_Koro.wav"))

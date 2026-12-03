# Geliştirici rehberi

| Dizin | İçerik |
| --- | --- |
| src/ | C# Windows Forms arayüzü, indirme motoru ve tarayıcıyla native messaging iletişimi |
| opera/ | Opera ve Chrome için aynı Manifest V3 eklentisi |
| installer/ | Inno Setup betiği ve paketle dağıtılan GPL metni |
| tests/ | Eklenti birim testleri ve Windows aktarım, kuyruk ve arayüz testleri |
| youtube-tools/ | Kurulumla dağıtılan Node.js ve yt-dlp araçlarının lisans metinleri |

## Masaüstü uygulamasını derleyin

Windows’ta PowerShell’i depo kökünde açın. Betik, bilgisayarda yüklü .NET Framework 4.x C# derleyicisini kullanır.

~~~powershell
.\build.ps1
.\Akis.exe
~~~

Derlemeyi çalıştırmak o Windows hesabındaki Akış verilerini kullanır. Ayrı bir geliştirme ortamı istiyorsanız farklı bir Windows hesabı kullanın. Uygulama tek örnek çalışır.

## Testleri çalıştırın

Node.js 24 ile eklenti testlerini depo kökünde çalıştırabilirsiniz.

~~~powershell
node --test tests/worker.test.cjs
~~~

Windows aktarım testi yerel HTTP sunucusu ve geçici bir kuyruk kullanır. Sürdürme, sunucu yanıtının değişmesi, eksik dosya ve hız sınırı senaryolarını çalıştırmak için aşağıdaki komutları kullanın.

~~~powershell
$testDir = New-Item -ItemType Directory (Join-Path $env:TEMP ("akis-test-" + [guid]::NewGuid()))
$csc = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
$sources = (Get-ChildItem src/*.cs).FullName
& $csc /nologo /codepage:65001 /main:Akis.TransferCheck "/out:$testDir\test.exe" /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.Web.Extensions.dll /r:System.Net.Http.dll $sources tests/TransferCheck.cs
if ($LASTEXITCODE -ne 0) { throw "Derleme başarısız" }
& "$testDir\test.exe" "$testDir\dosyalar"
~~~

## Video araçları ve kurulum paketi

2.7.0 paketindeki yardımcı araçlar FFmpeg Essentials 9.0.2, yt-dlp 2026.11.23 ve Node.js 24.21.0’dır. Aynı dosyalarla çalışmak için 2.7.0 sürümünü kurun ve aşağıdaki komutları kullanın. Kaynak deponun klonu bu büyük ikili dosyaları içermez.

~~~powershell
$appDir = Join-Path $env:LOCALAPPDATA 'Programs\Akis'
Copy-Item "$appDir\ffmpeg.exe" .
Copy-Item "$appDir\youtube-tools\yt-dlp.exe","$appDir\youtube-tools\node.exe" youtube-tools/
New-Item -ItemType Directory -Force installer/build | Out-Null
.\build.ps1 -OutputPath installer/build/Akis.exe
ISCC installer/Akis.iss
~~~

Son komut için Inno Setup 6 kurulu olmalı ve ISCC komutu PATH üzerinden erişilebilir olmalıdır. Çıktı depo kökündeki Akis-Setup.exe dosyasıdır. Araçların lisans metinleri [FFmpeg](../FFmpeg-LICENSE.txt), [yt-dlp](../youtube-tools/yt-dlp-LICENSE.txt) ve [Node.js](../youtube-tools/node-LICENSE.txt) dosyalarında yer alır.

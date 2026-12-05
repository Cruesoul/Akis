# 2.7.0 güvenlik test sonuçları

5 Aralık 2026 · Windows x64 · 806ac39. Üretim Main yerine her C# testinin kendi giriş noktası .NET Framework csc ile derlendi. Test dizinleri geçici, HTTP sunucuları 127.0.0.1, örnek dosyalar sentetiktir. Gerçek hesap, tarayıcı profili veya harici indirme sitesi test hedefi olmadı.

| Test | Çalıştırılan kontrol | Sonuç |
|---|---|---|
| T01 SessionFileCheck | Tam ve eksik tarayıcı aktarımı, kayıt, bayt eşitliği, parça temizliği | Geçti |
| T02 TransferCheck | Normal, devam, değişen kaynak, yenileme eşleşmesi ve reddi, 416, kesik içerik, hız, ad çakışması ve ayrılmış ad | Geçti |
| T03 ParallelCheck | Segment baytları, doğrulayıcı değişince geri dönüş, üç görev ve bağımsız duraklatma | Geçti |
| T04 ThemeCheck | Üç tema, seçim ve kompakt düzenin yeniden yüklenmesi | Geçti |
| T05 QueueFeaturesCheck | Toplu işlem, çift/geçersiz URL, klasör seçimi, zamanlama, alan kontrolü | Geçti |
| T06 RowMenuCheck | Tekrar indir, kısmi dosyayı koru, silme reddi ve onaylanan hedef | Geçti |
| T07 QueueCheck | Sıra önceliği, gecikme sırasında ilerleme, 503 tekrar denemesi | Geçti |
| T08 CurlResumeCheck | Yerel ETag ve HTTP Range sunucusu, 12.550.000 bayt sentetik referans. İki duraklatmada ofsetler 1.056.768 ve 2.113.536, kısmi dosya referansın ön ekiyle aynı | Geçti |
| T09 node --test tests/worker.test.cjs | Eklenti işçisi ve mesaj köprüsü, oturumlu işlemde çapraz origin, gizli ve devre dışı gönderici reddi dahil | 19 geçti, 0 başarısız, 0 atlandı |
| T10 tests/SecurityAuditCheck.cs (yeni) | Kısa ve boş native çerçeve, bitmemiş yayın listesi, göreli segment ve geçersiz kalite; reddedilen iş kuyruğa yazılmadı | Beş negatif kontrol geçti. Ayrı gözlem: sahte ticket kuyruk JSON'unda okunabildi (A01). |
| T11 NTFS ve motor varsayılanı | Yeni testin işaretleyip taşıdığı dosyada Get-Content -Stream Zone.Identifier; paketli ffmpeg.exe -hide_banner -h protocol=tls | ZoneId=3 ve tls_verify default true okundu |
| T12 Git geçmişi | Yerel --all erişimli 3 commit, 68 ayrı blob ve commit mesajlarında PEM özel anahtar, GitHub, Slack ve AWS erişim kimliği örüntüleri | 0 eşleşme. Serbest biçimli parola ve Git dışı release dosyalarına ilişkin sonuç üretmez. |
| T13 PE envanteri | Yerel ikililerde SHA-256 ve gömülü sertifika tablosunun uzunluğu | Aşağıdaki değerler okundu. Zincir güveni veya katalog imzası doğrulanmadı. |

| Dosya | SHA-256 | Sertifika tablosu (bayt) |
|---|---|---:|
| Akis-Setup.exe | e660cccf1fbcba43dd1f8f9aa760cd92e1627acce7605ab248b632b952802653 | 0 |
| ffmpeg.exe | 3256173f3f8bffd7df12227c68adf68025edb1832273a9530688a7bb1ed8edec | 0 |
| youtube-tools/node.exe | ba4e6d110e8c1592a1ecd390f6b05f3da124b13871a5be62b341a07a853c6c32 | 15688 |
| youtube-tools/yt-dlp.exe | 622ed48023cac1daa52a3bf3a6ac38f03514de214b5f0fa069389fd0f6d17e5c | 0 |

## Yeni kontrolü tekrarlama

Depo kökünde PowerShell ile çalıştırılır. Çıktı ve kuyruk geçici dizine gider. NTFS akışı destekleyen bir birim gerekir.

~~~powershell
$qa = New-Item -ItemType Directory -Path (Join-Path $env:TEMP ([guid]::NewGuid()))
$exe = Join-Path $qa.FullName SecurityAuditCheck.exe
$sources = @(Get-ChildItem src/*.cs,tests/SecurityAuditCheck.cs | ForEach-Object FullName)
& "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /codepage:65001 /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.Web.Extensions.dll /r:System.Net.Http.dll /main:Akis.SecurityAuditCheck "/out:$exe" $sources
if ($LASTEXITCODE) { throw 'Derleme başarısız' }
& $exe $qa.FullName
~~~

İlk derleme çağrısında göreli joker yol eski csc ile çözülemedi. Tam kaynak yollarıyla tekrar derleme ve koşum başarılı oldu.

## Çalıştırılmayanlar

Temiz Windows VM'de kurulum/yükseltme/kaldırma, standart kullanıcılar arası ACL, gerçek Chrome ve Opera host kaydı, kendinden imzalı veya yanlış adlı sertifikayla tam motor matrisi, DNS/yönlendirme politikası, süreç öldürme sonrası kurtarma, eşzamanlı reparse yarışları, FAT/SMB işaretleme, motorun gerçek güncellemesi ve CVE/veri tabanı eşlemesi bu koşuda doğrulanmadı. Sekiz C# programının başarısı bu senaryoları kapsamaz. Resmî mağaza metinleri yalnız belge olarak okundu.

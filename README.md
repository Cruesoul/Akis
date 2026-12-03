# Akış

Akış, Chrome ve Opera indirmelerini Windows’ta kalıcı bir kuyruğa alır. Varsayılan olarak dosyaları sırayla indirir. Ayarlar’dan eşzamanlı indirme sayısını üçe kadar çıkarabilirsiniz.

**[Windows için Akış 2.7.0 kurulumunu indir](https://github.com/Cruesoul/Akis/releases/download/v2.7.0/Akis-Setup.exe)** · [English quick start](docs/quick-start.en.md) · [Sürüm notları](docs/surumler.md)

Windows 10 ve üzeri x64 sistemlerde çalışır. Arayüz Türkçedir. Chrome ve Opera aynı eklentiyi kullanır.

![Performans temasında iki bekleyen ve bir tamamlanmış örnek indirme](docs/performans.png)

## İlk kurulum

1. **Akis-Setup.exe** dosyasını çalıştırın. Kurulum, uygulamayı Windows hesabınıza yükler ve oturum açtığınızda arka planda başlatır.
2. Akış’ta **Tarayıcı eklentisi** düğmesine basıp klasör yolunu kopyalayın.
3. Chrome’da `chrome://extensions`, Opera’da `opera://extensions` sayfasını açın. **Geliştirici modu** seçeneğini açıp **Paketlenmemiş uzantı yükle** ile kopyalanan klasörü seçin.
4. Eklentiyi açın. **Masaüstü bağlı** göstergesi bağlantının hazır olduğunu belirtir.

Pencereyi kapattığınızda indirmeler sürer. Bildirim alanındaki Akış simgesine gelerek etkin dosyayı ve hızını görebilirsiniz. Çift tıklayarak pencereyi açabilir, sağ tıklayıp **Çıkış** ile uygulamayı kapatabilirsiniz.

### İlk indirmeyi kontrol edin

Tarayıcı eklentisini açıp **Tarayıcı indirmelerini yakala** seçeneğini etkinleştirin. Bir dosya bağlantısına tıklayın. Akış penceresinde dosya adı, ilerleme yüzdesi ve hız görünür. Video için gönderinin kendi sayfasını açıp oynatın ve eklentide **Kuyruğa ekle** düğmesine basın. X ve Facebook’ta 2.6.1 sürümü önce oynatıcıyla veya gönderiyle eşleşen videoyu gösterir.

**Masaüstü bağlı** yazısı görünmüyorsa Akış’ı bir kez açın. Bir güncellemeden sonra eklenti sayfasındaki **Yeniden yükle** düğmesine basın ve video sekmesini yenileyin. Sorun sürerse [hata bildirimi açabilirsiniz](https://github.com/Cruesoul/Akis/issues/new/choose).

## Dosya ve video indirme

- **Dosya bağlantısına tıklayın.** Eklentide **Tarayıcı indirmelerini yakala** açıkken yeni HTTP ve HTTPS indirmeleri kuyruğa gider. Masaüstü uygulaması kapalıysa otomatik açılır. Tarayıcının çok hızlı tamamladığı dosyalar Opera’da kalabilir.
- **Video indirmek için** videoyu oynatın, eklentiyi açın ve istediğiniz kaynağın yanındaki **Kuyruğa ekle** düğmesine basın. Liste açıkken oynatmayı başlattıysanız **Yenile** düğmesini kullanın. Eklenti hem sayfadaki video bağlantılarını hem de sekmenin medya isteklerini inceler.
- **Elle eklemek için** masaüstünde **Bağlantı ekle** düğmesine basıp doğrudan dosya adresini yapıştırın.
- **Duraklatmak için** bir satır seçip **Duraklat** düğmesine basın. **Kuyruğu duraklat** etkin aktarımı da durdurur. Uygulamayı kapatıp açtığınızda kuyruk korunur. Sunucu bayt aralıklarını ve dosya sürümü doğrulamasını destekliyorsa aktarım kaldığı yerden devam eder.
- **Dosyayı bulmak için** tamamlanan satırı seçip **Klasörde göster** düğmesine basın. Varsayılan hedef, kullanıcı profilinizin altındaki `Downloads\Akış` klasörüdür. **Kayıt klasörünü seç** seçimi bundan sonra kuyruğa eklenecek indirmelere uygulanır. Aynı adlı dosyalar ayrı adlarla saklanır.

Masaüstü bir dosyayı kaydederken Opera’nın özgün indirmesi duraklatılır. Eklenti dakikada bir durumu denetler. Aktarım tamamlanınca özgün isteği iptal eder. Masaüstü aktarımı hata verirse Opera’nın özgün isteğini sürdürmeyi dener. Tarayıcı bu sırada açık olmalıdır. İndirmeyi elle eklerseniz veya video listesinden başlatırsanız hata bilgisi masaüstünde görünür.

Dosya satırına sağ tıklayarak bağlantıyı kopyalayabilir veya klasörü açabilirsiniz. **Listeden sil**, tamamlanmış veya kısmi dosyayı diskte bırakır. **Listeden ve klasörden sil**, gösterilen dosyayı onayınızla kalıcı olarak siler. **Tekrar indir**, tamamlanan dosyayı korur ve bağlantıyı güncel kayıt klasörüne yeniden indirmek üzere kuyruğa alır.

## Oturum gerektiren dosyalar

Dosyanın bulunduğu HTTPS sitesine giriş yapın. Eklentide **Bu sitedeki dosya bağlantılarında oturumumu kullan** seçeneğini açın. Aynı siteye ait dosya bağlantısına tıklayın veya uzantısız adresler için **Oturumlu dosya bağlantısı** alanına adresi yapıştırıp **Akış’a kaydet** düğmesine basın. Aktarım boyunca sekmeyi açık tutun. Tarayıcı oturumu ile indirilen dosya tamamlandığında Akış’ın kayıt klasöründe ve kuyruk geçmişinde görünür.

Çerezleri tarayıcı yönetir; masaüstüne dosya içeriği aktarılır. Site tercihi başta kapalıdır. Başka bir siteye yönlenen bağlantılar, form gönderimi gerektiren dosyalar ve gizli sekmeler bu yöntemin kapsamı dışındadır. Oturumlu akış kesilirse aynı sekmeden yeniden başlatabilirsiniz.

## Aktarım ayarları

- **Eşzamanlı indirme sayısı:** 1, 2 veya 3 seçin. Sayıyı azaltırsanız mevcut dosyalar tamamlanır ve yeni indirmeler seçtiğiniz sınıra göre başlar.
- **Büyük dosyalarda parçalı indirme:** Sunucu bayt aralıklarını ve güçlü bir ETag doğrulayıcısını destekliyorsa en az 4 MiB kalan doğrudan dosyalarda iki aralık eşzamanlı alınır. Aralık doğrulaması başarısız olursa tek bağlantılı aktarıma dönülür. Kalıcı kısmi dosyaya yalnızca doğrulanan sıralı baytlar yazılır.
- **Panodaki bağlantıları öner:** Etkinleştirdikten sonra kopyalanan HTTP(S) bağlantıları onayınızla kuyruğa eklenir. Varsayılan olarak kapalıdır.
- **yt-dlp motorunu güncelle:** Kurulu yt-dlp çalıştırılabilir dosyasının kendi güncelleyicisini çalıştırır. Sonuç penceresinde motor sürümünü veya hata bilgisini görebilirsiniz.

## Pencere temaları

**Ayarlar → Tema** menüsünden Performans, Arşiv veya Sinema seçilebilir. Aynı menü bildirim alanındaki Akış simgesinde de bulunur. Yeni kurulumlarda Performans teması açılır. Arşiv geniş pencerede gezinme ve dosya ayrıntıları için yan paneller açar. Sinema, dosya kartları kullanır. Üç temada da her dosyanın tamamlanma yüzdesi kendi satırında bir ilerleme çubuğuyla gösterilir. Tercih kullanıcı ayarlarına kaydedilir.

## Toplu indirme ve zamanlama

**Bağlantı ekle** penceresinde her satıra bir adres yapıştırın. Önizlemede işaretlediğiniz adresler kuyruğa alınır. Tek seferlik bir hedef klasör de seçebilirsiniz. Kuyrukta Ctrl veya Shift ile dosyaları seçin. Ctrl+A görünen satırların tümünü seçer. Seçime sağ tıklayarak bağlantıları kopyalayabilir, hız sınırı uygulayabilir veya durumlarına uygun toplu işlemleri yapabilirsiniz. **Kuyruğu temizle** filtreyle gizlenen kayıtları da kapsar. Onay penceresi tamamlanmamış indirme sayısını gösterir. Dosyalar ve kısmi indirmeler diskte kalır.

**Ayarlar → Klasör kuralları ve zamanlama** altında uzantıları alt klasörlerle eşleştirebilir ve günlük çalışma saatlerini belirleyebilirsiniz. Gece yarısını geçen aralıklar desteklenir. Zamanlama için bilgisayar ve Akış açık olmalıdır. Elle duraklatılan kuyruk elle başlatılır.

Bir dosyaya sağ tıklayıp **İndirme ayrıntıları** ile zamanları, deneme sayısını ve kaydedilen hataları görebilirsiniz. **Bağlantıyı yenile** seçeneği doğrudan dosya aktarımlarında yeni adresi aynı kayda bağlar. Kısmi dosyaya devam etmek için sunucunun güçlü ETag değerini, toplam boyutu ve bayt aralığını doğrulaması gerekir.

Eklentideki **Bu sitedeki indirmeleri tarayıcıya bırak** seçeneği otomatik yakalamayı o alan adı için kapatır. YouTube video sayfasındaki kalite menüsünde **Yalnızca ses** seçilebilir. Alan kontrolü bilinen boyutu ve YouTube birleştirmesi için gereken geçici alanı hesaba katar.

## Dosyaya özel hız sınırı

Bir satıra sağ tıklayıp **Dosyaya özel hız sınırı** menüsünü açın. **Varsayılan** standart indirme davranışına döner. **Sınırsız** bu dosya için genel sınırı kaldırır. Değerler hız göstergesiyle aynı birimdedir: 1 MB/sn = 1024 KB/sn. Önceki sürümde seçilmiş bir sınır, yeni bir seçim yapana kadar aynı bayt hızında kalır. Doğrudan dosya indirmelerinde yeni hız aktarım sürerken uygulanır. YouTube indirmelerinde hız değiştiğinde aktarım saklanan parçalarla yeniden açılır. FFmpeg ile doğrudan kaydedilen yayınlarda bu seçenek devre dışıdır. Tamamlanan bir kaydın sınırı **Tekrar indir** ile yeni kopyaya aktarılır.

## Kuyruğu yönetme

- Dosya adının bir bölümünü **Dosya ara** alanına yazın. Durum listesinden bir filtre seçebilirsiniz. Filtre yalnızca görünümü değiştirir.
- Bekleyen bir dosyaya sağ tıklayıp **Sıradaki olarak indir** seçeneğini kullanın. Çalışan indirme tamamlandığında son öncelik verdiğiniz uygun dosya başlar.
- Aynı bağlantı tekrar eklendiğinde Akış mevcut kaydı seçer. Tamamlanan dosya hâlâ yerindeyse klasörünü açabilirsiniz.
- Geçici ağ hatalarında Akış 15, 30 ve 60 saniye sonra yeniden dener. Bekleme sırasında diğer dosyalar indirilebilir. Süresi dolmuş bağlantı ve dolu disk gibi durumlarda ayrıntı seçilen satırın altında görünür.
- **Ayarlar** menüsünden veya bildirim alanındaki Akış simgesine sağ tıklayarak doğrudan dosya indirmelerine hız sınırı koyabilirsiniz. FFmpeg ile kaydedilen yayınlar ve tarayıcıdaki ekran kayıtları bu ayarın kapsamı dışındadır.
- **Yeni indirmede yalnızca bildirim göster** seçeneği pencereyi arka planda tutar. Tamamlanma bildirimine tıklayarak dosyayı klasöründe gösterebilirsiniz.

## YouTube videosunun tamamını indirme

Arama sonucundaki videonun başlığına tıklayın. Video sayfasında eklentiyi açıp **Videonun tamamını indir** seçeneğine basın. Alternatif olarak video bağlantısını masaüstündeki **Bağlantı ekle** alanına yapıştırın. Kuyruğa ekledikten sonra sekmeyi kapatabilirsiniz. Akış, sunulan en yüksek çözünürlüğü seçer. Görüntü ve ses ayrı sunuluyorsa ikisini de indirir. Herkese açık videoyu yt-dlp ile indirir ve FFmpeg ile MKV dosyasına kaydeder. İşlem için gereken araçlar kurulum paketindedir. Eklentide videonun sunduğu çözünürlükler ve hesaplanabilen tahmini toplam boyutlar görünür. Varsayılan seçim en yüksek kalitedir. Duraklatılan indirmelerin parçaları saklanır ve kaynak devam isteklerini destekliyorsa sonraki denemede kullanılır. Masaüstünde görüntü, ses ve birleştirme aşamalarını, yeterli hız ve boyut bilgisi olduğunda tahmini kalan süreyi görebilirsiniz. Tamamlanan dosyanın satırına çift tıklamak dosyayı varsayılan Windows uygulamasında açar. Canlı yayınlar ve oturum gerektiren videolar bu yöntemin kapsamı dışındadır.

## Video biçimleri

MP4 ve WebM gibi doğrudan video dosyaları ek yazılım gerektirmeden indirilir. Bu kurulumda HLS aktarımı için Akis.exe yanında FFmpeg Essentials 9.0.2 bulunur. Akış, X’in aynı video için gönderdiği ses ve görüntü listelerini eşleştirip tek MKV dosyasına kaydeder. Eklentide **≈** işareti örnek parçalardan veya yayın bit hızından hesaplanan tahmini boyutu gösterir. Duraklatılan HLS aktarımı yeniden başlatılır. [FFmpeg Windows derlemesi](https://github.com/GyanD/codexffmpeg/releases/tag/9.0.2)

DRM korumalı içerikler ve DASH desteklenmez. Masaüstü aktarımı Opera’nın oturum çerezlerini kullanmaz. Bazı sitelerdeki süreli bağlantılar veya oturum gerektiren videolar bu nedenle indirilemeyebilir.

## Veri ve kaynak kodu

Kuyruk, kaynak bağlantıları ve ayarlar Windows kullanıcı hesabınızın `%LOCALAPPDATA%\AkisIndirme` klasöründe tutulur. Bir indirmeyi listeden kaldırmak o kaydı siler. Tamamlanan dosya hedef klasöründe kalır. Eklentinin algıladığı medya listeleri ise tarayıcı oturumu boyunca tutulur.

Masaüstü uygulamasının, tarayıcı eklentisinin ve kurulum paketinin kaynakları bu depodadır. Windows’ta derleme, paketleme, bağımlılıklar ve test komutları için [geliştirici rehberine](docs/gelistirme.md) bakın. [2.6 test raporu](YAYIN-TESTI-2.6.md) önceki sürümdeki ölçümleri ve açık bulguları içerir.

# Akış 2.7.0

Windows x64 masaüstü uygulaması ve elle kurulan Chrome/Opera eklentisi 2.1.0.

- Kuyrukta aynı anda 1–3 dosya çalışabilir. Her satırın kendi hızı, ilerlemesi ve duraklatma durumu vardır.
- Destekleyen sunucularda büyük dosyalar iki doğrulanmış aralıkla indirilebilir.
- Pano izleme açıldığında bağlantı kuyruğa eklenmeden önce onay alınır.
- Ayarlar menüsündeki güncelleme düğmesi yt-dlp motorunun resmi güncelleyicisini çalıştırır.
- Seçtiğiniz HTTPS sitesinde oturum gerektiren dosyalar açık sekmeden Akış’a aktarılabilir. Çerez değerleri tarayıcıda kalır.

Mevcut kurulumunuzu güncelledikten sonra eklentiler sayfasında Akış için **Yeniden yükle** düğmesine basıp açık video veya dosya sekmelerini yenileyin.

## Akış 2.6.1

Bu sürüm Windows x64 masaüstü uygulamasını ve Chrome/Opera eklentisinin 2.0.1 sürümünü içerir.

- X gönderilerinde ana video gönderiyle eşleştirilir. Diğer kaynaklardan kuyruğa eklerken çıkan “Video kalitesi geçersiz” hatası düzeltildi.
- Facebook gönderilerinde ve Reels’ta oynatıcı ile gönderi kimliği kullanılır. Eşleşme kurulamazsa eklenti bunu bildirir.
- Paylaşılan iki gönderiyle doğrulandı. X örneğinde 1920×1080 ve yaklaşık 124 saniyelik, Facebook örneğinde 720×1280 ve yaklaşık 26 saniyelik sesli video indirildi. 17 eklenti testi geçti.

## Bilinen sorunlar

Bozuk bir kuyruk kaydı veya ayar dosyası yüklemeyi kesintiye uğratabilir. Vimeo bazı oynatıcılarda ana HLS listesinin yanında tek başına oynatılamayan MP4 parçaları gösterebilir. W3Schools örneğinde tarayıcı videoyu algılasa da masaüstü aktarımına HTTP 403 yanıtı verilmiştir. Ayrıntılar [2.6 test raporunda](../YAYIN-TESTI-2.6.md) bulunur.

Kurulum dosyası Authenticode imzası taşımaz. İndirdiğiniz kopyanın SHA-256 özetini sürüm sayfasındaki değerle karşılaştırabilirsiniz.

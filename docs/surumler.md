# Akış 2.6.1

Bu sürüm Windows x64 masaüstü uygulamasını ve Chrome/Opera eklentisinin 2.0.1 sürümünü içerir.

- X gönderilerinde ana video gönderiyle eşleştirilir. Diğer kaynaklardan kuyruğa eklerken çıkan “Video kalitesi geçersiz” hatası düzeltildi.
- Facebook gönderilerinde ve Reels’ta oynatıcı ile gönderi kimliği kullanılır. Eşleşme kurulamazsa eklenti bunu bildirir.
- Paylaşılan iki gönderiyle doğrulandı. X örneğinde 1920×1080 ve yaklaşık 124 saniyelik, Facebook örneğinde 720×1280 ve yaklaşık 26 saniyelik sesli video indirildi. 17 eklenti testi geçti.

## Bilinen sorunlar

Bozuk bir kuyruk kaydı veya ayar dosyası yüklemeyi kesintiye uğratabilir. Vimeo bazı oynatıcılarda ana HLS listesinin yanında tek başına oynatılamayan MP4 parçaları gösterebilir. W3Schools örneğinde tarayıcı videoyu algılasa da masaüstü aktarımına HTTP 403 yanıtı verilmiştir. Ayrıntılar [2.6 test raporunda](../YAYIN-TESTI-2.6.md) bulunur.

Kurulum dosyası Authenticode imzası taşımaz. İndirdiğiniz kopyanın SHA-256 özetini sürüm sayfasındaki değerle karşılaştırabilirsiniz.

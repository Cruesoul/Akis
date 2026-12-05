# Chrome ve Opera mağaza hazırlığı

5 Aralık 2026 · Masaüstü 2.7.0 ve MV3 eklenti 2.1.0. Kullanıcının dağıtım kararı manuel kurulumdur. Bu incelemede başvuru yapılmadı. İleride başvuru düşünülürse bugünkü dosyalarla kabul sonucu öngörülemez.

| İzin ve yer | Kullanım ve değerlendirme |
|---|---|
| downloads, downloads.ui | İndirme olaylarını yakalama ve tarayıcı indirme arayüzünü yönetme. Arayüzü gizleme süresini ve masaüstü erişilemezken geri dönüşü iki tarayıcıda göster. |
| nativeMessaging | Yerel Windows yöneticiye aktarım. Host adı com.akis.downloads; src/App.cs:145 tek izinli origin, :256 çağrı origin kontrolü, installer/Akis.iss:31–34 kullanıcı kapsamlı kayıt. Mağazanın atadığı kimlik ile manifest uyumunu yeniden doğrula. |
| storage | Yakalama tercihleri ve site bazlı ayarlar. Hangi verinin tarayıcıda, hangisinin Windows diskinde tutulduğu açıklanmalı. |
| webRequest, webNavigation | Medya yanıtlarını ve sekme/gezinme bağlamını ilişkilendirme. Tüm sitelerde gözlem amacı, süresi ve dışlamalar açık olmalı. |
| scripting | Oynatıcıyı sekme ve çerçevelerde inceleme. MAIN dünyasından gelen veri güvenilir sayılmamalı. |
| alarms | Arka plan işlerinin zamanlanması. Mağaza açıklamasında somut görev ve gereklilik gösterilmeli. |
| http://*/* ve https://*/* | opera/manifest.json:7–11 tüm HTTP(S) sitelerinde, bazı betikler tüm çerçevelerde ve sayfa başında. Genel indirme için anlaşılır ama geniş erişim. Site başına seçim/isteğe bağlı izin denenmeli; sırf alanı daraltmak için meşru CDN desteği kaldırılmamalı. |

**Chrome.** Tek amaç, şeffaf ve asgari veri kullanımı, güncel ve erişilebilir gizlilik politikası, mağaza beyanı ile ürün davranışının tutarlılığı gerekiyor. YouTube tam video, oynayan bölümü kaydetme ve oturumlu medya işlevleri kullanım hakkı ve yetkisiz indirme yönünden özellikle incelenmeli. Korumasız bir URL'nin veya oturum erişiminin bulunması, kopyalama hakkının kanıtı değildir. Tüm medya indiricilerin yasak olduğuna dair bir hüküm çıkarılmamalı. Native host tek başına eklentiyi uygunsuz kılmaz. Paket dışı mantık, yerel motorlar ve kullanıcı tarafından başlatılan motor güncellemesini inceleyene açıkça tarif et. [Chrome Web Store program politikaları](https://developer.chrome.com/docs/webstore/program-policies/policies) · [Native Messaging](https://developer.chrome.com/docs/extensions/develop/concepts/native-messaging)

**Opera.** Belirli sitelerden indirmeye yardım etmek tek amaç örneklerinden biri. Gereksiz izinler, dış JavaScript, yetkisiz özel veri toplama ve üçüncü taraf içeriğinin izinsiz kullanımı kabul engeli olabilir. Arka planda tarama ve indirme arayüzüne müdahale açıklanmalı. Kabul sürecinde Windows, Mac ve Linux üzerinde çalışma deneniyor; Windows native host bağımlılığı için açık destek sınırı ve host yokken anlaşılır davranış gerekir. [Opera Add-ons kabul ölçütleri](https://help.opera.com/en/extensions/acceptance-criteria/)

**Gizlilik metni için veri haritası.** Sekme/medya URL'leri, başlıklar, kullanıcı tarafından seçilen site izinleri, imzalı URL içerebilen kuyruk, yerel dosya adları, hatalar ve kullanıcının seçtiği oturumlu dosya içeriği açıklanmalı. Ham çerez okuma izni yoktur. Aynı origin'de tarayıcı oturumuyla dosya alınıp içeriği yerel uygulamaya iletilir. Gizli sekmede genel video kaydı sınırı P04 kapsamında açık. Silme, saklama süresi, tanılama çıktısı, pano tercihinin varsayılanı ve iletişim kanalı açıklanmalı.

**Başvuru öncesi kanıt.** Temiz profilde kurulum ve izin ekranı, host yokken tarayıcıya dönüş, devre dışı bırakma/kaldırma, ayrı origin reddi, desteklenen sistemler, gerekli izin başına örnek ve hakları belirli örnek medyayla kısa inceleme talimatı hazırlayın. Paket içi JS dosyaları yerel; otomatik bir uzak kod veya hak denetimi sertifikasyonu yapılmadı. Onaylanmış mağaza kaydı veya canlı mağaza testi yok.

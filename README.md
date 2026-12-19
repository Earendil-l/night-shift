# Night Shift — Hero Dispatch Management System

İstanbul'da gece vardiyasındaki bir kahraman sevk merkezinin operatörünü oynadığın, harita tabanlı bir ekip yönetimi oyunu.
*Software Design & Architecture* dersi dönem projesi olarak Unity ile geliştirildi.

> **İlham:** Temel oynanış döngüsü AdHoc Studio'nun *Dispatch* oyunundaki sevk mekaniğinden ilham alır
> (çağrı gelir, ekip seçilir, özellik eşleşmesine göre başarı şansı hesaplanır). Karakterler, hikâye,
> görev zinciri, kurallar, harita ve arayüz bu projeye özgüdür. Orijinal oyundan kod, görsel ya da metin kullanılmamıştır.

## Oyun

- **Harita:** Ekranın üst 2/3'ünde, Beylikdüzü–Arnavutköy ile Üsküdar–Kadıköy arasındaki İstanbul. Çağrılar haritada yanıp sönen işaretler olarak çıkar, ekip Gayrettepe'deki merkezden olay yerine gider.
- **Görev zinciri (5 çağrı):** Marmaray Sirkeci → Haydarpaşa Limanı → Kapalıçarşı → Alibeyköy Barajı → Kız Kulesi. Her görevin sonucu sonraki görevlerin zorluğunu ve brifingini değiştirir. Üç farklı final vardır.
- **Kadro (5 karakter):** Ekranın alt 1/3'ündeki kartlar. Kartta sadece karakterin resmi görünür, özellikler karta tıklayınca açılan **Personel Dosyası**'ndadır.
- **Kart durumları:** Her karakterin üç kartı vardır:
  - **Normal**
  - **Yaralı:** başarısız görevden sonra, yaralılık bitene kadar
  - **Süper:** art arda 3 başarılı görevden sonra, ilk başarısızlığa kadar

| # | Karakter | Durum | Yetenek | Süper mod |
|---|---|---|---|---|
| 1 | KARA YILDIZ | ✅ 3 kart hazır | Roket İtki: ani gelişmelerde Güç ve Hız kontrollerine +2 | Tam İtki: Güç +2, Hız +2, Zeka +1 |
| 2 | DR. BUZ | ✅ 3 kart hazır | Buz Yenilenmesi: dinlenme süresi 1 görev kısa | Buz Devi: Güç +3, Dayanıklılık +2 |
| 3 | DEVRE | ⏳ Yer tutucu | Uzaktan Bağlantı | Varsayılan (+1 hepsi) |
| 4 | RÜZGÂR | ⏳ Yer tutucu | Durmak Yok | Varsayılan (+1 hepsi) |
| 5 | PUSULA | ⏳ Yer tutucu | Sezgi | Varsayılan (+1 hepsi) |

## Tasarım özeti

**Problem:** Sınırlı ve yorulan bir ekiple, art arda gelen ve birbirine bağlı kriz çağrılarını yönetmek.

**Ana kullanım senaryoları**
1. Operatör haritadaki çağrıya tıklar ve gereksinimlerini inceler.
2. Kartlardan karakter dosyalarına bakar, hazır karakterlerden çağrının kapasitesi kadar ekip kurar (geri alabilir).
3. Ekibi gönderir. Görev sırasında çıkan **ani gelişmeye** nasıl tepki verileceğini seçer.
4. Sonuç raporunda XP, seviye atlama, stres, yaralanma, süper mod ve uyum (synergy) gelişimini görür, puan dağıtır.
5. Bir görevin sonucu (bayrak/flag) sonraki görevleri etkiler. 5 çağrının sonunda üç finalden biri gelir.

**Önemli kalite özellikleri**
- **Değiştirilebilirlik / Yeniden kullanılabilirlik:** Oyun kuralları Unity'den bağımsız bir çekirdekte. Aynı çekirdek başka bir oyuna, konsola ya da web API'ye taşınabilir.
- **Genişletilebilirlik:** Yeni karakter, yetenek ya da görev eklemek mevcut kodu değiştirmeden yapılır. İçerik JSON dosyalarında, yetenekler ayrı sınıflarda.
- **Test edilebilirlik:** Rastgelelik enjekte edilebilir (`IRandomSource`), böylece her kural birim testle doğrulanır.

## Mimari

Ports & Adapters (hexagonal) yaklaşımı kullanıldı: çekirdek hiçbir motor ya da arayüz tipine bağımlı değil.
Kod klasörü ve isim alanı projenin ilk çalışma adı olan `Nobet` ile anılır.

```
Assets/Nobet/
├── Core/                 Nobet.Core.asmdef  (noEngineReferences: true → UnityEngine KULLANAMAZ)
│   ├── Stats/            StatBlock (değişmez değer nesnesi), StatType (Güç, Hız, Zeka, Konuşma, Dayanıklılık)
│   ├── Heroes/           Hero (kart durumu, süper mod), ITrait + yetenekler, IHeroCondition durumları
│   ├── Missions/         Mission, Disruption, MissionBuilder
│   ├── Content/          JSON DTO'ları, HeroFactory, MissionFactory
│   └── Dispatching/      DispatchGame (facade), başarı kuralları, komutlar, sonuçlar
├── UnityAdapter/         Nobet.Unity.asmdef: arayüz (uGUI, tamamen koddan kuruluyor)
│   ├── Map/              İstanbul haritası (IstanbulMap, MapTextureBuilder, SeaGridContinuation)
│   └── UI/               UiKit, StatRadar (radar grafiği), CardPresentation (kart efektleri), Labels
├── Editor/               Menü: Night Shift → Ana sahneyi oluştur / Windows için derle
├── Tests/                EditMode NUnit testleri (23 test)
└── Resources/
    ├── Content/          heroes.json, campaign.json  ← karakterler ve görev zinciri
    ├── Portraits/        kart görselleri (<id>.png, <id>_yarali.png, <id>_super.png)
    └── Fonts/            arayüz fontu (depoda yok, aşağıdaki nota bakın)
```

### Kullanılan tasarım kalıpları

| Kalıp | Tür | Nerede | Neden |
|---|---|---|---|
| **Factory Method** | Creational | `ContentFactory<TDef,T>` → `HeroFactory`, `MissionFactory` | Oluşturma akışı (doğrula → üret) sabit, ne üretileceğine alt sınıf karar verir. Veri dosyasından nesne üretimi tek yerde. |
| **Builder** | Creational | `MissionBuilder` | Görevin çok sayıda opsiyonel parçası var (ani gelişme, notlar, bayraklar, tavan, koordinat). Okunur kurulum ve tek noktada doğrulama sağlar. |
| **Facade** | Structural | `DispatchGame` | Arayüz yalnızca tek bir sınıfla konuşur. Fabrika, komut, strateji, durum ve sinerji iş birliği arkada gizli kalır. |
| **Strategy** | Behavioral | `ISuccessCalculator`, `ITeamStatAggregator`, `ITrait`, `IRandomSource` | Başarı formülü, ekip toplama kuralı ve karakter yetenekleri birbirinden bağımsız değiştirilebilir. |
| **State** | Behavioral | `IHeroCondition` (Hazır / Görevde / Dinleniyor / Yaralı), `CardState` | Durum geçiş kuralları dev bir `switch` yerine her durumun kendi sınıfında. |
| **Command** | Behavioral | `AssignHeroCommand`, `UnassignHeroCommand`, `UseCoffeeCommand`, `CommandHistory` | Planlama adımları geri alınabilir ve kayıt altında. |
| **Observer** | Behavioral | `DispatchGame.PhaseChanged / TeamChanged / MissionResolved`, `Hero.Changed` | Çekirdek arayüzü tanımaz, arayüz olaylara abone olup kendini yeniler. |

## Oynanış kuralları (özet)

- **5 özellik:** Güç, Hız, Zeka, Konuşma, Dayanıklılık (0–10).
- **Ekip gücü:** Her özellikte en iyi karakterin değeri ve diğerlerinin yarısı toplanır (azalan getiri), en fazla 10.
- **Başarı şansı:** Ekibin görev gereksinimlerinin ne kadarını karşıladığı (kapsama %), uyum bonusu ve ani gelişme etkisiyle hesaplanır. Görevin tavanıyla sınırlıdır.
- **Ani gelişme:** Görevin ortasında bir seçim yapılır, ekipteki en uygun karakter otomatik kontrol yapar. Sonuç başarı şansını artırır ya da düşürür, bazı seçenekler yaralanma riski taşır.
- **Yorgunluk:** Görevden dönen karakter 1 çağrı dinlenir. Başarısız görevden dönen yaralanır ve 2 çağrı dışarıda kalır. **Kahve** (2 adet) dinlenen birini hemen göreve döndürür.
- **Kimse kalmazsa:** Dinlenen herkes "zorunlu mesai" ile +25 stres karşılığında geri çağrılabilir. Herkes yaralıysa çağrı kaçırılır ve hikâye devam eder.
- **Stres:** Her görev stres ekler, görevde olmayanlar toparlanır. 70 ve üzeri stres tüm özelliklere −1 verir.
- **XP / Seviye:** Her seviye 1 özellik puanı kazandırır.
- **Süper mod:** Art arda 3 başarılı görev, karaktere özel bonus açar. İlk başarısızlıkta sona erer.
- **Uyum:** Birlikte başarılı olan ikililer seviye kazanır (seviye başına +%5, en fazla 3).

## Çalıştırma

1. Unity Hub → **Add** → bu klasör (Unity **6000.5.0f1**).
2. `Assets/Scenes/Main.unity` sahnesini aç ve **Play**'e bas.
3. Testler için: **Window → General → Test Runner → EditMode → Run All**.
4. Derleme için: Üst menüden **Night Shift → Windows için derle** → `Builds/Windows/NightShift.exe`.

> **Font notu:** Arayüz fontu (`Resources/Fonts/Interface.ttf`) Microsoft lisanslı olduğu için depoya eklenmedi.
> Dosya yoksa oyun otomatik olarak Unity'nin yerleşik fontunu kullanır, her şey yine çalışır.

## İçerik ekleme / değiştirme

- **Karakter:** `Resources/Content/heroes.json`. Özellik alanları: `force`, `speed`, `intellect`, `charisma`, `grit`.
  Süper mod için: `superName`, `superDescription`, `superStats`.
  Yetenek kimlikleri: `thrusters`, `ice_regeneration`, `remote`, `courier`, `intuition`, `shield`, `calming`, `rewind`.
- **Görev zinciri:** `Resources/Content/campaign.json`. Görevler `next` ile bağlanır, `conditionals` ile bayraklara tepki verir, `lat`/`lon` haritadaki yerini belirler.
- **Kart görselleri:** `Resources/Portraits/<portrait>.png`, `<portrait>_yarali.png`, `<portrait>_super.png` (PNG, 3:4 dikey). Kod değişikliği gerekmez.
